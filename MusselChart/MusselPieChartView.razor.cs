namespace MusselChart;

using System.Globalization;

using Microsoft.AspNetCore.Components;

using MusselChart.Internal;

public sealed partial class MusselPieChartView
{
    private const double ExplodeOffset = 6;

    private const string SvgClass = "mussel-view-svg";

    private const string StillSvgClass = "mussel-view-svg mussel-still";

    private readonly PieLayout layout = new();

    private readonly ItemSelectionTracker<ChartEntry> selection = new();

    private readonly HashSet<string> hiddenLabels = new(StringComparer.Ordinal);

    private readonly List<ChartLegendItem> legendItems = [];

    private readonly List<ChartEntry> copied = [];

    private readonly ChartReadGate gate = new();

    private readonly List<SliceView> sliceViews = [];

    private readonly List<InsideLabel> insideLabels = [];

    private readonly List<ChartTipRow> tipRows = [];

    private readonly List<OutsideLabel> outsideLabels = [];

    private string sliceClass = string.Empty;

    private string svgClass = SvgClass;

    private List<ExplodedSlice> exploded = [];

    private List<ExplodedSlice> previouslyExploded = [];

    private string emptyText = string.Empty;

    [Parameter]
    public IReadOnlyList<ChartEntry>? Items { get; set; }

    [Parameter]
    public IReadOnlyList<string>? Palette { get; set; }

    [Parameter]
    public double InnerRadius { get; set; } = 0.6;

    [Parameter]
    public double StartAngle { get; set; }

    [Parameter]
    public double SweepAngle { get; set; } = 360;

    [Parameter]
    public double SegmentGap { get; set; } = 2;

    [Parameter]
    public ChartSortMode SortMode { get; set; }

    [Parameter]
    public int MaxSlices { get; set; } = 8;

    [Parameter]
    public double OthersThreshold { get; set; }

    [Parameter]
    public string OthersLabel { get; set; } = "Other";

    [Parameter]
    public ChartPieLabelsMode LabelsMode { get; set; }

    [Parameter]
    public ChartPieLabelContent LabelContent { get; set; }

    [Parameter]
    public bool? LegendVisible { get; set; }

    [Parameter]
    public ChartLegendPosition LegendPosition { get; set; } = ChartLegendPosition.Bottom;

    [Parameter]
    public ChartLegendValueMode LegendValueMode { get; set; }

    [Parameter]
    public bool LegendToggleEnabled { get; set; }

    [Parameter]
    public ChartCenterValueMode CenterValueMode { get; set; }

    [Parameter]
    public double? CenterValue { get; set; }

    [Parameter]
    public string? CenterLabel { get; set; }

    [Parameter]
    public string? CenterValueFormat { get; set; }

    [Parameter]
    public Func<double, string>? CenterValueFormatter { get; set; }

    [Parameter]
    public string? ValueFormat { get; set; }

    [Parameter]
    public Func<double, string>? ValueFormatter { get; set; }

    [Parameter]
    public ChartSelectionMode SelectionMode { get; set; }

    [Parameter]
    public bool MultiSelectEnabled { get; set; }

    [Parameter]
    public ChartEntry? SelectedItem { get; set; }

    [Parameter]
    public EventCallback<ChartEntry?> SelectedItemChanged { get; set; }

    [Parameter]
    public IReadOnlyList<ChartEntry> SelectedItems { get; set; } = [];

    [Parameter]
    public EventCallback<IReadOnlyList<ChartEntry>> SelectedItemsChanged { get; set; }

    internal override bool Selectable => SelectionMode != ChartSelectionMode.None;

    protected override void OnParametersSet() => selection.Apply(Selectable, MultiSelectEnabled, SelectedItem, SelectedItems);

    protected override Task OnAfterRenderAsync(bool firstRender) => NotifySelectionAsync();

    private protected override bool? OnTap(double x, double y, int? series)
    {
        if (!Selectable)
        {
            return null;
        }

        var slice = layout.HitTest(x, y);
        if (slice is { IsOthers: true })
        {
            return null;
        }

        var index = slice?.DataIndex ?? copied.Count;
        var hit = index < copied.Count;
        var added = hit && selection.Toggle(index, copied[index]);
        if (hit || selection.Clear())
        {
            StateHasChanged();
        }

        return added;
    }

