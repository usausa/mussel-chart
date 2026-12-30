namespace MusselChart;

using System.Globalization;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;

using MusselChart.Internal;

public sealed partial class MusselBarGaugeView : IDisposable
{
    private const double SegmentGap = 2;

    private const string FillOpacity = "0.35";

    private const double ValueCharWidth = 7.5;

    private const double ValueFontSize = 12;

    private const double ValueLineHeight = 16;

    private readonly string idPrefix = "mussel-" + Guid.NewGuid().ToString("N")[..12];

    private readonly List<GaugeRow> rows = [];

    private readonly List<ChartEntry> copied = [];

    private readonly ChartReadGate gate = new();

    private readonly ItemSelectionTracker<ChartEntry> selection = new();

    private readonly PressTracker press = new();

    private readonly HashSet<string> givenParameters = new(StringComparer.Ordinal);

    private readonly List<EventCallback<MouseEventArgs>> taps = [];

    private readonly EventCallback<PointerEventArgs> pressed;

    private readonly EventCallback<MouseEventArgs> cleared;

    private readonly List<ChartThreshold> sorted = [];

    private readonly Dictionary<string, List<GaugeStop>> stops = new(StringComparer.Ordinal);

    private readonly List<(string Gradient, string Pattern, string Mask)> ids = [];

    private readonly ChartSourceWatcher sources;

    private readonly ChartExporter exporter;

    private string rootClass = string.Empty;

    private string barHeight = string.Empty;

    private string segmentWidth = string.Empty;

    private string segmentCell = string.Empty;

    private string valueWidth = string.Empty;

    private string valueHeight = string.Empty;

    private string? columnStyle;

    private string? fillOpacity;

    private bool vertical;

    private ElementReference root;

    private bool rowTapped;

    private bool shown;

    private bool keysAttached;

    private bool disposed;

    public MusselBarGaugeView()
    {
        sources = new ChartSourceWatcher(InvokeAsync, StateHasChanged);
        exporter = new ChartExporter(StateHasChanged);
        pressed = new EventCallback<PointerEventArgs>(null, press.Press);
        cleared = EventCallback.Factory.Create<MouseEventArgs>(this, OnClearAsync);
    }

    [Inject]
    private IJSRuntime Runtime { get; set; } = default!;

    [Parameter]
    public IReadOnlyList<ChartEntry>? Items { get; set; }

    [Parameter]
    public double Minimum { get; set; }

    [Parameter]
    public double Maximum { get; set; } = 100;

    [Parameter]
    public ChartOrientation Orientation { get; set; } = ChartOrientation.Horizontal;

    [Parameter]
    public double Height { get; set; } = 240;

    [Parameter]
    public ChartBarGaugeMode DisplayMode { get; set; }

    [Parameter]
    public ChartFillMode FillMode { get; set; }

    [Parameter]
    public double SegmentWidth { get; set; } = 12;

    [Parameter]
    public double BarThickness { get; set; } = 8;

    [Parameter]
    public ChartBarGaugeLabelPosition LabelPosition { get; set; }

    [Parameter]
    public bool ValueVisible { get; set; } = true;

    [Parameter]
    public ChartBarGaugeValueMode ValueMode { get; set; } = ChartBarGaugeValueMode.Percent;

    [Parameter]
    public string? ValueFormat { get; set; }

    [Parameter]
    public Func<double, string>? ValueFormatter { get; set; }

    [Parameter]
    public bool TrackVisible { get; set; } = true;

    [Parameter]
    public IReadOnlyList<ChartThreshold>? Thresholds { get; set; }

    [Parameter]
    public IReadOnlyList<ChartValueMapping>? ValueMappings { get; set; }

    [Parameter]
    public string? Color { get; set; }

    [Parameter]
    public IReadOnlyList<string>? Palette { get; set; }

    [Parameter]
    public bool KeyboardEnabled { get; set; }

    [Parameter]
    public CultureInfo? Culture { get; set; }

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

    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    private bool Selectable => SelectionMode != ChartSelectionMode.None;

    private string? KeysText => !KeyboardEnabled || !Selectable ? null : vertical ? "columns" : "rows";

    public void Dispose()
    {
        disposed = true;
        sources.Clear();
        exporter.Dispose();
    }

    public Task RefreshAsync() => InvokeAsync(() =>
    {
        if (disposed)
        {
            return;
        }

        gate.Invalidate();
        StateHasChanged();
    });

    public Task<ChartExportResult> ExportSvgAsync(ChartSvgExportOptions? options = null, CancellationToken cancellationToken = default) =>
        exporter.ExportSvgAsync(Runtime, shown ? root : null, options, cancellationToken);

    public Task<ChartExportResult> ExportImageAsync(ChartImageExportOptions? options = null, CancellationToken cancellationToken = default) =>
        exporter.ExportImageAsync(Runtime, shown ? root : null, options, cancellationToken);

