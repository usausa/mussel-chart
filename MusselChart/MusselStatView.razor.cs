namespace MusselChart;

using System.Globalization;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using MusselChart.Internal;

public sealed partial class MusselStatView : IDisposable
{
    private const double BrightThreshold = 180;

    private readonly string gradientId = "mussel-" + Guid.NewGuid().ToString("N")[..12];

    private readonly ChartSourceWatcher sources;

    private readonly ChartExporter exporter;

    private readonly List<double> copied = [];

    private readonly ChartReadGate gate = new();

    private TrendPath trend = TrendPath.Empty;

    private StatDelta change;

    private string rootClass = string.Empty;

    private string valueText = string.Empty;

    private string? unitText;

    private string? valueStyle;

    private string changeClass = string.Empty;

    private bool deltaBeside;

    private bool deltaBelow;

    private bool trendBelow;

    private string tileColor = string.Empty;

    private string gradientFrom = string.Empty;

    private string gradientTo = string.Empty;

    private string backgroundFill = string.Empty;

    private string backgroundOpacity = "1";

    private string trendFill = string.Empty;

    private string trendFillOpacity = "0.2";

    private string trendStroke = string.Empty;

    private ElementReference root;

    private bool shown;

    private bool disposed;

    public MusselStatView()
    {
        sources = new ChartSourceWatcher(InvokeAsync, StateHasChanged);
        exporter = new ChartExporter(StateHasChanged);
    }

    [Inject]
    private IJSRuntime Runtime { get; set; } = default!;

    [Parameter]
    public string? Title { get; set; }

    [Parameter]
    public double Value { get; set; }

    [Parameter]
    public string? ValueFormat { get; set; }

    [Parameter]
    public Func<double, string>? ValueFormatter { get; set; }

    [Parameter]
    public string? Unit { get; set; }

    [Parameter]
    public double? PreviousValue { get; set; }

    [Parameter]
    public double? Delta { get; set; }

    [Parameter]
    public ChartDeltaMode DeltaMode { get; set; }

    [Parameter]
    public string? DeltaFormat { get; set; }

    [Parameter]
    public string? DeltaCaption { get; set; }

    [Parameter]
    public ChartDeltaPlacement DeltaPlacement { get; set; }

    [Parameter]
    public bool IncreaseIsGood { get; set; } = true;

    [Parameter]
    public IEnumerable<double>? TrendValues { get; set; }

    [Parameter]
    public ChartTrendPlacement TrendPlacement { get; set; }

    [Parameter]
    public IReadOnlyList<ChartThreshold>? Thresholds { get; set; }

    [Parameter]
    public IReadOnlyList<ChartValueMapping>? ValueMappings { get; set; }

    [Parameter]
    public ChartStatColorMode ColorMode { get; set; }

    [Parameter]
    public ChartStatLayoutMode LayoutMode { get; set; }

    [Parameter]
    public ChartFillMode FillMode { get; set; }

    [Parameter]
    public string? Fill { get; set; }

    [Parameter]
    public IReadOnlyList<string>? Palette { get; set; }

    [Parameter]
    public string? EmptyText { get; set; }

    [Parameter]
    public CultureInfo? Culture { get; set; }

    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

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

    private void Prepare()
    {
        var culture = Culture ?? CultureInfo.CurrentCulture;
        var trended = TrendPlacement != ChartTrendPlacement.None;
        var source = trended ? TrendValues : null;
        sources.Add(source);
        sources.Apply();
        exporter.Building();
        var value = Double.IsFinite(Value) ? Value : Double.NaN;
        var threshold = ChartFormat.FindThreshold(Thresholds, value);
        var mapping = ValueMap.Find(ValueMappings, value);
        tileColor = ValueMap.ColorOf(mapping) ?? (ChartColor.IsSafe(Fill) ? Fill : ChartColor.SafeThreshold(threshold, ChartColor.SafeAt(Palette ?? ChartPalettes.DefaultLight, 0)));
        valueText = Double.IsNaN(value) ? EmptyText ?? "-" : mapping?.Text ?? ChartFormat.Value(value, ValueFormat, ValueFormatter, culture);
        unitText = Double.IsNaN(value) || (mapping?.Text is not null) ? null : Unit;
        change = StatDelta.Create(value, PreviousValue, Delta, DeltaMode, DeltaFormat, IncreaseIsGood, culture);
        changeClass = change.Tone switch
        {
            StatDeltaTone.Good => "mussel-stat-delta mussel-stat-good",
            StatDeltaTone.Bad => "mussel-stat-delta mussel-stat-bad",
            _ => "mussel-stat-delta"
        };
        var both = (DeltaPlacement == ChartDeltaPlacement.Auto) && (LayoutMode == ChartStatLayoutMode.Auto);
        var beside = DeltaPlacement switch
        {
            ChartDeltaPlacement.Right => true,
            ChartDeltaPlacement.Auto => LayoutMode == ChartStatLayoutMode.Horizontal,
            _ => false
        };
        deltaBeside = change.IsVisible && (both || beside);
        deltaBelow = change.IsVisible && (both || !beside);
        if (gate.Check(source, sources.LogOf(source)))
        {
            TrendPath.Read(source, copied);
            trend = TrendPath.Create(copied, null, null, false, 4);
        }

        trendBelow = (trend.Count > 1) && (TrendPlacement == ChartTrendPlacement.Bottom);

        var filled = (ColorMode == ChartStatColorMode.Background) && (FillMode == ChartFillMode.Gradient);
        if (filled)
        {
            gradientFrom = ChartColor.Shift(tileColor, 8, -15);
            gradientTo = ChartColor.Shift(tileColor, -8, -5);
        }

        backgroundFill = filled ? $"url(#{gradientId})" : tileColor;
        backgroundOpacity = filled ? "1" : "0.15";
        valueStyle = (ColorMode == ChartStatColorMode.Value) && !Double.IsNaN(value) ? $"color: {tileColor}" : null;

        if (filled)
        {
            trendFill = "#FFFFFF";
            trendFillOpacity = "0.25";
            trendStroke = ChartColor.Shift(tileColor, 0, 40);
        }
        else
        {
            trendFill = tileColor;
            trendFillOpacity = "0.2";
            trendStroke = tileColor;
        }

        var text = filled ? (ChartColor.Brightness(tileColor) > BrightThreshold ? " mussel-stat-dark-text" : " mussel-stat-light-text") : string.Empty;
        var empty = Double.IsNaN(value) ? " mussel-stat-empty" : string.Empty;
        var layout = LayoutMode switch
        {
            ChartStatLayoutMode.Horizontal => " mussel-stat-horizontal",
            ChartStatLayoutMode.Auto => " mussel-stat-auto",
            _ => string.Empty
        };
        rootClass = "mussel-stat" + layout + text + empty;
    }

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
}
