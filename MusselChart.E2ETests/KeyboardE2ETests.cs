namespace MusselChart.E2ETests;

using System.Globalization;
using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class KeyboardE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private const string Focused = "() => { const active = document.activeElement; const style = getComputedStyle(active); return `${active.dataset.keys === undefined ? '' : 'drawing'}${active.dataset.keyList ?? ''} ${style.outlineStyle} ${style.outlineWidth} ${style.borderRadius}`; }";

    private const string Watched = "async () => { const places = []; const charts = [...document.querySelectorAll('.mussel-chart')]; for (const end = performance.now() + 2500; performance.now() < end;) { places.push(...charts.map(chart => Number(chart.querySelector('.mussel-cross').getAttribute('x1')) / chart.querySelector('svg').clientWidth)); await new Promise(resolve => { setTimeout(resolve, 10); }); } return places; }";

    private static readonly string? ForcedMode = Environment.GetEnvironmentVariable("MUSSELCHART_E2E_MODE");

    private static readonly Regex Pinned = new("mussel-pinned");

    private static readonly Regex Hidden = new("mussel-legend-hidden");

    private SamplePage? opened;

    public static TheoryData<string> Modes => ["server", "wasm"];

    public async ValueTask DisposeAsync()
    {
        if (opened is not null)
        {
            await opened.DisposeAsync().ConfigureAwait(true);
        }
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheTabKeyStopsOnceOnTheDrawingAndOnceOnTheLegend(string mode)
    {
        opened = await app.OpenAsync("bars", ForcedMode ?? mode);
        var page = opened.Page;
        var chart = page.Locator(".mussel-chart").First;
        await chart.Locator("[data-keys]").FocusAsync();

        await page.Keyboard.PressAsync("Tab");
        var legend = await page.EvaluateAsync<string>(Focused);
        await page.Keyboard.PressAsync("Enter");
        await Expect(chart.Locator(".mussel-legend-item").First).ToHaveClassAsync(Hidden);
        await page.Keyboard.PressAsync("Tab");
        var next = await page.EvaluateAsync<string>(Focused);
        await page.Keyboard.PressAsync("Shift+Tab");
        await page.Keyboard.PressAsync("Shift+Tab");
        var drawing = await page.EvaluateAsync<string>(Focused);

        Assert.StartsWith("list ", legend, StringComparison.Ordinal);
        Assert.Equal(["drawing solid 2px 0px", "drawing solid 2px 0px"], [next, drawing]);
        await Expect(chart.Locator(".mussel-tooltip")).ToBeVisibleAsync();
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheArrowsMoveTheCrosshairAndEnterSelectsAndPins(string mode)
    {
        opened = await app.OpenAsync("bars", ForcedMode ?? mode);
        var page = opened.Page;
        var chart = page.Locator(".mussel-chart[data-select]").First;
        var tooltip = chart.Locator(".mussel-tooltip");
        var cross = chart.Locator(".mussel-cross").First;
        var selected = chart.Locator(".mussel-selected");
        await chart.Locator("[data-keys]").FocusAsync();

        await page.Keyboard.PressAsync("Home");
        await Expect(tooltip).ToBeVisibleAsync();
        var title = await tooltip.Locator(".mussel-tooltip-time").InnerTextAsync();
        var start = await PlaceAsync(cross);
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(tooltip.Locator(".mussel-tooltip-time")).Not.ToHaveTextAsync(title);
        Assert.True(await PlaceAsync(cross) > start);

        await page.Keyboard.PressAsync("Enter");
        await Expect(selected).Not.ToHaveCountAsync(0);
        await Expect(tooltip).ToHaveClassAsync(Pinned);
        await page.Keyboard.PressAsync("ArrowLeft");
        await Expect(tooltip).Not.ToHaveClassAsync(Pinned);
        await Expect(tooltip.Locator(".mussel-tooltip-time")).ToHaveTextAsync(title);
        await page.Keyboard.PressAsync("Escape");
        await Expect(tooltip).ToBeHiddenAsync();
        await Expect(selected).Not.ToHaveCountAsync(0);
        await page.Keyboard.PressAsync("ArrowRight");
        await page.Keyboard.PressAsync("Enter");
        await Expect(selected).ToHaveCountAsync(0);
        await Expect(tooltip).Not.ToHaveClassAsync(Pinned);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AHeldArrowGlidesFromThePointerUntilItIsReleased(string mode)
    {
        opened = await app.OpenAsync("charts", ForcedMode ?? mode);
        var page = opened.Page;
        var chart = page.Locator(".mussel-chart").First;
        var cross = chart.Locator(".mussel-cross").First;
        var svg = await chart.Locator("svg").First.BoundingBoxAsync() ?? throw new InvalidOperationException("The chart is not shown.");
        await page.Mouse.ClickAsync(svg.X + (svg.Width * 0.4f), svg.Y + (svg.Height * 0.4f));
        var start = await PlaceAsync(cross);

        await page.Keyboard.DownAsync("ArrowRight");
        await page.Keyboard.DownAsync("ArrowRight");
        await page.WaitForFunctionAsync("start => Number(document.querySelector('.mussel-chart .mussel-cross').getAttribute('x1')) > start + 40", start);
        await page.Keyboard.UpAsync("ArrowRight");
        var end = await PlaceAsync(cross);
        await page.WaitForTimeoutAsync(300);

        Assert.Equal(end, await PlaceAsync(cross));
        await page.Mouse.MoveAsync(svg.X + (svg.Width * 0.4f), svg.Y + (svg.Height * 0.5f));
        Assert.Equal(start, await PlaceAsync(cross));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task SpaceWithTheArrowsZoomsAndMinusZoomsOut(string mode)
    {
        opened = await app.OpenAsync("timeline", ForcedMode ?? mode);
        var page = opened.Page;
        var view = page.Locator(".mussel-timeline").First;
        var labels = view.Locator(".mussel-view-label[text-anchor=middle]");
        var texts = await labels.AllTextContentsAsync();
        await view.Locator("[data-keys]").FocusAsync();

        await page.Keyboard.PressAsync("Home");
        await page.Keyboard.DownAsync("Space");
        await page.Keyboard.PressAsync("ArrowRight");
        await Expect(view.Locator(".mussel-range rect")).ToHaveCountAsync(1);
        await page.Keyboard.UpAsync("Space");
        await Expect(view.Locator(".mussel-range rect")).ToHaveCountAsync(0);
        await Expect(labels).Not.ToHaveTextAsync(texts);

        var zoomed = await labels.AllTextContentsAsync();
        await page.Keyboard.PressAsync("-");
        await Expect(labels).Not.ToHaveTextAsync(zoomed);
        await Expect(view.Locator(".mussel-tooltip")).ToBeVisibleAsync();
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheKeysReachTheCategoriesOutOfView(string mode)
    {
        opened = await app.OpenAsync("bars", ForcedMode ?? mode);
        var page = opened.Page;
        var chart = page.Locator(".mussel-chart:has(.mussel-scroll)").First;
        var scroller = chart.Locator(".mussel-scroll");
        await page.WaitForFunctionAsync("() => document.querySelector('.mussel-scroll').scrollLeft > 0");
        await chart.Locator("[data-keys]").FocusAsync();

        await page.Keyboard.PressAsync("Home");
        await Expect(chart.Locator(".mussel-tooltip")).ToBeVisibleAsync();
        var left = await scroller.EvaluateAsync<double>("x => x.scrollLeft");
        await page.Keyboard.PressAsync("End");
        await Expect(chart.Locator(".mussel-tooltip")).ToBeVisibleAsync();
        var right = await scroller.EvaluateAsync<double>("x => x.scrollWidth - x.clientWidth - x.scrollLeft");

        Assert.InRange(left, 0, 1);
        Assert.InRange(right, 0, 1);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheItemsOfEveryViewAreMovedOverAndSelected(string mode)
    {
        opened = await app.OpenAsync("pie", ForcedMode ?? mode);
        var page = opened.Page;
        foreach (var (link, selected) in ((string, string)[])[("pie", ".mussel-slice:not(.mussel-dimmed)"), ("radial", ".mussel-ring:not(.mussel-dimmed)"), ("radar", ".mussel-radar-picked"), ("heatmap", ".mussel-heat-selection rect"), ("timeline", ".mussel-timeline-selection rect")])
        {
            await page.Locator($"a[href={link}]").ClickAsync();
            var view = page.Locator($".mussel-{link} .mussel-view-plot[data-select][data-attached]").First;
            var tooltip = view.Locator(".mussel-tooltip");
            await view.FocusAsync();
            await page.Keyboard.PressAsync("Home");
            await Expect(tooltip).ToBeVisibleAsync();
            var text = await tooltip.InnerTextAsync();
            await page.Keyboard.PressAsync("ArrowRight");
            await Expect(tooltip).Not.ToHaveTextAsync(text);
            var next = await tooltip.InnerTextAsync();

            await page.Keyboard.PressAsync("Enter");
            await Expect(tooltip).ToHaveClassAsync(Pinned);
            await Expect(view.Locator(selected)).ToHaveCountAsync(1);
            Assert.Equal(next, await tooltip.InnerTextAsync());
        }
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheRowsOfAGaugeAreSelectedByTheKeys(string mode)
    {
        opened = await app.OpenAsync("timeline", ForcedMode ?? mode);
        var page = opened.Page;
        await page.Locator("a[href=widgets]").ClickAsync();
        var gauge = page.Locator(".mussel-gauge-left");
        var current = gauge.Locator(".mussel-gauge-row[data-current] .mussel-gauge-label");
        var lit = gauge.Locator(".mussel-gauge-row:not(.mussel-dimmed) .mussel-gauge-label");
        await page.WaitForFunctionAsync("() => { const gauge = document.querySelector('.mussel-gauge-left'); gauge?.blur(); gauge?.focus(); return (gauge?.querySelector('[data-current]') ?? null) !== null; }");

        await Expect(current).ToHaveTextAsync(["C: System"]);
        await page.Keyboard.PressAsync("ArrowDown");
        await page.Keyboard.PressAsync("Enter");
        await Expect(lit).ToHaveTextAsync(["D: Data"]);
        await page.Keyboard.PressAsync("End");
        await page.Keyboard.PressAsync("Space");
        await Expect(lit).ToHaveCountAsync(2);
        await page.Keyboard.PressAsync("Space");
        await Expect(lit).ToHaveTextAsync(["D: Data"]);
        await Expect(current).ToHaveCountAsync(1);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AGroupStaysWithTheKeysOrThePointerThatMovedLast(string mode)
    {
        opened = await app.OpenAsync(string.Empty, ForcedMode ?? mode);
        var page = opened.Page;
        var charts = page.Locator(".mussel-chart");
        await charts.Nth(2).ScrollIntoViewIfNeededAsync();
        var svg = await charts.Nth(1).Locator("svg").First.BoundingBoxAsync() ?? throw new InvalidOperationException("The chart is not shown.");
        await page.Mouse.MoveAsync(svg.X + (svg.Width * 0.8f), svg.Y + (svg.Height * 0.4f));
        await charts.Nth(2).Locator("[data-keys]").FocusAsync();
        await page.Keyboard.PressAsync("Home");
        var keyed = await page.EvaluateAsync<double[]>(Watched);

        await page.Mouse.MoveAsync(svg.X + (svg.Width * 0.8f), svg.Y + (svg.Height * 0.5f));
        var pointed = await page.EvaluateAsync<double[]>(Watched);

        Assert.InRange(keyed.Max(), 0, 0.3);
        Assert.InRange(pointed.Min(), 0.6, 1);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheItemOfTheKeysStaysBrightWhereThePointerRestsOnAnotherOne(string mode)
    {
        opened = await app.OpenAsync("pie", ForcedMode ?? mode);
        var page = opened.Page;
        foreach (var (link, item) in ((string, string)[])[("pie", ".mussel-slices-hover .mussel-slice"), ("radial", ".mussel-rings-hover .mussel-ring")])
        {
            await page.Locator($"a[href={link}]").ClickAsync();
            var view = page.Locator($".mussel-view-plot[data-attached]:has({item})").First;
            var svg = await view.Locator("svg").First.BoundingBoxAsync() ?? throw new InvalidOperationException("The view is not shown.");
            var place = (await view.Locator("[data-at]").First.GetAttributeAsync("data-at") ?? string.Empty).Split(' ').Select(static x => Single.Parse(x, CultureInfo.InvariantCulture)).ToArray();
            await page.Mouse.MoveAsync(svg.X + place[0], svg.Y + place[1]);
            await view.FocusAsync();
            await page.Keyboard.PressAsync("End");

            await Expect(view.Locator("[data-at]").Last).ToHaveCSSAsync("opacity", "1");
            await Expect(view.Locator("[data-at]").First).ToHaveCSSAsync("opacity", "0.35");
        }
    }

    private static async Task<double> PlaceAsync(ILocator cross) => Double.Parse(await cross.GetAttributeAsync("x1").ConfigureAwait(true) ?? string.Empty, CultureInfo.InvariantCulture);
}
