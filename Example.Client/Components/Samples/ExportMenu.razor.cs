namespace Example.Client.Components.Samples;

using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;

public sealed partial class ExportMenu
{
    private string? message;

    [Inject]
    private IJSRuntime Runtime { get; set; } = default!;

    [Parameter]
    [EditorRequired]
    public string Name { get; set; } = default!;

    [Parameter]
    [EditorRequired]
    public Func<ChartSvgExportOptions, Task<ChartExportResult>> Svg { get; set; } = default!;

    [Parameter]
    [EditorRequired]
    public Func<ChartImageExportOptions, Task<ChartExportResult>> Image { get; set; } = default!;

    [Parameter]
    public bool IncludeLegend { get; set; } = true;

    [Parameter]
    public ChartExportBackground Background { get; set; } = ChartExportBackground.Theme;

    [Parameter]
    public double Scale { get; set; } = 1;

    private Task ExportSvgAsync() =>
        SaveAsync(() => Svg(new ChartSvgExportOptions { IncludeLegend = IncludeLegend, Background = Background }), $"{Name}.svg", "image/svg+xml");

    private Task ExportImageAsync(ChartImageFormat format)
    {
        var png = format == ChartImageFormat.Png;
        return SaveAsync(() => Image(new ChartImageExportOptions { Format = format, IncludeLegend = IncludeLegend, Background = Background, Scale = Scale }), png ? $"{Name}.png" : $"{Name}.jpg", png ? "image/png" : "image/jpeg");
    }

    private async Task SaveAsync(Func<Task<ChartExportResult>> export, string fileName, string type)
    {
        message = null;
        ChartExportResult result;
        try
        {
            result = await export();
        }
        catch (Exception ex) when (ex is InvalidOperationException or JSException)
        {
            message = "The view could not be exported.";
            return;
        }

        if (result.Error == ChartExportError.TooLarge)
        {
            message = "The image is too large for the browser.";
            return;
        }

        if (result.Content is not { } content)
        {
            return;
        }

        await using (content)
        {
            using var stream = new DotNetStreamReference(content, true);
            try
            {
                await using var module = await Runtime.InvokeAsync<IJSObjectReference>("import", "./js/download.js");
                await module.InvokeVoidAsync("download", fileName, type, stream);
            }
            catch (JSDisconnectedException)
            {
            }
        }
    }
}
