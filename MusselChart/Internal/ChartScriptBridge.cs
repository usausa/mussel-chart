namespace MusselChart.Internal;

using Microsoft.JSInterop;

internal sealed class ChartScriptBridge(ChartViewBase view)
{
    [JSInvokable]
    public void OnResize(double value, string? zone, int offset)
    {
        if (!view.IsDisposed)
        {
            view.Locate(zone, offset);
            view.OnResize(value);
        }
    }

    [JSInvokable]
    public Task<bool?> OnTapAsync(double x, double y, int? series = null) => AnswerAsync(() => Task.FromResult(view.Tap(x, y, series)));

    [JSInvokable]
    public Task OnRangeAsync(double start, double end) => RunAsync(() => view.OnRangeAsync(start, end));

    [JSInvokable]
    public Task OnPanAsync(double shift) => RunAsync(() => view.OnPanAsync(shift));

    [JSInvokable]
    public Task OnValueZoomAsync(double start, double end) => RunAsync(() => view.OnValueZoomAsync(start, end));

    [JSInvokable]
    public Task OnDoubleTapAsync() => RunAsync(view.OnDoubleTapAsync);

    [JSInvokable]
    public Task<string?> OnTooltipAsync(string origin, string? scale, double x) => AnswerAsync(() => Task.FromResult(view.CreateTooltip(origin, scale, x)));

    [JSInvokable]
    public Task<string?> OnPointTooltipAsync(string origin, string? scale, int series, double x, double y) => AnswerAsync(() => Task.FromResult(view.CreatePointTooltip(origin, scale, series, x, y)));

    private Task RunAsync(Func<Task> operation) => view.IsDisposed ? Task.CompletedTask : view.ReportAsync(operation);

    private async Task<T?> AnswerAsync<T>(Func<Task<T?>> operation)
    {
        var answer = default(T);
        await RunAsync(async () => answer = await operation().ConfigureAwait(true)).ConfigureAwait(true);
        return answer;
    }
}