    private protected override void Refresh() => gate.Invalidate();

    private protected override Task NotifySelectionAsync() => selection.Publish()
        ? selection.NotifyAsync(SelectedItemsChanged, IsBound(SelectedItemsChanged, nameof(SelectedItems)), SelectedItemChanged, IsBound(SelectedItemChanged, nameof(SelectedItem)))
        : Task.CompletedTask;

    private void Prepare()
    {
        var culture = Culture ?? CultureInfo.CurrentCulture;
        WatchSource(Items);
        BeginRender();
        var togglable = LegendToggleEnabled && (LegendVisible ?? true);
        if (!togglable)
        {
            hiddenLabels.Clear();
        }

        var items = ReadItems();
        selection.Resolve(Selectable, items);
        layout.Update(Width, Height, new PieLayoutOptions
        {
            InnerRadius = InnerRadius,
            StartAngle = StartAngle,
            SweepAngle = SweepAngle,
            Gap = SegmentGap,
            SortMode = SortMode,
            MaxSlices = MaxSlices,
            OthersThreshold = OthersThreshold,
            OthersLabel = OthersLabel,
            LabelsMode = LabelsMode,
            LabelContent = LabelContent,
            CenterValueMode = CenterValueMode,
            CenterValue = CenterValue,
            CenterLabel = CenterLabel,
            CenterValueFormat = CenterValueFormat,
            CenterValueFormatter = CenterValueFormatter,
            ValueFormat = ValueFormat,
            ValueFormatter = ValueFormatter,
            HiddenLabels = hiddenLabels,
            Explode = Selectable ? ExplodeOffset : 0,
            Selected = selection.Indexes,
            Culture = culture
        }, items);

        var hover = TrackballMode == ChartTrackballMode.Hover;
        sliceClass = hover && (layout.SelectedSlices.Count == 0) ? "mussel-slices mussel-slices-hover" : "mussel-slices";
        ArrangeExploded();
        emptyText = layout.Slices.Count > 0 ? string.Empty : EmptyText ?? string.Empty;

        sliceViews.Clear();
        insideLabels.Clear();
        outsideLabels.Clear();
        var palette = Palette ?? ChartPalettes.DefaultLight;
        var tips = hover && TooltipVisible;
        foreach (var slice in layout.Slices)
        {
            var color = GetColor(slice, palette);
            string? tip = null;
            if (tips)
            {
                tipRows.Clear();
                tipRows.Add(new ChartTipRow(color, slice.Label, $"{slice.ValueText} ({slice.PercentText})"));
                tip = ChartTip.Create(null, tipRows);
            }

            var style = FindShift(slice);
            var dimmed = (style is null) && (exploded.Count > 0);
            sliceViews.Add(new SliceView(slice.DataIndex, layout.GetPath(slice), color, tip, dimmed ? "mussel-slice mussel-dimmed" : "mussel-slice", style, KeysText is null ? null : ChartGeometry.PointText(layout.GetAnchor(slice))));
            if ((LabelsMode == ChartPieLabelsMode.Inside) && (layout.GetInsideLabel(slice) is { } point))
            {
                insideLabels.Add(new InsideLabel(ChartGeometry.Text(point.X), ChartGeometry.Text(point.Y), slice.LabelText!, ChartColor.Contrast(color), dimmed ? "mussel-pie-label mussel-dimmed" : "mussel-pie-label", style));
            }
        }

        foreach (var label in layout.OutsideLabels)
        {
            var line = String.Create(CultureInfo.InvariantCulture, $"{label.EdgeX:0.##},{label.EdgeY:0.##} {label.ElbowX:0.##},{label.ElbowY:0.##} {label.EndX:0.##},{label.ElbowY:0.##}");
            var dimmed = (exploded.Count > 0) && (FindShift(label.Slice) is null);
            outsideLabels.Add(new OutsideLabel(line, ChartGeometry.Text(label.X), ChartGeometry.Text(label.Y), label.Right ? "start" : "end", label.Slice.LabelText!, GetColor(label.Slice, palette), dimmed));
        }

        legendItems.Clear();
        if (LegendVisible ?? true)
        {
            foreach (var slice in layout.LegendSlices)
            {
                if (!String.IsNullOrEmpty(slice.Label))
                {
                    var value = LegendValueMode switch
                    {
                        ChartLegendValueMode.Value => slice.ValueText,
                        ChartLegendValueMode.Percent => slice.PercentText,
                        _ => null
                    };
                    legendItems.Add(new ChartLegendItem(slice.IsOthers ? string.Empty : slice.DataIndex.ToString(CultureInfo.InvariantCulture), slice.Label, GetColor(slice, palette), value, layout.IsHiddenSlice(slice)));
                }
            }
        }
    }

