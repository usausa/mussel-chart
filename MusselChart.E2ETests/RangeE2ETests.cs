namespace MusselChart.E2ETests;

using System.Text.Json;
using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class RangeE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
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

    [Fact]
    public async Task TheBandOfARangeDraggedWhileThePageScrollsEndsAtThePointer()
    {
        opened = await app.OpenAsync("charts", ForcedMode ?? "server");
        var page = opened.Page;
        var chart = page.Locator(".mussel-chart[data-range]");
        await Expect(chart).ToHaveAttributeAsync("data-attached", string.Empty);
        await chart.ScrollIntoViewIfNeededAsync();
        await page.EvaluateAsync("() => { const spacer = document.createElement('div'); spacer.style.width = '5000px'; spacer.style.height = '1px'; document.body.appendChild(spacer); }");
        var svg = await chart.Locator("svg").First.BoundingBoxAsync() ?? throw new InvalidOperationException("The chart is not shown.");
        var x = svg.X + (svg.Width * 0.55f);
        var y = svg.Y + (svg.Height * 0.45f);

        await page.Mouse.MoveAsync(svg.X + (svg.Width * 0.35f), y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x, y, new() { Steps = 6 });
        Assert.InRange(await BandRightAsync(page) - x, -2, 2);

        await page.EvaluateAsync("by => window.scrollBy(by, 0)", 100);
        await page.WaitForFunctionAsync("by => window.scrollX >= by - 0.5", 100);
        await page.EvaluateAsync("() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))");
        Assert.InRange(await BandRightAsync(page) - x, -2, 2);

        await page.Mouse.UpAsync();
        await Expect(page.Locator(".sample-card").Filter(new() { HasText = "A day at one-second intervals" }).GetByRole(AriaRole.Button, new() { Name = "Reset" })).ToBeEnabledAsync();
    }

    [Theory]
    [InlineData("charts", "A day at one-second intervals", ".mussel-chart")]
    [InlineData("timeline", "Value mappings of server states", ".mussel-view-plot")]
    public async Task ADragOfTheTimeAxisShiftsTheChartAndItsReleaseMovesTheRange(string path, string card, string root)
    {
        opened = await app.OpenAsync(path, ForcedMode ?? "server");
        var page = opened.Page;
        var reset = page.Locator(".sample-card").Filter(new() { HasText = card }).GetByRole(AriaRole.Button, new() { Name = "Reset" });
        var chart = page.Locator($"{root}[data-range]");
        await chart.ScrollIntoViewIfNeededAsync();
        var area = await chart.Locator(".mussel-pan-area").BoundingBoxAsync() ?? throw new InvalidOperationException("The axis is not shown.");
        var x = area.X + (area.Width * 0.6f);
        var y = area.Y + (area.Height / 2);
        await page.Mouse.MoveAsync(x, y);
        var rest = await PlacesAsync(chart);

        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x - 90, y - 60, new() { Steps = 6 });
        var dragged = await PlacesAsync(chart);
        await page.Keyboard.PressAsync("Escape");
        var escaped = await PlacesAsync(chart);
        await page.Mouse.UpAsync();
        await Expect(reset).ToBeDisabledAsync();

        await page.Mouse.MoveAsync(x, y);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x - 90, y, new() { Steps = 6 });
        await page.Mouse.UpAsync();
        await Expect(reset).ToBeEnabledAsync();
        await Expect(chart).Not.ToHaveClassAsync(new Regex("mussel-shifted"));
        var moved = await PlacesAsync(chart);

        Assert.Equal("grab", rest.Cursor);
        Assert.Equal(("grabbing", false), (dragged.Cursor, dragged.Tooltip));
        Assert.Equal(rest.Times.Select(static time => (time.Text, Math.Round(time.Left - 90, 1))), dragged.Times.Select(static time => (time.Text, Math.Round(time.Left, 1))));
        Assert.Equal(rest.Shapes.Select(static left => Math.Round(left - 90, 1)), dragged.Shapes.Select(static left => Math.Round(left, 1)));
        Assert.Equal(rest.Fixed, dragged.Fixed);
        Assert.Equal(rest.Times, escaped.Times);
        Assert.Equal(rest.Shapes, escaped.Shapes);
        Assert.Equal(rest.Fixed, escaped.Fixed);
        var kept = moved.Times.Join(rest.Times, static after => after.Text, static before => before.Text, static (after, before) => after.Left - before.Left).ToArray();
        Assert.NotEmpty(kept);
        Assert.All(kept, static shift => Assert.InRange(shift, -92, -88));
    }

    [Theory]
    [InlineData("charts", "A day at one-second intervals", ".mussel-chart")]
    [InlineData("timeline", "Value mappings of server states", ".mussel-view-plot")]
    public async Task ADoubleClickInThePlotWidensTheRangeToTwiceItsLength(string path, string card, string root)
    {
        opened = await app.OpenAsync(path, ForcedMode ?? "server");
        var page = opened.Page;
        var reset = page.Locator(".sample-card").Filter(new() { HasText = card }).GetByRole(AriaRole.Button, new() { Name = "Reset" });
        var chart = page.Locator($"{root}[data-range]");
        await chart.ScrollIntoViewIfNeededAsync();
        var area = await chart.Locator(".mussel-pan-area").BoundingBoxAsync() ?? throw new InvalidOperationException("The axis is not shown.");
        var x = area.X + (area.Width * 0.7f);
        var before = await PlacesAsync(chart);

        await page.Mouse.DblClickAsync(x, area.Y + (area.Height / 2));
        await Expect(reset).ToBeDisabledAsync();
        await page.Mouse.DblClickAsync(x, area.Y - 60);
        await Expect(reset).ToBeEnabledAsync();
        var after = await PlacesAsync(chart);

        Assert.InRange(before.Shapes.Min() - area.X, -2, 2);
        Assert.InRange(after.Shapes.Min() - area.X - (area.Width / 4), -2, 2);
    }

    [Fact]
    public async Task AShiftDragZoomsTheValuesUntilADoubleClickAndKeepsTheRange()
    {
        opened = await app.OpenAsync("charts", ForcedMode ?? "server");
        var page = opened.Page;
        var reset = page.Locator(".sample-card").Filter(new() { HasText = "A day at one-second intervals" }).GetByRole(AriaRole.Button, new() { Name = "Reset" });
        var chart = page.Locator(".mussel-chart[data-range]");
        var values = chart.Locator(".mussel-axis > g:not(.mussel-pan) text");
        await chart.ScrollIntoViewIfNeededAsync();
        var area = await chart.Locator(".mussel-pan-area").BoundingBoxAsync() ?? throw new InvalidOperationException("The axis is not shown.");
        var x = area.X + (area.Width / 2);
        var whole = await values.AllTextContentsAsync();

        await page.Mouse.MoveAsync(x, area.Y - 40);
        await page.Keyboard.DownAsync("Shift");
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(x + 80, area.Y - 120, new() { Steps = 6 });
        await page.Mouse.UpAsync();
        await page.Keyboard.UpAsync("Shift");
        await Expect(values.First).Not.ToHaveTextAsync(whole[0]);
        var zoomed = await values.AllTextContentsAsync();
        await page.Mouse.DblClickAsync(x, area.Y - 60);
        await Expect(values).ToHaveTextAsync(whole);

        await Expect(reset).ToBeDisabledAsync();
        Assert.Equal(["0", "25", "50", "75", "100", "125"], whole);
        Assert.Equal(["30", "40", "50", "60", "70"], zoomed);
    }

    [Fact]
    public async Task AShiftedChartOfAGroupShowsNoTooltipWithTheOthers()
    {
        opened = await app.OpenAsync(string.Empty, ForcedMode ?? "server");
        var charts = opened.Page.Locator(".mussel-chart[data-group=monitor]");
        await charts.Nth(1).EvaluateAsync("chart => chart.classList.add('mussel-shifted')");

        await charts.First.Locator("svg").First.HoverAsync();

        await Expect(charts.First.Locator(".mussel-tooltip")).ToBeVisibleAsync();
        await Expect(charts.Nth(2).Locator(".mussel-tooltip")).ToBeVisibleAsync();
        await Expect(charts.Nth(1).Locator(".mussel-tooltip")).ToBeHiddenAsync();
    }

    private static async Task<Places> PlacesAsync(ILocator chart) =>
        JsonSerializer.Deserialize<Places>(await chart.EvaluateAsync<string>(
            """
            chart => {
                const left = selector => [...chart.querySelectorAll(selector)].map(x => x.getBoundingClientRect().left);
                const texts = [...chart.querySelectorAll('.mussel-pan-axis text')].map(x => x.textContent);
                const area = chart.querySelector('.mussel-pan-area');
                return JSON.stringify({
                    Times: left('.mussel-pan-axis text').map((x, index) => ({ Text: texts[index], Left: x })),
                    Shapes: left('.mussel-stroke path, .mussel-timeline-bands rect'),
                    Fixed: left('.mussel-axis > g:not(.mussel-pan) > g > text, .mussel-view-label[text-anchor=start]'),
                    Cursor: getComputedStyle(area).cursor,
                    Tooltip: !chart.querySelector('.mussel-tooltip').hidden
                });
            }
            """).ConfigureAwait(true));

    private static Task<double> BandRightAsync(IPage page) =>
        page.EvaluateAsync<double>("() => document.querySelector('.mussel-chart[data-range] .mussel-range rect')?.getBoundingClientRect().right ?? -1");

    private readonly record struct Place(string Text, double Left);

    private readonly record struct Places(Place[] Times, double[] Shapes, double[] Fixed, string Cursor, bool Tooltip);
}
