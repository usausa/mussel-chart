namespace MusselChart.E2ETests;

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

    private static Task<double> BandRightAsync(IPage page) =>
        page.EvaluateAsync<double>("() => document.querySelector('.mussel-chart[data-range] .mussel-range rect')?.getBoundingClientRect().right ?? -1");
}
