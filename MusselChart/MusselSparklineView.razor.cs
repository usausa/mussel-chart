namespace MusselChart;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using MusselChart.Internal;

public sealed partial class MusselSparklineView : IDisposable
{
    private readonly ChartSourceWatcher sources;

    private readonly ChartExporter exporter;

    private readonly List<double> copied = [];

    private readonly ChartReadGate gate = new();

    private TrendPath path = TrendPath.Empty;

    private (ChartSparklineKind Kind, double? Minimum, double? Maximum, double Height) shape;

    private bool bars;

    private string color = string.Empty;

    private string? negative;

    private ElementReference root;

    private bool shown;

    private bool disposed;

    public MusselSparklineView()
    {
        sources = new ChartSourceWatcher(InvokeAsync, StateHasChanged);
        exporter = new ChartExporter(StateHasChanged);
    }

    [Inject]
    private IJSRuntime Runtime { get; set; } = default!;

    [Parameter]
    public IEnumerable<double>? Values { get; set; }

    [Parameter]
    public ChartSparklineKind Kind { get; set; }

    [Parameter]
    public string? Color { get; set; }

    [Parameter]
    public string? NegativeColor { get; set; }

    [Parameter]
    public IReadOnlyList<string>? Palette { get; set; }

    [Parameter]
    public double Thickness { get; set; } = 2;

    [Parameter]
    public double? Minimum { get; set; }

    [Parameter]
    public double? Maximum { get; set; }

    [Parameter]
    public double Height { get; set; } = 32;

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
        sources.Add(Values);
        sources.Apply();
        exporter.Building();
        bars = Kind is ChartSparklineKind.Bar or ChartSparklineKind.WinLoss;
        var read = gate.Check(Values, sources.LogOf(Values));
        if (read)
        {
            TrendPath.Read(Values, copied);
        }

        var current = (Kind, Minimum, Maximum, Height);
        if (read || (current != shape))
        {
            shape = current;
            path = Kind == ChartSparklineKind.WinLoss ? TrendPath.CreateWinLoss(copied, Height) : TrendPath.Create(copied, Minimum, Maximum, bars, bars ? 0 : 4);
        }
        color = Color ?? ChartColor.At(Palette ?? ChartPalettes.DefaultLight, 0);
        negative = NegativeColor ?? (Kind == ChartSparklineKind.WinLoss ? null : color);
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