    public override Task SetParametersAsync(ParameterView parameters)
    {
        foreach (var parameter in parameters)
        {
            givenParameters.Add(parameter.Name);
        }

        return base.SetParametersAsync(parameters);
    }

    protected override void OnParametersSet() => selection.Apply(Selectable, MultiSelectEnabled, SelectedItem, SelectedItems);

    private Task OnRowTapAsync(int index, MouseEventArgs e)
    {
        rowTapped = true;
        if (!press.IsTap(e) || !Selectable || (index >= copied.Count))
        {
            return Task.CompletedTask;
        }

        selection.Toggle(index, copied[index]);
        return NotifySelectionAsync();
    }

    private Task OnClearAsync(MouseEventArgs e)
    {
        if (rowTapped)
        {
            rowTapped = false;
            return Task.CompletedTask;
        }

        return press.IsTap(e) && selection.Clear() ? NotifySelectionAsync() : Task.CompletedTask;
    }

    private Task NotifySelectionAsync() => selection.Publish()
        ? selection.NotifyAsync(SelectedItemsChanged, IsBound(SelectedItemsChanged, nameof(SelectedItems)), SelectedItemChanged, IsBound(SelectedItemChanged, nameof(SelectedItem)))
        : Task.CompletedTask;

    private bool IsBound<T>(EventCallback<T> changed, string name) => changed.HasDelegate && givenParameters.Contains(name);

    private void Prepare()
    {
        var culture = Culture ?? CultureInfo.CurrentCulture;
        sources.Add(Items);
        sources.Apply();
        exporter.Building();
        var fallback = Color ?? ChartColor.At(Palette ?? ChartPalettes.DefaultLight, 0);
        vertical = Orientation == ChartOrientation.Vertical;
        rootClass = vertical ? "mussel-gauge mussel-gauge-vertical" : LabelPosition == ChartBarGaugeLabelPosition.Left ? "mussel-gauge mussel-gauge-left" : "mussel-gauge";
        columnStyle = vertical ? $"height: {ChartFormat.Pixel(Height)}px" : null;
        barHeight = ChartFormat.Pixel(BarThickness);
        valueHeight = vertical ? ChartFormat.Pixel(ValueLineHeight) : barHeight;
        segmentWidth = ChartFormat.Pixel(SegmentWidth);
        segmentCell = ChartFormat.Pixel(Math.Max(SegmentWidth - SegmentGap, 1));

        rows.Clear();
        ChartFormat.SortThresholds(Thresholds, sorted);

        stops.Clear();
        var items = ReadItems();
        selection.Resolve(Selectable, items);
        var picking = selection.Indexes.Count > 0;
        var graded = (FillMode == ChartFillMode.Gradient) && (DisplayMode != ChartBarGaugeMode.Segmented);
        fillOpacity = graded ? null : FillOpacity;
        var widest = 0d;
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var maximum = (item.Maximum is { } limit) && Double.IsFinite(limit) ? limit : Maximum;
            var range = (maximum / 2) - (Minimum / 2);
            var scaled = (range > 0) && Double.IsFinite(range);
            var known = Double.IsFinite(item.Value) && scaled;
            var ratio = known ? ((item.Value / 2) - (Minimum / 2)) / range : 0;
            var percent = ratio * 100;
            var own = item.Color ?? fallback;
            var mapping = known ? ValueMap.Find(ValueMappings, item.Value) : null;
            var mapped = ValueMap.ColorOf(mapping);
            var color = mapped ?? (known ? ResolveColor(percent, own) : own);
            List<GaugeStop> gradient;
            if (mapped is not null)
            {
                gradient = [new GaugeStop("0", mapped)];
            }
            else if (graded)
            {
                gradient = CreateGradedStops(known ? percent : Double.NaN, own);
            }
            else if (!stops.TryGetValue(own, out gradient!))
            {
                gradient = CreateStops(own);
                stops[own] = gradient;
            }

            while (ids.Count <= i)
            {
                var n = ids.Count;
                ids.Add(($"{idPrefix}-g{n}", $"{idPrefix}-p{n}", $"{idPrefix}-m{n}"));
            }

            while (Selectable && (taps.Count <= i))
            {
                var n = taps.Count;
                taps.Add(EventCallback.Factory.Create<MouseEventArgs>(this, e => OnRowTapAsync(n, e)));
            }

            var text = ValueMode switch
            {
                _ when !known => "-",
                _ when mapping?.Text is { } state => state,
                ChartBarGaugeValueMode.Percent => ratio.ToString("P0", culture),
                ChartBarGaugeValueMode.ValueOfMaximum => $"{FormatValue(item.Value, culture)} / {FormatValue(maximum, culture)}",
                _ => FormatValue(item.Value, culture)
            };
            widest = Math.Max(widest, ChartText.Reserve(text, ValueCharWidth, ValueFontSize));
            var target = (item.Target is { } goal) && scaled ? ToPercent(((goal / 2) - (Minimum / 2)) / range) : null;
            rows.Add(new GaugeRow(
                item.Label,
                ToPercent(ratio) ?? "0%",
                target,
                color,
                text,
                gradient,
                ids[i].Gradient,
                ids[i].Pattern,
                ids[i].Mask,
                picking && !selection.Contains(i) ? "mussel-gauge-row mussel-dimmed" : "mussel-gauge-row",
                Selectable ? taps[i] : default));
        }

