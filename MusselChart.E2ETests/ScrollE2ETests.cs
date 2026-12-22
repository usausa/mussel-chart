namespace MusselChart.E2ETests;

using static Microsoft.Playwright.Assertions;

public sealed class ScrollE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private static readonly string? ForcedMode = Environment.GetEnvironmentVariable("MUSSELCHART_E2E_MODE");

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
    public async Task AWideChartOpensAtTheEndItAsksForAndThePageDoesNotScrollSideways(string mode)
    {
        opened = await app.OpenAsync("bars", ForcedMode ?? mode);
        var days = Card("Orders by day").Locator(".mussel-scroll");
        var countries = Card("Requests by country").Locator(".mussel-scroll");

        var hiddenDays = await days.EvaluateAsync<int>("x => x.scrollWidth - x.clientWidth");
        var hiddenCountries = await countries.EvaluateAsync<int>("x => x.scrollHeight - x.clientHeight");

        Assert.True(hiddenDays > 1000);
        Assert.True(hiddenCountries > 100);
        await Expect(days).ToHaveJSPropertyAsync("scrollLeft", hiddenDays);
        await Expect(countries).ToHaveJSPropertyAsync("scrollTop", 0);
        Assert.Equal(0, await opened.Page.EvaluateAsync<int>("() => document.documentElement.scrollWidth - document.documentElement.clientWidth"));
    }

    [Theory]
    [InlineData("Orders by day", -200, 0)]
    [InlineData("Requests by country", 0, 72)]
    public async Task TheWheelScrollsThePlotWithItsCategoriesAndLeavesTheRest(string card, int x, int y)
    {
        opened = await app.OpenAsync("bars", ForcedMode ?? "server");
        var chart = Card(card).Locator(".mussel-chart");
        var scroller = chart.Locator(".mussel-scroll");
        var (side, position) = y == 0 ? ("left", "scrollLeft") : ("top", "scrollTop");
        await chart.ScrollIntoViewIfNeededAsync();
        var start = y == 0 ? await scroller.EvaluateAsync<int>("x => x.scrollWidth - x.clientWidth") : 0;
        await Expect(scroller).ToHaveJSPropertyAsync(position, start);
        var moving = await PlacesAsync(chart, ".mussel-scroll > svg, .mussel-scroll .mussel-axis text", side);
        var still = await PlacesAsync(chart, ".mussel-fixed .mussel-axis text, .mussel-legend", side);

        await scroller.HoverAsync();
        await opened.Page.Mouse.WheelAsync(x, y);
        await Expect(scroller).ToHaveJSPropertyAsync(position, start + x + y);
        var moved = await PlacesAsync(chart, ".mussel-scroll > svg, .mussel-scroll .mussel-axis text", side);

        Assert.NotEmpty(still);
        Assert.Equal(moving.Length, moved.Length);
        Assert.All(moving.Zip(moved), pair => Assert.Equal(pair.First - x - y, pair.Second, 0.05));
        Assert.Equal(still, await PlacesAsync(chart, ".mussel-fixed .mussel-axis text, .mussel-legend", side));
    }

    [Fact]
    public async Task TheTooltipFollowsTheCategoryThatScrollsUnderThePointer()
    {
        opened = await app.OpenAsync("bars", ForcedMode ?? "server");
        var chart = Card("Orders by day").Locator(".mussel-chart");
        var scroller = chart.Locator(".mussel-scroll");
        var name = chart.Locator(".mussel-tooltip-time");
        await chart.ScrollIntoViewIfNeededAsync();
        var start = await scroller.EvaluateAsync<int>("x => x.scrollWidth - x.clientWidth");
        await Expect(scroller).ToHaveJSPropertyAsync("scrollLeft", start);
        var box = await scroller.BoundingBoxAsync() ?? throw new InvalidOperationException("The chart is not shown.");
        var pointer = box.X + (box.Width * 0.6f);

        await opened.Page.Mouse.MoveAsync(pointer, box.Y + (box.Height * 0.4f));
        await Expect(name).ToBeVisibleAsync();
        var before = await name.TextContentAsync();
        await opened.Page.Mouse.WheelAsync(-400, 0);
        await Expect(scroller).ToHaveJSPropertyAsync("scrollLeft", start - 400);
        await Expect(name).Not.ToHaveTextAsync(before!);
        var after = await name.TextContentAsync();

        Assert.Equal(10, (Day(before!) - Day(after!)).Days);
        Assert.InRange((await PlacesAsync(chart, ".mussel-cross", "left"))[0] - pointer, -20, 20);
    }

    private static DateTime Day(string text) => DateTime.ParseExact(text, "MMM d", CultureInfo.InvariantCulture);

    private static async Task<double[]> PlacesAsync(ILocator chart, string selector, string side) =>
        await chart.EvaluateAsync<double[]>("(chart, [selector, side]) => [...chart.querySelectorAll(selector)].map(x => Math.round(x.getBoundingClientRect()[side] * 100) / 100)", new[] { selector, side }).ConfigureAwait(true);

    private ILocator Card(string title) => opened!.Page.Locator(".sample-card").Filter(new() { HasText = title });
}