    private void ArrangeExploded()
    {
        (previouslyExploded, exploded) = (exploded, previouslyExploded);
        exploded.Clear();
        for (var i = 0; i < selection.Count; i++)
        {
            if (selection[i].Found && (layout.FindSelected((int)selection[i].Sequence) is { } slice))
            {
                exploded.Add(new ExplodedSlice(selection[i].Id, slice, Translate(layout.GetOffset(slice))));
            }
        }

        var replaced = exploded.Count != previouslyExploded.Count;
        var moved = false;
        for (var i = 0; !replaced && (i < exploded.Count); i++)
        {
            replaced = exploded[i].Id != previouslyExploded[i].Id;
            moved |= !String.Equals(exploded[i].Shift, previouslyExploded[i].Shift, StringComparison.Ordinal);
        }

        if (replaced || moved)
        {
            svgClass = replaced ? SvgClass : StillSvgClass;
        }
    }

    private string? FindShift(PieSlice slice)
    {
        foreach (var item in exploded)
        {
            if (ReferenceEquals(item.Slice, slice))
            {
                return item.Shift;
            }
        }

        return null;
    }

    private static string Translate((double X, double Y) offset) =>
        String.Create(CultureInfo.InvariantCulture, $"translate:{offset.X:0.##}px {offset.Y:0.##}px");

    private List<ChartEntry> ReadItems()
    {
        if (!gate.Check(Items, LogOf(Items)))
        {
            return copied;
        }

        if (Items is ChartRingBuffer<ChartEntry> buffer)
        {
            return buffer.CopyTo(copied);
        }

        copied.Clear();
        if (Items is not null)
        {
            copied.AddRange(Items);
        }

        return copied;
    }

    private static string GetColor(PieSlice slice, IReadOnlyList<string> palette)
    {
        if (slice.Color is not null)
        {
            return slice.Color;
        }

        return slice.Rank >= 0 ? ChartColor.At(palette, slice.Rank) : ChartColor.Other;
    }

    private async Task ClickLegendAsync(string key)
    {
        if (!Int32.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out var index) || (index >= copied.Count))
        {
            return;
        }

        if (LegendToggleEnabled)
        {
            ToggleSlice(copied[index].Label);
        }
        else if (Selectable)
        {
            selection.Toggle(index, copied[index]);
        }

        await NotifySelectionAsync().ConfigureAwait(true);
    }

    private void ToggleSlice(string? label)
    {
        if (String.IsNullOrEmpty(label) || hiddenLabels.Remove(label) || (layout.Slices.Count <= 1))
        {
            return;
        }

        hiddenLabels.Add(label);
        for (var i = selection.Count - 1; i >= 0; i--)
        {
            if (selection[i].Found && String.Equals(selection[i].Item.Label, label, StringComparison.Ordinal))
            {
                selection.RemoveAt(i);
            }
        }
    }

    private readonly record struct ExplodedSlice(int Id, PieSlice Slice, string Shift);

    private readonly record struct SliceView(int Key, string Path, string Color, string? Tip, string Class, string? Style, string? At);

    private readonly record struct InsideLabel(string X, string Y, string Text, string Color, string Class, string? Style);

    private readonly record struct OutsideLabel(string Line, string X, string Y, string Anchor, string Text, string Color, bool Dimmed);
}
