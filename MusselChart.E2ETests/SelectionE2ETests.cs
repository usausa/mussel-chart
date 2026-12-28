namespace MusselChart.E2ETests;

using static Microsoft.Playwright.Assertions;

public sealed class SelectionE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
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
    public async Task AStateBandIsFramedAndTheFrameFollowsTheRangeOfADrag(string mode)
    {
        opened = await app.OpenAsync("timeline", ForcedMode ?? mode);
        var page = opened.Page;
        var view = page.Locator(".mussel-timeline").First;
        var band = view.Locator(".mussel-timeline-bands rect").Nth(1);
        var frame = view.Locator(".mussel-timeline-selection rect");

        await band.ClickAsync();
        await Expect(frame).ToHaveCountAsync(1);
        var before = await frame.BoundingBoxAsync() ?? throw new InvalidOperationException("The frame is not shown.");
        await page.Mouse.MoveAsync(before.X - 40, before.Y + 20);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(before.X + before.Width + 40, before.Y + 20, new() { Steps = 5 });
        await page.Mouse.UpAsync();
        await page.WaitForFunctionAsync("width => document.querySelector('.mussel-timeline-selection rect')?.getBoundingClientRect().width > width * 2", before.Width);

        var after = await frame.BoundingBoxAsync() ?? throw new InvalidOperationException("The frame is not shown.");
        await page.Mouse.ClickAsync(after.X + (after.Width / 2), after.Y + (after.Height / 2));
        await Expect(frame).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task GaugeRowsAreAddedByClicksButNotByADragAndClearedBetweenThem(string mode)
    {
        opened = await app.OpenAsync("timeline", ForcedMode ?? mode);
        var page = opened.Page;
        await page.Locator("a[href=widgets]").ClickAsync();
        var gauge = page.Locator(".mussel-gauge-left");
        var rows = gauge.Locator(".mussel-gauge-row");
        var lit = gauge.Locator(".mussel-gauge-row:not(.mussel-dimmed) .mussel-gauge-label");
        await gauge.ScrollIntoViewIfNeededAsync();

        await rows.Nth(1).ClickAsync();
        await Expect(lit).ToHaveTextAsync(["D: Data"]);
        await rows.Nth(3).Locator(".mussel-gauge-value").ClickAsync();
        await Expect(lit).ToHaveTextAsync(["D: Data", "F: Backup"]);
        var row = await rows.Nth(2).BoundingBoxAsync() ?? throw new InvalidOperationException("The row is not shown.");
        await page.Mouse.MoveAsync(row.X + 100, row.Y + 5);
        await page.Mouse.DownAsync();
        await page.Mouse.MoveAsync(row.X + 140, row.Y + 5);
        await page.Mouse.UpAsync();
        await rows.Nth(1).ClickAsync();
        await Expect(lit).ToHaveTextAsync(["F: Backup"]);
        await page.Mouse.ClickAsync(row.X + 100, row.Y - 6);
        await Expect(gauge.Locator(".mussel-dimmed")).ToHaveCountAsync(0);
    }
}
