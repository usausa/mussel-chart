namespace MusselChart.E2ETests;

public sealed class DrawingE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private static readonly string? ForcedMode = Environment.GetEnvironmentVariable("MUSSELCHART_E2E_MODE");

    private SamplePage? opened;

    public async ValueTask DisposeAsync()
    {
        if (opened is not null)
        {
            await opened.DisposeAsync().ConfigureAwait(true);
        }
    }

    [Theory]
    [InlineData("")]
    [InlineData("bars")]
    [InlineData("charts")]
    [InlineData("export")]
    [InlineData("heatmap")]
    [InlineData("pie")]
    [InlineData("points")]
    [InlineData("radar")]
    [InlineData("radial")]
    [InlineData("timeline")]
    public async Task EveryTextOfADrawingIsInATextElement(string path)
    {
        opened = await app.OpenAsync(path, ForcedMode ?? "server");

        var texts = await opened.Page.EvaluateAsync<string[]>(
            """
            () => [...document.querySelectorAll('[class*="mussel-"] svg, [class*="mussel-"] svg *')]
                .flatMap(element => [...element.childNodes])
                .filter(node => (node.nodeType === Node.TEXT_NODE) && (node.data.trim() !== ''))
                .map(node => `${node.parentElement.closest('text, title, style')?.localName}: ${node.data.trim()}`)
            """);

        Assert.Contains(texts, static x => x.StartsWith("text: ", StringComparison.Ordinal));
        Assert.DoesNotContain(texts, static x => x.StartsWith("undefined: ", StringComparison.Ordinal));
    }
}
