namespace MusselChart.Internal;

using Microsoft.JSInterop;

internal sealed class ChartScriptBridge(ChartViewBase view)
{
    [JSInvokable]
    public void OnResize(double value)
    {
        if (!view.IsDisposed)
        {
            view.OnResize(value);
        }
    }

    [JSInvokable]
    public Task OnTapAsync(double x, double y) => RunAsync(() => view.OnTapAsync(x, y));

    [JSInvokable]
    public Task OnRangeAsync(double start, double end) => RunAsync(() => view.OnRangeAsync(start, end));

    [JSInvokable]
    public Task OnPanAsync(double shift) => RunAsync(() => view.OnPanAsync(shift));

    [JSInvokable]
    public Task OnValueZoomAsync(double start, double end) => RunAsync(() => view.OnValueZoomAsync(start, end));

    [JSInvokable]
    public Task OnDoubleTapAsync() => RunAsync(view.OnDoubleTapAsync);

    private Task RunAsync(Func<Task> operation) => view.IsDisposed ? Task.CompletedTask : view.ReportAsync(operation());
}