        valueWidth = ChartFormat.Pixel(Math.Max(widest, 3 * ValueCharWidth));
    }

    private List<ChartEntry> ReadItems()
    {
        if (!gate.Check(Items, sources.LogOf(Items)))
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

    private string FormatValue(double value, CultureInfo culture) => ChartFormat.Value(value, ValueFormat, ValueFormatter, culture);

    private string ResolveColor(double percent, string fallback) => ChartColor.Threshold(ChartFormat.FindThreshold(Thresholds, percent), fallback);

    private List<GaugeStop> CreateStops(string fallback)
    {
        if (sorted.Count == 0)
        {
            return [new GaugeStop("0", fallback)];
        }

        var gradient = new List<GaugeStop>();
        if (!Double.IsNegativeInfinity(sorted[0].Value))
        {
            var first = Math.Clamp(sorted[0].Value / 100, 0, 1);
            gradient.Add(new GaugeStop("0", fallback));
            gradient.Add(new GaugeStop(first.ToString("0.####", CultureInfo.InvariantCulture), fallback));
        }

        for (var i = 0; i < sorted.Count; i++)
        {
            var threshold = sorted[i];
            var color = ChartColor.Threshold(threshold, fallback);
            var start = Math.Clamp(threshold.Value / 100, 0, 1);
            var end = i + 1 < sorted.Count ? Math.Clamp(sorted[i + 1].Value / 100, 0, 1) : 1;
            gradient.Add(new GaugeStop(start.ToString("0.####", CultureInfo.InvariantCulture), color));
            gradient.Add(new GaugeStop(end.ToString("0.####", CultureInfo.InvariantCulture), color));
        }

        return gradient;
    }

    private List<GaugeStop> CreateGradedStops(double percent, string fallback)
    {
        var ratio = Math.Clamp(percent / 100, 0, 1);
        var color = ResolveColor(Double.NegativeInfinity, fallback);
        var last = 0d;
        var gradient = new List<GaugeStop> { new("0", color) };
        foreach (var threshold in sorted)
        {
            if (Double.IsNegativeInfinity(threshold.Value))
            {
                continue;
            }

            if (!(percent >= threshold.Value))
            {
                break;
            }

            var position = Math.Clamp(threshold.Value / 100, 0, 1);
            gradient.Add(new GaugeStop(FormatOffset(Math.Min(ratio, (position + last) / 2)), color));
            color = ChartColor.Threshold(threshold, fallback);
            last = position;
        }

        if (gradient.Count > 1)
        {
            gradient.Add(new GaugeStop(FormatOffset(ratio), color));
        }

        return gradient;
    }

    private static string FormatOffset(double ratio) => ratio.ToString("0.####", CultureInfo.InvariantCulture);

    private static string? ToPercent(double ratio) =>
        Double.IsFinite(ratio) ? (Math.Clamp(ratio, 0, 1) * 100).ToString("0.##", CultureInfo.InvariantCulture) + "%" : null;

    protected override bool ShouldRender()
    {
        sources.Rendered();
        return true;
    }

    protected override void OnAfterRender(bool firstRender)
    {
        shown = true;
        exporter.Rendered();
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!keysAttached && (KeysText is not null))
        {
            keysAttached = true;
            await AttachKeysAsync().ConfigureAwait(true);
        }

        await NotifySelectionAsync().ConfigureAwait(true);
    }

    private async Task AttachKeysAsync()
    {
        try
        {
            var module = await Runtime.InvokeAsync<IJSObjectReference>("import", ChartViewBase.ModulePath).ConfigureAwait(true);
            if (!disposed)
            {
                await module.InvokeVoidAsync("attachKeys", root).ConfigureAwait(true);
            }

            await module.DisposeAsync().ConfigureAwait(true);
        }
        catch (JSDisconnectedException)
        {
        }
    }

    private sealed record GaugeStop(string Offset, string Color);

    private sealed record GaugeRow(string? Label, string Ratio, string? Target, string Color, string ValueText, IReadOnlyList<GaugeStop> Stops, string GradientId, string PatternId, string MaskId, string Class, EventCallback<MouseEventArgs> Tapped);
}
