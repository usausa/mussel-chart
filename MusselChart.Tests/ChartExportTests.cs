namespace MusselChart;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

using MusselChart.Internal;

public sealed class ChartExportTests : BunitContext
{
    private readonly ExportRuntime runtime = new();

    public ChartExportTests()
    {
        Services.AddSingleton<IJSRuntime>(runtime);
    }

    [Fact]
    public async Task AChartIsNotExportedBeforeItsWidthIsMeasured()
    {
        var cut = Render<MusselChartView>(static parameters => parameters.Add(static p => p.Height, 240));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => cut.InvokeAsync(() => cut.Instance.ExportSvgAsync()));

        Assert.Equal("The view is not shown yet.", error.Message);
        Assert.Empty(runtime.Module.Exports);
    }

    [Fact]
    public async Task ADisposedViewIsNotExported()
    {
        var chart = await RenderMeasuredAsync<MusselChartView>(static parameters => parameters.Add(static p => p.Height, 240));
        var stat = Render<MusselStatView>(static parameters => parameters.Add(static p => p.Value, 1));
        await chart.InvokeAsync(() => chart.Instance.DisposeAsync().AsTask());
        stat.Instance.Dispose();

        var chartError = await Assert.ThrowsAsync<InvalidOperationException>(() => chart.InvokeAsync(() => chart.Instance.ExportImageAsync()));
        var statError = await Assert.ThrowsAsync<InvalidOperationException>(() => stat.InvokeAsync(() => stat.Instance.ExportSvgAsync()));

        Assert.Equal("The view is disposed.", chartError.Message);
        Assert.Equal("The view is disposed.", statError.Message);
        Assert.Empty(runtime.Module.Exports);
    }

    [Fact]
    public async Task SvgOptionsReachTheScript()
    {
        var cut = await RenderMeasuredAsync<MusselChartView>(static parameters => parameters.Add(static p => p.Height, 240));

        await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync());
        await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync(new ChartSvgExportOptions { IncludeLegend = false, Background = ChartExportBackground.Transparent, EmbedFonts = true }));

        Assert.Equal(("svg", true, true, false, 1d, 1d), Options(0));
        Assert.Equal(("svg", false, false, true, 1d, 1d), Options(1));
    }

    [Fact]
    public async Task ImageOptionsReachTheScriptAndAJpegAlwaysHasABackground()
    {
        var cut = await RenderMeasuredAsync<MusselChartView>(static parameters => parameters.Add(static p => p.Height, 240));

        await cut.InvokeAsync(() => cut.Instance.ExportImageAsync());
        await cut.InvokeAsync(() => cut.Instance.ExportImageAsync(new ChartImageExportOptions { Background = ChartExportBackground.Transparent, Scale = 2 }));
        await cut.InvokeAsync(() => cut.Instance.ExportImageAsync(new ChartImageExportOptions { Format = ChartImageFormat.Jpeg, Background = ChartExportBackground.Transparent, IncludeLegend = false, Scale = 3, Quality = 0.5 }));

        Assert.Equal(("png", true, true, true, 1d, 0.92d), Options(0));
        Assert.Equal(("png", true, false, true, 2d, 0.92d), Options(1));
        Assert.Equal(("jpeg", false, true, true, 3d, 0.5d), Options(2));
    }

    [Fact]
    public async Task AScaleOrAQualityOutOfItsRangeCountsAsItsDefault()
    {
        var cut = await RenderMeasuredAsync<MusselChartView>(static parameters => parameters.Add(static p => p.Height, 240));

        await cut.InvokeAsync(() => cut.Instance.ExportImageAsync(new ChartImageExportOptions { Scale = Double.NaN, Quality = Double.NaN }));
        await cut.InvokeAsync(() => cut.Instance.ExportImageAsync(new ChartImageExportOptions { Scale = Double.PositiveInfinity, Quality = Double.NegativeInfinity }));
        await cut.InvokeAsync(() => cut.Instance.ExportImageAsync(new ChartImageExportOptions { Scale = 0, Quality = -0.1 }));
        await cut.InvokeAsync(() => cut.Instance.ExportImageAsync(new ChartImageExportOptions { Scale = -2, Quality = 1.5 }));
        await cut.InvokeAsync(() => cut.Instance.ExportImageAsync(new ChartImageExportOptions { Scale = 0.5, Quality = 0 }));
        await cut.InvokeAsync(() => cut.Instance.ExportImageAsync(new ChartImageExportOptions { Scale = 4, Quality = 1 }));

        Assert.Equal([(1d, 0.92d), (1d, 0.92d), (1d, 0.92d), (1d, 0.92d), (0.5d, 0d), (4d, 1d)], runtime.Module.Exports.Select(static args => ((double)args[6]!, (double)args[7]!)));
    }

    [Fact]
    public async Task TheContentIsReadFromTheScriptFromItsStart()
    {
        var cut = await RenderMeasuredAsync<MusselChartView>(static parameters => parameters.Add(static p => p.Height, 240));
        runtime.Image.Data = "<svg/>"u8.ToArray();

        var result = await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync());

        Assert.Null(result.Error);
        using var reader = new StreamReader(result.Content!);
        Assert.Equal("<svg/>", await reader.ReadToEndAsync(Xunit.TestContext.Current.CancellationToken));
        Assert.Equal([1], runtime.Module.Takes);
        Assert.Empty(runtime.Module.Drops);
    }

    [Fact]
    public async Task AnImageTooLargeForTheBrowserGivesAnErrorWithoutContent()
    {
        var cut = await RenderMeasuredAsync<MusselChartView>(static parameters => parameters.Add(static p => p.Height, 240));
        runtime.Module.Answer = -1;

        var result = await cut.InvokeAsync(() => cut.Instance.ExportImageAsync(new ChartImageExportOptions { Scale = 100 }));

        Assert.Equal((null, ChartExportError.TooLarge), (result.Content, result.Error));
        Assert.Empty(runtime.Module.Takes);
        Assert.Equal([1], runtime.Module.Drops);
    }

    [Fact]
    public async Task AnExportOfNothingGivesNeitherContentNorAnError()
    {
        var cut = await RenderMeasuredAsync<MusselChartView>(static parameters => parameters.Add(static p => p.Height, 240));
        runtime.Module.Answer = 0;

        var result = await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync());

        Assert.Equal((null, null), (result.Content, result.Error));
        Assert.Empty(runtime.Module.Takes);
    }

    [Fact]
    public async Task TheViewIsDrawnBeforeTheScriptCopiesIt()
    {
        var cut = await RenderMeasuredAsync<MusselChartView>(static parameters => parameters.Add(static p => p.Height, 240));
        var before = cut.RenderCount;
        var drawn = 0;
        runtime.Module.Exporting = () => drawn = cut.RenderCount;

        await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync());

        Assert.True(drawn > before);
    }

    [Fact]
    public async Task DisposingTheViewDuringAnExportEndsItWithoutContent()
    {
        var cut = await RenderMeasuredAsync<MusselChartView>(static parameters => parameters.Add(static p => p.Height, 240));
        var hold = new TaskCompletionSource();
        runtime.Module.Hold = hold.Task;
        Task<ChartExportResult>? pending = null;
        await cut.InvokeAsync(() =>
        {
            pending = cut.Instance.ExportSvgAsync();
        });

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());
        hold.SetResult();
        var result = await pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken);

        Assert.Single(runtime.Module.Exports);
        Assert.Equal((null, null), (result.Content, result.Error));
        Assert.Empty(runtime.Module.Takes);
    }

    [Fact]
    public async Task CancellingAnExportWhileItsImageIsBuiltDropsTheImage()
    {
        var cut = await RenderMeasuredAsync<MusselChartView>(static parameters => parameters.Add(static p => p.Height, 240));
        await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync());
        runtime.Module.Hold = new TaskCompletionSource().Task;
        runtime.Module.DropHold = new TaskCompletionSource().Task;
        using var cancellation = new CancellationTokenSource();
        Task<ChartExportResult>? pending = null;
        await cut.InvokeAsync(() =>
        {
            pending = cut.Instance.ExportImageAsync(null, cancellation.Token);
        });
        await cut.WaitForAssertionAsync(() => Assert.Equal(2, runtime.Module.Exports.Count));

        await cut.InvokeAsync(cancellation.CancelAsync);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken));
        runtime.Module.Hold = Task.CompletedTask;
        await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync(null, Xunit.TestContext.Current.CancellationToken));
        Assert.Equal([1, 2, 3], runtime.Module.Exports.Select(static args => (int)args[1]!));
        Assert.Equal([1, 3], runtime.Module.Takes);
        Assert.Equal([2], runtime.Module.Drops);
    }

    [Fact]
    public async Task CancellingAnExportWhileItsImageIsTakenReleasesTheImage()
    {
        var cut = await RenderMeasuredAsync<MusselChartView>(static parameters => parameters.Add(static p => p.Height, 240));
        var hold = new TaskCompletionSource();
        runtime.Module.TakeHold = hold.Task;
        using var cancellation = new CancellationTokenSource();
        Task<ChartExportResult>? pending = null;
        await cut.InvokeAsync(() =>
        {
            pending = cut.Instance.ExportSvgAsync(null, cancellation.Token);
        });
        await cut.WaitForAssertionAsync(() => Assert.Equal([1], runtime.Module.Takes));

        await cut.InvokeAsync(cancellation.CancelAsync);
        hold.SetResult();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending!.WaitAsync(TimeSpan.FromSeconds(10), Xunit.TestContext.Current.CancellationToken));
        Assert.Equal(1, runtime.Image.Releases);
        Assert.Empty(runtime.Module.Drops);
    }

    [Fact]
    public async Task AConnectionLostWhileTheImageIsTakenEndsTheExportWithoutContent()
    {
        var cut = await RenderMeasuredAsync<MusselChartView>(static parameters => parameters.Add(static p => p.Height, 240));
        runtime.Module.TakeHold = Task.FromException(new JSDisconnectedException("gone"));

        var result = await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync());

        Assert.Equal((null, null), (result.Content, result.Error));
        Assert.Equal([1], runtime.Module.Takes);
    }

    [Fact]
    public async Task AScriptThatTheBrowserCannotReleaseDoesNotLoseTheImage()
    {
        var cut = await RenderMeasuredAsync<MusselChartView>(static parameters => parameters.Add(static p => p.Height, 240));
        foreach (var error in new Exception[] { new JSException("failed"), new JSDisconnectedException("gone"), new OperationCanceledException(), new ObjectDisposedException("module") })
        {
            runtime.Module.ReleaseError = error;

            var result = await cut.InvokeAsync(() => cut.Instance.ExportSvgAsync());

            Assert.NotNull(result.Content);
        }
    }

    [Fact]
    public async Task AnImageThatTheBrowserCannotDropIsLeft()
    {
        foreach (var error in new Exception[] { new JSException("failed"), new JSDisconnectedException("gone"), new OperationCanceledException(), new ObjectDisposedException("module") })
        {
            var module = new FailingReference(error);
            await using (module)
            {
                await ChartExporter.DropExportAsync(module, 1);
            }
        }
    }

    [Fact]
    public async Task EveryViewHandsTheScriptItsOuterElementRatherThanThePlot()
    {
        var chart = await RenderMeasuredAsync<MusselChartView>(static parameters => parameters.Add(static p => p.Height, 240));
        Assert.Equal(Attached(), await ExportedAsync(chart, static x => x.ExportSvgAsync()));

        var pie = await RenderMeasuredAsync<MusselPieChartView>(static parameters => parameters.Add(static p => p.Items, [new ChartEntry("A", 1)]));
        Assert.NotEqual(Attached(), await ExportedAsync(pie, static x => x.ExportSvgAsync()));

        var radial = await RenderMeasuredAsync<MusselRadialBarView>(static parameters => parameters.Add(static p => p.Items, [new ChartEntry("A", 50)]));
        Assert.NotEqual(Attached(), await ExportedAsync(radial, static x => x.ExportImageAsync()));

        var radar = await RenderMeasuredAsync<MusselRadarChartView>(static parameters => parameters.Add(static p => p.Height, 300));
        Assert.NotEqual(Attached(), await ExportedAsync(radar, static x => x.ExportSvgAsync()));

        var heatmap = await RenderMeasuredAsync<MusselHeatmapView<HeatItem>>(static parameters => parameters
            .Add(static p => p.Items, [new HeatItem("r", "c", 1)])
            .Add(static p => p.Row, static x => x.Row)
            .Add(static p => p.Column, static x => x.Column)
            .Add(static p => p.Value, static x => x.Value));
        Assert.NotEqual(Attached(), await ExportedAsync(heatmap, static x => x.ExportSvgAsync()));

        var timeline = await RenderMeasuredAsync<MusselStateTimelineView<StateItem>>(static parameters => parameters
            .Add(static p => p.Items, [new StateItem("r", new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), "On", new DateTime(2026, 1, 1, 1, 0, 0, DateTimeKind.Utc))])
            .Add(static p => p.Row, static x => x.Row)
            .Add(static p => p.Start, static x => x.Start)
            .Add(static p => p.End, static x => x.End)
            .Add(static p => p.State, static x => x.State));
        Assert.NotEqual(Attached(), await ExportedAsync(timeline, static x => x.ExportSvgAsync()));

        await ExportedAsync(Render<MusselStatView>(static parameters => parameters.Add(static p => p.Value, 1)), static x => x.ExportSvgAsync());
        await ExportedAsync(Render<MusselBarGaugeView>(static parameters => parameters.Add(static p => p.Items, [new ChartEntry("Shop", 30)])), static x => x.ExportImageAsync());
        await ExportedAsync(Render<MusselSparklineView>(static parameters => parameters.Add(static p => p.Values, [1d, 3d, 2d])), static x => x.ExportSvgAsync());

        Assert.Equal(9, runtime.Module.Exports.Select(static x => ((ElementReference)x[0]!).Id).Distinct().Count());
    }

    private async Task<IRenderedComponent<TView>> RenderMeasuredAsync<TView>(Action<ComponentParameterCollectionBuilder<TView>> configure)
        where TView : ChartViewBase
    {
        var cut = Render(configure);
        await cut.InvokeAsync(() => cut.Instance.OnResize(400)).ConfigureAwait(true);
        return cut;
    }

    private async Task<string> ExportedAsync<TView>(IRenderedComponent<TView> cut, Func<TView, Task<ChartExportResult>> export)
        where TView : IComponent
    {
        await cut.InvokeAsync(() => export(cut.Instance)).ConfigureAwait(true);
        var id = ((ElementReference)runtime.Module.Exports[^1][0]!).Id;
        Assert.False(String.IsNullOrEmpty(id));
        return id;
    }

    private string Attached() => ((ElementReference)runtime.Module.Attaches[^1][0]!).Id;

    private (string Format, bool Legend, bool Background, bool Fonts, double Scale, double Quality) Options(int index)
    {
        var args = runtime.Module.Exports[index];
        return ((string)args[2]!, (bool)args[3]!, (bool)args[4]!, (bool)args[5]!, (double)args[6]!, (double)args[7]!);
    }
}
