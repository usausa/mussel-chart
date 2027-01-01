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

    [Theory]
    [InlineData("server", "Asia/Kathmandu")]
    [InlineData("server", "America/St_Johns")]
    [InlineData("wasm", "Asia/Kathmandu")]
    public async Task TheTimesFollowTheZoneOfTheBrowser(string mode, string zone)
    {
        opened = await app.OpenAsync(string.Empty, ForcedMode ?? mode, zone: zone);

        var behind = await opened.Page.EvaluateAsync<double>(
            """
            async () => {
                const chart = document.querySelector('.mussel-chart');
                const rect = chart.querySelector('.mussel-plot').getBoundingClientRect();
                chart.dispatchEvent(new PointerEvent('pointermove', { clientX: rect.right - 40, clientY: rect.top + (rect.height / 2), pointerId: 1, pointerType: 'mouse', isPrimary: true, bubbles: true }));
                let time = null;
                for (let i = 0; (i < 100) && (time === null); i++) {
                    await new Promise(resolve => setTimeout(resolve, 50));
                    time = chart.querySelector('.mussel-tooltip').textContent.match(/(\d\d):(\d\d):(\d\d)/);
                }

                const now = new Date();
                const seconds = ((now.getHours() - Number(time[1])) * 3600) + ((now.getMinutes() - Number(time[2])) * 60) + now.getSeconds() - Number(time[3]);
                return (seconds + 86400) % 86400;
            }
            """);

        Assert.InRange(behind, 0, 60);
    }

    [Theory]
    [InlineData("charts", "Gradient fill", new[] { "linearGradient > stop[stop-opacity='0']", "linearGradient > stop[stop-opacity='0.4']", "[fill^='url(#']" })]
    [InlineData("charts", "Dashed forecast", new[] { "path[stroke-dasharray='8 4']" })]
    [InlineData("charts", "Band between two values", new[] { "path[fill='#3274D9'][fill-opacity='0.35']" })]
    [InlineData("charts", "Legend values in a list", new[] { "text=Total: 5,197", "text=Total: 2,837" })]
    [InlineData("bars", "Rotated labels", new[] { "text[transform^='rotate(-45 ']", "text=Tokyo Station" })]
    [InlineData("bars", "Bars colored by another value", new[] { "rect[fill='#FF9830']", "rect[fill='#56A64B']" })]
    [InlineData("points", "Points colored by another value", new[] { "[fill='#FF9830']", "[fill='#E02F44']" })]
    [InlineData("radial", "Gauge with threshold labels", new[] { "text=60%", "text=85%" })]
    [InlineData("radial", "Rings with states", new[] { "text=Stopped", "text=Full", "[stroke='#8F3BB8']" })]
    [InlineData("widgets", "Tiles with states", new[] { "text=72" })]
    [InlineData("widgets", "Bar gauges with a gradient and states", new[] { "text=Stopped", "linearGradient > stop[offset='0.35']" })]
    public async Task ACardIsTheSameInItsExport(string path, string card, string[] parts)
    {
        opened = await app.OpenAsync("timeline", ForcedMode ?? "server");
        await opened.Page.Locator($"a[href={path}]").ClickAsync();
        var view = opened.Page.Locator(".sample-card").Filter(new() { Has = opened.Page.GetByText(card, new() { Exact = true }) }).Locator("[class*='mussel-']").First;
        await view.WaitForAsync();
        await view.EvaluateAsync(
            """
            async view => {
                const card = view.closest('.sample-card');
                card.style.cssText = `position: fixed; z-index: 9999; top: 0; left: 0; box-sizing: border-box; width: ${card.offsetWidth}px`;
                const top = view.getBoundingClientRect().top;
                card.style.top = `${Math.ceil(top) - top}px`;
                await new Promise(resolve => setTimeout(resolve, 300));
                await Promise.allSettled(view.getAnimations({ subtree: true }).map(animation => animation.finished));
            }
            """);

        var result = await view.EvaluateAsync<double[]>(
            """
            async (view, { image, parts }) => {
                const { exportView, takeExport } = await import(new URL('_content/MusselChart/MusselChartExport.js', document.baseURI));
                await exportView(view, -1, 'svg', true, true, false, 1, 1);
                const svg = new DOMParser().parseFromString(await takeExport(view, -1).text(), 'image/svg+xml');
                const texts = [...svg.querySelectorAll('text')].map(text => text.textContent.trim());
                const found = parts.filter(part => part.startsWith('text=') ? texts.includes(part.slice(5)) : svg.querySelector(part) !== null).length;
                const ids = [...document.querySelectorAll('[id]')].map(element => element.id);
                await exportView(view, -2, 'png', true, true, false, 1, 1);
                const sources = [takeExport(view, -2), await (await fetch(`data:image/png;base64,${image}`)).blob()];
                const [first, second] = await Promise.all(sources.map(async source => {
                    const bitmap = await createImageBitmap(source);
                    const context = new OffscreenCanvas(bitmap.width, bitmap.height).getContext('2d');
                    context.drawImage(bitmap, 0, 0);
                    return context.getImageData(0, 0, Math.floor(view.clientWidth), Math.floor(view.clientHeight)).data;
                }));
                let different = 0;
                for (let i = 0; i < first.length; i += 4) {
                    different += Math.abs(first[i + 1] - second[i + 1]) > 44 ? 1 : 0;
                }

                return [found, ids.length - new Set(ids).size, different * 4 / first.length];
            }
            """,
            new { image = Convert.ToBase64String(await view.ScreenshotAsync()), parts });

        Assert.Equal(parts.Length, result[0]);
        Assert.Equal(0, result[1]);
        Assert.InRange(result[2], 0, 0.0005);
    }

    [Theory]
    [InlineData("Usage colored by thresholds (%)", "#F2495C", 0, 0.2, "#56A64B", 0.4, 1)]
    [InlineData("Daily profit", "#56A64B", 0, 0.5, "#E02F44", 0.5, 1)]
    public async Task ASeriesChangesColorAtItsThresholdsOnTheScreenAndInAnExport(string card, string above, double aboveTop, double aboveBottom, string below, double belowTop, double belowBottom)
    {
        opened = await app.OpenAsync("charts", ForcedMode ?? "server");
        var chart = opened.Page.Locator(".sample-card").Filter(new() { HasText = card }).Locator(".mussel-chart");
        await chart.ScrollIntoViewIfNeededAsync();

        foreach (var image in new[] { Convert.ToBase64String(await chart.ScreenshotAsync()), null })
        {
            var rows = await chart.EvaluateAsync<double[]>(
                """
                async (chart, { image, colors }) => {
                    let blob;
                    if (image === null) {
                        const { exportView, takeExport } = await import(new URL('_content/MusselChart/MusselChartExport.js', document.baseURI));
                        await exportView(chart, -1, 'png', true, true, false, 1, 1);
                        blob = takeExport(chart, -1);
                    } else {
                        blob = await (await fetch(`data:image/png;base64,${image}`)).blob();
                    }

                    const bitmap = await createImageBitmap(blob);
                    const context = new OffscreenCanvas(bitmap.width, bitmap.height).getContext('2d');
                    context.drawImage(bitmap, 0, 0);
                    const root = chart.getBoundingClientRect();
                    const lines = [...chart.querySelectorAll('.mussel-grid line')].map(line => line.getBoundingClientRect());
                    const left = Math.round(Math.min(...lines.map(line => line.left)) - root.left);
                    const top = Math.round(Math.min(...lines.map(line => line.top)) - root.top);
                    const right = Math.round(Math.max(...lines.map(line => line.right)) - root.left);
                    const bottom = Math.round(Math.max(...lines.map(line => line.bottom)) - root.top);
                    const { data, width, height } = context.getImageData(left, top, right - left, bottom - top);
                    return colors.flatMap(color => {
                        const parts = [1, 3, 5].map(i => parseInt(color.slice(i, i + 2), 16));
                        const found = [];
                        for (let i = 0; i < data.length; i += 4) {
                            if (parts.every((part, j) => Math.abs(data[i + j] - part) < 24)) {
                                found.push(Math.floor(i / 4 / width));
                            }
                        }

                        return [(found.at(0) ?? -height) / height, ((found.at(-1) ?? -height) + 1) / height];
                    });
                }
                """,
                new { image, colors = new[] { above, below } });

            Assert.InRange(rows[0], aboveTop, aboveBottom);
            Assert.InRange(rows[1], aboveBottom - 0.02, aboveBottom + 0.02);
            Assert.InRange(rows[2], belowTop - 0.02, belowTop + 0.02);
            Assert.InRange(rows[3], belowTop, belowBottom);
        }
    }
}
