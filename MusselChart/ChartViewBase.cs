namespace MusselChart;

using System.Globalization;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

using MusselChart.Internal;

public abstract class ChartViewBase : ComponentBase, IAsyncDisposable
{
    internal const string ModulePath = "./_content/MusselChart/MusselChart.js";

    private const double DefaultWidth = 640;

    private readonly ChartSourceWatcher sources;

    private readonly ChartExporter exporter;

    private readonly HashSet<string> givenParameters = new(StringComparer.Ordinal);

    private IJSObjectReference? module;

    private DotNetObjectReference<ChartScriptBridge>? self;

    private IJSObjectReference? instance;

    private ElementReference root;

    private double viewBoxWidth;

    private double viewBoxHeight;

    private (DateTime? Minimum, DateTime? Maximum, TimeSpan? WindowSize) givenRange;

    private int rangeVersion;

    private bool collecting;

    private TimeZoneInfo? browserZone;

    protected ChartViewBase()
    {
        sources = new ChartSourceWatcher(InvokeAsync, StateHasChanged);
        exporter = new ChartExporter(StateHasChanged);
    }

    [Inject]
    private IJSRuntime Runtime { get; set; } = default!;

    [Parameter]
    public double Height { get; set; } = 240;

    [Parameter]
    public ChartTrackballMode TrackballMode { get; set; } = ChartTrackballMode.Hover;

    [Parameter]
    public bool TooltipVisible { get; set; } = true;

    [Parameter]
    public bool TooltipPinEnabled { get; set; } = true;

    [Parameter]
    public bool KeyboardEnabled { get; set; }

    [Parameter]
    public CultureInfo? Culture { get; set; }

    [Parameter]
    public string? EmptyText { get; set; }

    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    internal string TrackballText => TrackballMode == ChartTrackballMode.Hover ? "hover" : "none";

    internal string TooltipText => TooltipVisible ? "true" : "false";

    internal bool Pinnable => TooltipPinEnabled && TooltipVisible && (TrackballMode == ChartTrackballMode.Hover);

    internal string? TabText => KeysText is null ? null : "0";

    internal string? KeysText => !KeyboardEnabled || (TrackballMode != ChartTrackballMode.Hover) ? null : SeriesPickable ? "series" : string.Empty;

    internal virtual bool Selectable => false;

    internal virtual bool SeriesPickable => false;

    internal virtual bool RangeSelectable => false;

    internal string? RangeText => RangeSelectable ? rangeVersion.ToString(CultureInfo.InvariantCulture) : null;

    internal bool Measured { get; private set; }

    internal bool Prerendering => (AssignedRenderMode is not null) && !RendererInfo.IsInteractive;

    private protected double Width { get; private set; } = DefaultWidth;

    internal bool IsDisposed { get; private set; }

    private protected int ChildVersion { get; private set; }

    private protected string ViewBox
    {
        get
        {
            if ((field is null) || !viewBoxWidth.Equals(Width) || !viewBoxHeight.Equals(Height))
            {
                viewBoxWidth = Width;
                viewBoxHeight = Height;
                field = String.Create(CultureInfo.InvariantCulture, $"0 0 {Width:0.#} {Height:0.#}");
            }

            return field;
        }
    }

    public async ValueTask DisposeAsync()
    {
        IsDisposed = true;
        exporter.Dispose();
        sources.Clear();
        ForgetItems();
        await ReleaseAsync().ConfigureAwait(true);
        self?.Dispose();
        GC.SuppressFinalize(this);
    }

    public Task<ChartExportResult> ExportSvgAsync(ChartSvgExportOptions? options = null, CancellationToken cancellationToken = default) =>
        exporter.ExportSvgAsync(Runtime, Measured ? root : null, options, cancellationToken);

    public Task<ChartExportResult> ExportImageAsync(ChartImageExportOptions? options = null, CancellationToken cancellationToken = default) =>
        exporter.ExportImageAsync(Runtime, Measured ? root : null, options, cancellationToken);

    public Task RefreshAsync() => InvokeAsync(() =>
    {
        if (IsDisposed)
        {
            return;
        }

        Refresh();
        StateHasChanged();
    });

    public override Task SetParametersAsync(ParameterView parameters)
    {
        ChildVersion++;
        foreach (var parameter in parameters)
        {
            givenParameters.Add(parameter.Name);
        }

        return base.SetParametersAsync(parameters);
    }

    internal void Locate(string? zone, int offset)
    {
        if (!Measured)
        {
            browserZone = BrowserZone.Find(zone, offset);
        }
    }

    internal void OnResize(double value)
    {
        var rounded = Math.Floor(value);
        if (!(rounded > 0) || (Measured && (Math.Abs(rounded - Width) < 1)))
        {
            return;
        }

        Measured = true;
        Width = rounded;
        StateHasChanged();
    }

    internal void RequestDataRender() => sources.Request();

    internal bool? Tap(double x, double y, int? series)
    {
        var picked = OnTap(x, y, series);
        if (picked is not null)
        {
            _ = ReportSelectionAsync();
        }

        return picked;
    }

    internal virtual Task OnRangeAsync(double start, double end) => Task.CompletedTask;

