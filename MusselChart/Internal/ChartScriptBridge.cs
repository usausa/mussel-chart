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

    private Task RunAsync(Func<Task> operation) => view.IsDisposed ? Task.CompletedTask : view.ReportAsync(operation());
}
