namespace MusselChart.E2ETests;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;

using static Microsoft.Playwright.Assertions;

public sealed class StatE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private const string TrendLine = "stroke-width=\"1.5\"";

    private static readonly string? ForcedMode = Environment.GetEnvironmentVariable("MUSSELCHART_E2E_MODE");

    private static readonly double[] Trend = [3, 5, 4, 7, 6, 9, 8, 12];

    private SamplePage? opened;

    public async ValueTask DisposeAsync()
    {
        if (opened is not null)
        {
            await opened.DisposeAsync().ConfigureAwait(true);
        }
    }

    [Fact]
    public async Task AnAutoTileChoosesItsLayoutFromItsOwnSizeEvenWhenItsHostHasNoHeight()
    {
        var page = await OpenAsync();

        Assert.Equal("vertical", await LayoutAsync(page, 200, null));
        Assert.Equal("horizontal", await LayoutAsync(page, 215, null));
        Assert.Equal("vertical", await LayoutAsync(page, 200, 120));
    }

    [Theory]
    [InlineData(ChartStatLayoutMode.Vertical, ChartDeltaPlacement.Bottom, new[] { "unit delta caption trend", "unit delta caption", "unit" })]
    [InlineData(ChartStatLayoutMode.Vertical, ChartDeltaPlacement.Right, new[] { "unit delta caption trend", "unit delta caption" })]
    [InlineData(ChartStatLayoutMode.Horizontal, ChartDeltaPlacement.Bottom, new[] { "unit delta caption trend", "unit delta caption", "unit" })]
    [InlineData(ChartStatLayoutMode.Horizontal, ChartDeltaPlacement.Right, new[] { "unit delta caption trend", "unit delta caption" })]
    public async Task AShorterTileDropsTheTrendAndThenTheDelta(ChartStatLayoutMode layout, ChartDeltaPlacement placement, string[] expected)
    {
        var page = await OpenAsync();
        var html = await HtmlAsync(layout, placement, " req/s");
        var least = layout == ChartStatLayoutMode.Vertical ? 72 : 44;

        Assert.Equal(expected, await StatesAsync(page, html, Enumerable.Range(0, 180 - least).Select(x => new[] { 480, 180 - x })));
    }

    [Theory]
    [InlineData(ChartStatLayoutMode.Vertical, ChartDeltaPlacement.Bottom, null, new[] { "delta caption trend", "delta trend", "trend" })]
    [InlineData(ChartStatLayoutMode.Vertical, ChartDeltaPlacement.Right, " req/s", new[] { "unit delta caption trend", "unit delta trend", "unit trend", "trend" })]
    [InlineData(ChartStatLayoutMode.Horizontal, ChartDeltaPlacement.Bottom, null, new[] { "delta caption trend", "delta trend", "trend" })]
    [InlineData(ChartStatLayoutMode.Horizontal, ChartDeltaPlacement.Right, "%", new[] { "unit delta caption trend", "unit delta trend", "unit trend", "trend" })]
    public async Task ANarrowerTileDropsTheCaptionThenTheDeltaAndThenTheUnitAtTheRight(ChartStatLayoutMode layout, ChartDeltaPlacement placement, string? unit, string[] expected)
    {
        var page = await OpenAsync();
        var html = await HtmlAsync(layout, placement, unit);

        Assert.Equal(expected, await StatesAsync(page, html, Enumerable.Range(0, 440).Select(static x => new[] { 480 - x, 180 })));
    }

    [Fact]
    public async Task AnAutoTilePlacesTheDeltaByTheLayoutItChooses()
    {
        var page = await OpenAsync();
        var html = await HtmlAsync(ChartStatLayoutMode.Auto, ChartDeltaPlacement.Auto, null);
        var tall = await HtmlAsync(ChartStatLayoutMode.Vertical, ChartDeltaPlacement.Bottom, null);
        var wide = await HtmlAsync(ChartStatLayoutMode.Horizontal, ChartDeltaPlacement.Right, null);

        Assert.Equal(await PlacesAsync(page, tall, 250, 120), await PlacesAsync(page, html, 250, 120));
        Assert.Equal(await PlacesAsync(page, wide, 480, 120), await PlacesAsync(page, html, 480, 120));
    }

    [Fact]
    public async Task ATileWithoutATitleKeepsTheValueAtTheLeftOfTheDelta()
    {
        var page = await OpenAsync();
        var tall = await HtmlAsync(ChartStatLayoutMode.Vertical, ChartDeltaPlacement.Right, "%", null);
        var wide = await HtmlAsync(ChartStatLayoutMode.Horizontal, ChartDeltaPlacement.Right, "%", null);
        var expected = await PlacesAsync(page, tall, 480, 120, 4);

        Assert.StartsWith("mussel-stat-number 12 ", expected[0], StringComparison.Ordinal);
        Assert.Equal(expected, await PlacesAsync(page, wide, 480, 120));
    }

    [Fact]
    public async Task WhatATileDropsIsNotExported()
    {
        var page = await OpenAsync();
        var below = await HtmlAsync(ChartStatLayoutMode.Vertical, ChartDeltaPlacement.Bottom, " req/s");
        var beside = await HtmlAsync(ChartStatLayoutMode.Vertical, ChartDeltaPlacement.Right, " req/s");

        var whole = await SvgAsync(page, below, 480, 180);
        var shorter = await SvgAsync(page, below, 480, 90);
        var narrow = await SvgAsync(page, beside, 100, 180);

        Assert.All(["12.8K", "req/s", "+8.2%", "last month"], x => Assert.Contains($">{x}</text>", whole, StringComparison.Ordinal));
        Assert.Contains(TrendLine, whole, StringComparison.Ordinal);
        Assert.Contains(">last month</text>", shorter, StringComparison.Ordinal);
        Assert.DoesNotContain(TrendLine, shorter, StringComparison.Ordinal);
        Assert.DoesNotContain("clip-path", shorter, StringComparison.Ordinal);
        Assert.Contains(">12.8K</text>", narrow, StringComparison.Ordinal);
        Assert.Contains(TrendLine, narrow, StringComparison.Ordinal);
        Assert.All(["req/s", "+8.2%", "last month"], x => Assert.DoesNotContain(x, narrow, StringComparison.Ordinal));
    }

    private static async Task<string> HtmlAsync(ChartStatLayoutMode layout, ChartDeltaPlacement placement, string? unit, string? title = "Requests")
    {
        var services = new ServiceCollection().AddSingleton<IJSRuntime>(new NoScript()).BuildServiceProvider();
        await using var servicesLifetime = services.ConfigureAwait(false);
        var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
        await using var rendererLifetime = renderer.ConfigureAwait(false);
        var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            [nameof(MusselStatView.Title)] = title,
            [nameof(MusselStatView.Value)] = 12840d,
            [nameof(MusselStatView.Unit)] = unit,
            [nameof(MusselStatView.PreviousValue)] = 11867d,
            [nameof(MusselStatView.DeltaCaption)] = "last month",
            [nameof(MusselStatView.DeltaPlacement)] = placement,
            [nameof(MusselStatView.LayoutMode)] = layout,
            [nameof(MusselStatView.TrendValues)] = Trend,
            [nameof(MusselStatView.Culture)] = CultureInfo.GetCultureInfo("en-US"),
            ["style"] = "min-height: 0"
        });
        var tile = await renderer.Dispatcher.InvokeAsync(() => renderer.RenderComponentAsync<MusselStatView>(parameters)).ConfigureAwait(false);
        return await renderer.Dispatcher.InvokeAsync(tile.ToHtmlString).ConfigureAwait(false);
    }

    private static Task<string[]> StatesAsync(IPage page, string html, IEnumerable<int[]> sizes) =>
        page.EvaluateAsync<string[]>(
            """
            ({ html, sizes }) => {
                const host = document.createElement('div');
                host.style.cssText = 'position: absolute; left: 0; top: 0';
                host.innerHTML = html;
                document.body.append(host);
                const share = element => {
                    const rect = element.getBoundingClientRect();
                    let [left, top, right, bottom] = [rect.left, rect.top, rect.right, rect.bottom];
                    for (let parent = element.parentElement; parent !== host; parent = parent.parentElement) {
                        if (getComputedStyle(parent).overflowX !== 'visible') {
                            const clip = parent.getBoundingClientRect();
                            [left, top, right, bottom] = [Math.max(left, clip.left), Math.max(top, clip.top), Math.min(right, clip.right), Math.min(bottom, clip.bottom)];
                        }
                    }

                    return Math.max(0, right - left) * Math.max(0, bottom - top) / (rect.width * rect.height);
                };
                const states = [];
                for (const [width, height] of sizes) {
                    host.style.width = `${width}px`;
                    host.style.height = `${height}px`;
                    const shown = [];
                    for (const name of ['unit', 'delta', 'caption', 'trend']) {
                        const element = host.querySelector(`.mussel-stat-${name}`);
                        const seen = element === null ? 0 : share(element);
                        if (seen > 0.01) {
                            shown.push(seen > 0.99 ? name : `${name} cut at ${width}x${height}`);
                        }
                    }

                    const state = shown.join(' ');
                    if (states.at(-1) !== state) {
                        states.push(state);
                    }
                }

                host.remove();
                return states;
            }
            """,
            new { html, sizes });

    private static Task<string[]> PlacesAsync(IPage page, string html, int width, int height, int offset = 0) =>
        page.EvaluateAsync<string[]>(
            """
            ({ html, width, height, offset }) => {
                const host = document.createElement('div');
                host.style.cssText = `position: absolute; left: 0; top: 0; width: ${width}px; height: ${height}px`;
                host.innerHTML = html;
                document.body.append(host);
                const places = [...host.querySelectorAll('.mussel-stat-title, .mussel-stat-number, .mussel-stat-delta, .mussel-stat-caption, .mussel-stat-trend')]
                    .filter(element => element.getClientRects().length > 0)
                    .map(element => {
                        const rect = element.getBoundingClientRect();
                        return `${element.getAttribute('class')} ${rect.x} ${rect.y - offset} ${rect.width} ${rect.height}`;
                    });
                host.remove();
                return places;
            }
            """,
            new { html, width, height, offset });

    private static Task<string> SvgAsync(IPage page, string html, int width, int height) =>
        page.EvaluateAsync<string>(
            """
            async ({ html, width, height }) => {
                const { exportView, takeExport } = await import(new URL('_content/MusselChart/MusselChartExport.js', document.baseURI).href);
                const host = document.createElement('div');
                host.style.cssText = `position: absolute; left: 0; top: 0; width: ${width}px; height: ${height}px`;
                host.innerHTML = html;
                document.body.append(host);
                const root = host.firstElementChild;
                await exportView(root, 1, 'svg', true, true, false, 1, 1);
                const text = await takeExport(root, 1).text();
                host.remove();
                return text;
            }
            """,
            new { html, width, height });

    private static Task<string> LayoutAsync(IPage page, int width, int? height) =>
        page.EvaluateAsync<string>(
            """
            ({ width, height }) => {
                const host = document.createElement('div');
                host.style.position = 'absolute';
                host.style.left = '0';
                host.style.top = '0';
                host.style.width = `${width}px`;
                if (height !== null) {
                    host.style.height = `${height}px`;
                }

                host.append(document.querySelector('.mussel-stat-auto').cloneNode(true));
                document.body.append(host);
                const header = [...host.querySelectorAll('.mussel-stat-header')].find(x => x.getClientRects().length > 0);
                const [title, value] = ['title', 'value'].map(name => header.querySelector(`.mussel-stat-${name}`).getBoundingClientRect());
                host.remove();
                return value.top < title.bottom ? 'horizontal' : 'vertical';
            }
            """,
            new { width, height });

    private async Task<IPage> OpenAsync()
    {
        opened = await app.OpenAsync("widgets", ForcedMode ?? "server", charts: false).ConfigureAwait(true);
        await Expect(opened.Page.Locator(".mussel-stat-auto")).ToBeVisibleAsync().ConfigureAwait(true);
        return opened.Page;
    }

    private sealed class NoScript : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => throw new NotSupportedException();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => throw new NotSupportedException();
    }
}
