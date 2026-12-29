namespace MusselChart;

using System.Globalization;

using Microsoft.AspNetCore.Components;

using MusselChart.Internal;

public sealed partial class MusselHeatmapView<TItem>
{
    private const string EmptyCellClass = "mussel-heat-empty";

    private readonly HeatmapLayout layout = new();

    private readonly ItemSelectionTracker<TItem> selection = new();

    private readonly List<CellView> cells = [];

    private readonly List<LabelView> labels = [];

    private readonly List<StepView> scaleSteps = [];

    private readonly List<HeatmapEntry> entries = [];

    private readonly List<TItem> copied = [];

    private readonly List<ChartTipRow> tipRows = [];

    private readonly List<string> paletteStops = [];

    private readonly ChartReadGate gate = new();

    private readonly ChartItemWatcher watcher;

    private string[] palette = [];

    private string emptyText = string.Empty;

    private readonly List<FrameView> frames = [];

    public MusselHeatmapView()
    {
        watcher = new ChartItemWatcher(RequestDataRender);
    }

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<TItem>? Items { get; set; }

    [Parameter]
    public bool TrackItemChanges { get; set; } = true;

    [Parameter]
    public Func<TItem, string?>? Row { get; set; }

    [Parameter]
    public Func<TItem, string?>? Column { get; set; }

    [Parameter]
    public Func<TItem, DateTime>? Date { get; set; }

    [Parameter]
    public Func<TItem, double>? Value { get; set; }

    [Parameter]
    public ChartHeatmapLayoutMode LayoutMode { get; set; }

    [Parameter]
    public double? Minimum { get; set; }

    [Parameter]
    public double? Maximum { get; set; }

    [Parameter]
    public IReadOnlyList<string> ColorScale { get; set; } = ChartPalettes.OrangesLight;

    [Parameter]
    public double CellGap { get; set; } = 1;

    [Parameter]
    public string? ValueFormat { get; set; }

    [Parameter]
    public Func<double, string>? ValueFormatter { get; set; }

    [Parameter]
    public bool? LegendVisible { get; set; }

    [Parameter]
    public ChartLegendPosition LegendPosition { get; set; } = ChartLegendPosition.Bottom;

    [Parameter]
    public ChartSelectionMode SelectionMode { get; set; }

    [Parameter]
    public bool MultiSelectEnabled { get; set; }

    [Parameter]
    public TItem? SelectedItem { get; set; }

    [Parameter]
    public EventCallback<TItem?> SelectedItemChanged { get; set; }

    [Parameter]
    public IReadOnlyList<TItem> SelectedItems { get; set; } = [];

    [Parameter]
    public EventCallback<IReadOnlyList<TItem>> SelectedItemsChanged { get; set; }

    internal override bool Selectable => SelectionMode != ChartSelectionMode.None;

    protected override void OnParametersSet() => selection.Apply(Selectable, MultiSelectEnabled, SelectedItem, SelectedItems);

    protected override Task OnAfterRenderAsync(bool firstRender) => NotifySelectionAsync();

    private protected override bool? OnTap(double x, double y, int? series)
    {
        if (!Selectable)
        {
            return null;
        }

        var cell = layout.FindCell(x, y);
        var source = cell >= 0 ? layout.GetSource(cell) : -1;
        var hit = (source >= 0) && (source < copied.Count);
        var added = hit && selection.Toggle(source, copied[source]);
        if (hit || selection.Clear())
        {
            StateHasChanged();
        }

        return added;
    }

    private protected override void Refresh() => gate.Invalidate();

    private protected override void ForgetItems() => watcher.Clear();

    private protected override Task NotifySelectionAsync() => selection.Publish()
        ? selection.NotifyAsync(SelectedItemsChanged, IsBound(SelectedItemsChanged, nameof(SelectedItems)), SelectedItemChanged, IsBound(SelectedItemChanged, nameof(SelectedItem)))
        : Task.CompletedTask;

    private void Prepare()
    {
        var culture = Culture ?? CultureInfo.CurrentCulture;
        WatchSource(Items);
        BeginRender();
        if (!IsPaletteCurrent())
        {
            paletteStops.Clear();
            paletteStops.AddRange(ColorScale);
            palette = HeatmapPalette.Build(ColorScale);
        }

        layout.Update(Width, Height, new HeatmapLayoutOptions
        {
            LayoutMode = LayoutMode,
            Minimum = Minimum,
            Maximum = Maximum,
            CellGap = CellGap,
            LegendVisible = LegendVisible ?? true,
            LegendPosition = LegendPosition,
            HasRows = Row is not null,
            ValueFormat = ValueFormat,
            ValueFormatter = ValueFormatter,
            Culture = culture
        }, ReadEntries());

        emptyText = layout.HasValues ? string.Empty : EmptyText ?? string.Empty;
        selection.Resolve(Selectable, copied);
        ArrangeSelection();
        ArrangeCells();
        ArrangeLabels();
        ArrangeScale();
    }

