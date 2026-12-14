namespace MusselChart.Internal;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

internal sealed class ChartExporter(Action render)
{
    private const string ModulePath = "./_content/MusselChart/MusselChartExport.js";

    private const long MaxSize = 1L << 30;

    private const int Empty = 0;

    private const int TooLarge = -1;

    private readonly List<TaskCompletionSource> waiting = [];

    private readonly List<TaskCompletionSource> rendering = [];

    public bool Disposed { get; private set; }

    public void Building()
    {
        rendering.AddRange(waiting);
        waiting.Clear();
    }

    public void Rendered()
    {
        foreach (var source in rendering)
        {
            source.TrySetResult();
        }

        rendering.Clear();
    }

    public void Dispose()
    {
        Disposed = true;
        Building();
        Rendered();
    }

    public Task<ChartExportResult> ExportSvgAsync(IJSRuntime runtime, ElementReference? root, ChartSvgExportOptions? options, CancellationToken cancellationToken)
    {
        options ??= new ChartSvgExportOptions();
        return ExportAsync(runtime, root, new ScriptOptions("svg", options.IncludeLegend, options.Background == ChartExportBackground.Theme, options.EmbedFonts, 1, 1), cancellationToken);
    }

    public Task<ChartExportResult> ExportImageAsync(IJSRuntime runtime, ElementReference? root, ChartImageExportOptions? options, CancellationToken cancellationToken)
    {
        options ??= new ChartImageExportOptions();
        var jpeg = options.Format == ChartImageFormat.Jpeg;
        var scale = Double.IsFinite(options.Scale) && (options.Scale > 0) ? options.Scale : ChartImageExportOptions.DefaultScale;
        var quality = (options.Quality >= 0) && (options.Quality <= 1) ? options.Quality : ChartImageExportOptions.DefaultQuality;
        return ExportAsync(runtime, root, new ScriptOptions(jpeg ? "jpeg" : "png", options.IncludeLegend, jpeg || (options.Background == ChartExportBackground.Theme), true, scale, quality), cancellationToken);
    }

    private static async Task ReleaseAsync(IJSObjectReference module)
    {
        try
        {
            await module.DisposeAsync().ConfigureAwait(true);
        }
        catch (JSDisconnectedException)
        {
        }
        catch (JSException)
        {
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private async Task<ChartExportResult> ExportAsync(IJSRuntime runtime, ElementReference? root, ScriptOptions options, CancellationToken cancellationToken)
    {
        if (Disposed || (root is not { } element))
        {
            throw new InvalidOperationException(Disposed ? "The view is disposed." : "The view is not shown yet.");
        }

        var rendered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        waiting.Add(rendered);
        render();
        IJSObjectReference? module = null;
        try
        {
            await rendered.Task.WaitAsync(cancellationToken).ConfigureAwait(true);
            if (Disposed)
            {
                return new ChartExportResult(null, null);
            }

            module = await runtime.InvokeAsync<IJSObjectReference>("import", cancellationToken, ModulePath).ConfigureAwait(true);
            var id = await module.InvokeAsync<int>("exportView", cancellationToken, element, options.Format, options.Legend, options.Background, options.Fonts, options.Scale, options.Quality).ConfigureAwait(true);
            if (Disposed || (id == Empty))
            {
                return new ChartExportResult(null, null);
            }

            if (id == TooLarge)
            {
                return new ChartExportResult(null, ChartExportError.TooLarge);
            }

            var reference = await module.InvokeAsync<IJSStreamReference>("takeExport", cancellationToken, element, id).ConfigureAwait(true);
            await using (reference.ConfigureAwait(true))
            {
                if (Disposed)
                {
                    return new ChartExportResult(null, null);
                }

                var source = await reference.OpenReadStreamAsync(MaxSize, cancellationToken).ConfigureAwait(true);
                await using (source.ConfigureAwait(true))
                {
                    var content = new MemoryStream();
                    await source.CopyToAsync(content, cancellationToken).ConfigureAwait(true);
                    content.Position = 0;
                    return new ChartExportResult(content, null);
                }
            }
        }
        catch (JSDisconnectedException)
        {
            return new ChartExportResult(null, null);
        }
        catch (Exception ex) when (Disposed && (ex is ObjectDisposedException or JSException))
        {
            return new ChartExportResult(null, null);
        }
        finally
        {
            waiting.Remove(rendered);
            rendering.Remove(rendered);
            if (module is not null)
            {
                await ReleaseAsync(module).ConfigureAwait(true);
            }
        }
    }

    private readonly record struct ScriptOptions(string Format, bool Legend, bool Background, bool Fonts, double Scale, double Quality);
}