    internal virtual Task OnPanAsync(double shift) => Task.CompletedTask;

    internal virtual Task OnValueZoomAsync(double start, double end) => Task.CompletedTask;

    internal virtual Task OnDoubleTapAsync() => Task.CompletedTask;

    internal virtual string? CreateTooltip(string origin, string? scale, double x) => null;

    internal virtual string? CreatePointTooltip(string origin, string? scale, int series, double x, double y) => null;

    private protected virtual bool? OnTap(double x, double y, int? series) => null;

    private protected virtual Task NotifySelectionAsync() => Task.CompletedTask;

    private protected static Task ReportTimeRangeAsync(EventCallback<ChartTimeRange> callback, long start, long end)
    {
        var low = Math.Clamp(start, 0, DateTime.MaxValue.Ticks);
        var high = Math.Clamp(end, 0, DateTime.MaxValue.Ticks);
        return high > low ? callback.InvokeAsync(new ChartTimeRange(new DateTime(low, DateTimeKind.Utc), new DateTime(high, DateTimeKind.Utc))) : Task.CompletedTask;
    }

    private protected static Task ReportPannedRangeAsync(EventCallback<ChartTimeRange> callback, long start, long end, double ticks)
    {
        var shift = Math.Max(Math.Min((long)Math.Round(ticks), Math.Max(start, 0)), Math.Min(end - DateTime.MaxValue.Ticks, 0));
        return shift == 0 ? Task.CompletedTask : ReportTimeRangeAsync(callback, start - shift, end - shift);
    }

    private protected static Task ReportWidenedRangeAsync(EventCallback<ChartTimeRange> callback, long start, long end)
    {
        var margin = Math.Max((end - start) / 2, 1);
        return (start <= 0) && (end >= DateTime.MaxValue.Ticks) ? Task.CompletedTask : ReportTimeRangeAsync(callback, start - margin, end + margin);
    }

    private protected TimeZoneInfo ZoneOf(TimeZoneInfo? given) => given ?? browserZone ?? TimeZoneInfo.Local;

    private protected void TrackRange(DateTime? minimum, DateTime? maximum, TimeSpan? windowSize)
    {
        var range = (minimum, maximum, windowSize);
        if (range != givenRange)
        {
            givenRange = range;
            rangeVersion++;
        }
    }

    internal async Task ReportAsync(Func<Task> operation)
    {
        try
        {
            await operation().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not (JSDisconnectedException or OperationCanceledException))
        {
            if (!IsDisposed)
            {
                await DispatchExceptionAsync(ex).ConfigureAwait(true);
            }

            throw;
        }
    }

    private async Task ReportSelectionAsync()
    {
        try
        {
            await NotifySelectionAsync().ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not (JSDisconnectedException or OperationCanceledException))
        {
            if (!IsDisposed)
            {
                await DispatchExceptionAsync(ex).ConfigureAwait(true);
            }
        }
        catch (JSDisconnectedException)
        {
        }
        catch (OperationCanceledException)
        {
        }
    }

    internal async Task AttachAsync(ElementReference element, ElementReference container)
    {
        root = container;
        try
        {
            module = await Runtime.InvokeAsync<IJSObjectReference>("import", ModulePath).ConfigureAwait(true);
            if (IsDisposed)
            {
                await ReleaseAsync().ConfigureAwait(true);
                return;
            }

            self = DotNetObjectReference.Create(new ChartScriptBridge(this));
            instance = await module.InvokeAsync<IJSObjectReference>("attach", element, self).ConfigureAwait(true);
            if (IsDisposed)
            {
                await ReleaseAsync().ConfigureAwait(true);
            }
        }
        catch (JSDisconnectedException)
        {
        }
    }

    protected override bool ShouldRender()
    {
        sources.Rendered();
        return true;
    }

    protected sealed override void OnAfterRender(bool firstRender) => exporter.Rendered();

    private async Task ReleaseAsync()
    {
        var attached = instance;
        var loaded = module;
        instance = null;
        module = null;
        try
        {
            if (attached is not null)
            {
                try
                {
                    await attached.InvokeVoidAsync("dispose").ConfigureAwait(true);
                }
                catch (JSException)
                {
                }

                await attached.DisposeAsync().ConfigureAwait(true);
            }

            if (loaded is not null)
            {
                await loaded.DisposeAsync().ConfigureAwait(true);
            }
        }
        catch (JSDisconnectedException)
        {
        }
        catch (JSException)
        {
        }
        catch (OperationCanceledException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private protected abstract void Refresh();

    private protected virtual void ForgetItems()
    {
    }

    private protected void WatchSource(object? source) => sources.Add(source);

    private protected ChartSourceLog? LogOf(object? source) => sources.LogOf(source);

    private protected void BeginRender()
    {
        sources.Apply();
        exporter.Building();
    }

    private protected void StartChildren() => collecting = true;

    private protected void EndChildren() => collecting = false;

    private protected void RequestChildRender()
    {
        if (!collecting)
        {
            StateHasChanged();
        }
    }

    private protected bool IsBound<T>(EventCallback<T> changed, string name) => changed.HasDelegate && givenParameters.Contains(name);
}