    private bool IsPaletteCurrent()
    {
        if ((palette.Length == 0) || (paletteStops.Count != ColorScale.Count))
        {
            return false;
        }

        for (var i = 0; i < paletteStops.Count; i++)
        {
            if (!String.Equals(paletteStops[i], ColorScale[i], StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private List<HeatmapEntry> ReadEntries()
    {
        var tracked = TrackItemChanges && ChartItemWatcher.Notifies<TItem>() && (Items is not ChartRingBuffer<TItem>);
        if ((tracked != watcher.Watching) || (watcher.Take().Count > 0))
        {
            gate.Invalidate();
        }

        if (!gate.Check(Items, LogOf(Items), Row, Column, Date, Value))
        {
            return entries;
        }

        entries.Clear();
        if (Items is ChartRingBuffer<TItem> buffer)
        {
            buffer.CopyTo(copied);
        }
        else
        {
            copied.Clear();
            if (Items is not null)
            {
                copied.AddRange(Items);
            }
        }

        if (tracked)
        {
            watcher.Reset(copied);
        }
        else
        {
            watcher.Clear();
        }

        foreach (var item in copied)
        {
            var label = (item as ChartEntry)?.Label;
            var value = Value?.Invoke(item) ?? (item as ChartEntry)?.Value ?? Double.NaN;
            entries.Add(new HeatmapEntry(Row?.Invoke(item), Column is not null ? Column(item) : label, Date?.Invoke(item), value));
        }

        return entries;
    }

    private void ArrangeSelection()
    {
        frames.Clear();
        if (!Selectable || !(layout.CellWidth > 0) || !(layout.CellHeight > 0))
        {
            return;
        }

        for (var i = 0; i < selection.Count; i++)
        {
            var entry = selection[i];
            var cell = entry.Found ? layout.FindSourceCell((int)entry.Sequence) : -1;
            if ((cell < 0) || !Double.IsFinite(layout.GetValue(cell)))
            {
                continue;
            }

            var rect = layout.GetCellRect(cell);
            frames.Add(new FrameView(entry.Id, ChartFormat.Pixel(rect.X), ChartFormat.Pixel(rect.Y), ChartFormat.Pixel(rect.Width), ChartFormat.Pixel(rect.Height)));
        }
    }

    private void ArrangeCells()
    {
        cells.Clear();
        if (!(layout.CellWidth > 0) || !(layout.CellHeight > 0))
        {
            return;
        }

        var hover = TrackballMode == ChartTrackballMode.Hover;
        for (var cell = 0; cell < layout.CellCount; cell++)
        {
            if (!layout.IsPresent(cell))
            {
                continue;
            }

            var rect = layout.GetCellRect(cell);
            var value = layout.GetValue(cell);
            var finite = Double.IsFinite(value);
            var color = finite ? palette[HeatmapPalette.GetIndex(value, layout.Minimum, layout.Maximum, palette.Length)] : null;
            string? tip = null;
            if (hover)
            {
                tipRows.Clear();
                if (finite)
                {
                    tipRows.Add(new ChartTipRow(color, null, layout.FormatValue(value)));
                }

                tip = ChartTip.Create(layout.GetCellText(cell), tipRows);
            }

            cells.Add(new CellView(ChartFormat.Pixel(rect.X), ChartFormat.Pixel(rect.Y), ChartFormat.Pixel(rect.Width), ChartFormat.Pixel(rect.Height), finite ? null : EmptyCellClass, color, tip));
        }
    }

    private void ArrangeLabels()
    {
        labels.Clear();
        AddLabels(layout.RowLabels);
        AddLabels(layout.ColumnLabels);
        AddLabels(layout.ScaleLabels);
    }

    private void AddLabels(IReadOnlyList<HeatmapLabel> source)
    {
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var i = 0; i < source.Count; i++)
        {
            var label = source[i];
            labels.Add(new LabelView(ChartFormat.Pixel(label.X), ChartFormat.Pixel(label.Y), label.Anchor, label.Text));
        }
    }

    private void ArrangeScale()
    {
        scaleSteps.Clear();
        var bounds = layout.ScaleBounds;
        if (!layout.ShowsScale || !(bounds.Width > 0) || !(bounds.Height > 0))
        {
            return;
        }

        var steps = palette.Length;
        var vertical = layout.IsScaleVertical;
        var length = vertical ? bounds.Height : bounds.Width;
        var start = vertical ? bounds.Bottom : bounds.X;
        var direction = vertical ? -1 : 1;
        var from = Math.Round(start);
        for (var i = 0; i < steps; i++)
        {
            var to = Math.Round(start + (direction * length * (i + 1) / steps));
            if (!from.Equals(to))
            {
                var low = Math.Min(from, to);
                var size = ChartFormat.Pixel(Math.Abs(to - from));
                scaleSteps.Add(vertical
                    ? new StepView(ChartFormat.Pixel(bounds.X), ChartFormat.Pixel(low), ChartFormat.Pixel(bounds.Width), size, palette[i])
                    : new StepView(ChartFormat.Pixel(low), ChartFormat.Pixel(bounds.Y), size, ChartFormat.Pixel(bounds.Height), palette[i]));
            }

            from = to;
        }
    }

    private readonly record struct CellView(string X, string Y, string Width, string Height, string? Class, string? Color, string? Tip);

    private readonly record struct FrameView(int Id, string X, string Y, string Width, string Height);

    private readonly record struct LabelView(string X, string Y, string Anchor, string Text);

    private readonly record struct StepView(string X, string Y, string Width, string Height, string Color);
}
