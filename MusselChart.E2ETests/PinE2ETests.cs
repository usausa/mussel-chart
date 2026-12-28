namespace MusselChart.E2ETests;

using System.Globalization;
using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed class PinE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private static readonly string? ForcedMode = Environment.GetEnvironmentVariable("MUSSELCHART_E2E_MODE");

    private static readonly Regex Pinned = new("mussel-pinned");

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
    public async Task APinnedTimeMovesWithTheDataUntilThePointerPressesElsewhere(string mode)
    {
        opened = await app.OpenAsync(string.Empty, ForcedMode ?? mode);
        var page = opened.Page;
        var chart = page.Locator(".mussel-chart").First;
        var tooltip = chart.Locator(".mussel-tooltip");
        var cross = chart.Locator(".mussel-cross").First;
        await Expect(chart).ToHaveAttributeAsync("data-attached", string.Empty);
        var svg = await chart.Locator("svg").First.BoundingBoxAsync() ?? throw new InvalidOperationException("The chart is not shown.");

        await page.Mouse.ClickAsync(svg.X + (svg.Width * 0.6f), svg.Y + (svg.Height * 0.4f));
        await Expect(tooltip).ToHaveClassAsync(Pinned);
        await Expect(tooltip).ToBeVisibleAsync();
        var title = await tooltip.Locator(".mussel-tooltip-time").InnerTextAsync();
        var start = await PlaceAsync(cross);
        await page.Mouse.MoveAsync(svg.X + (svg.Width * 0.3f), svg.Y + (svg.Height * 0.4f));
        await page.WaitForFunctionAsync("start => Number(document.querySelector('.mussel-chart .mussel-cross').getAttribute('x1')) < start - 4", start);

        await Expect(tooltip.Locator(".mussel-tooltip-time")).ToHaveTextAsync(title);
        await Expect(cross).ToHaveAttributeAsync("visibility", "visible");
        await page.Mouse.ClickAsync(svg.X + (svg.Width / 2), svg.Y - 200);
        await Expect(tooltip).ToBeHiddenAsync();
        await Expect(tooltip).Not.ToHaveClassAsync(Pinned);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ATapThatTakesASelectedBarOutEndsThePin(string mode)
    {
        opened = await app.OpenAsync("bars", ForcedMode ?? mode);
        var chart = opened.Page.Locator(".mussel-chart[data-select]").First;
        var tooltip = chart.Locator(".mussel-tooltip");
        var selected = chart.Locator(".mussel-selected");
        var bar = chart.Locator(".mussel-bars rect").Nth(1);
        await Expect(chart).ToHaveAttributeAsync("data-attached", string.Empty);

        await bar.ClickAsync();
        await Expect(selected).Not.ToHaveCountAsync(0);
        await Expect(tooltip).ToHaveClassAsync(Pinned);
        await opened.Page.Keyboard.PressAsync("Escape");
        await Expect(tooltip).ToBeHiddenAsync();
        await Expect(selected).Not.ToHaveCountAsync(0);
        await bar.ClickAsync();
        await Expect(selected).ToHaveCountAsync(0);
        await Expect(tooltip).Not.ToHaveClassAsync(Pinned);
    }

    private static async Task<double> PlaceAsync(ILocator cross) => Double.Parse(await cross.GetAttributeAsync("x1").ConfigureAwait(true) ?? string.Empty, CultureInfo.InvariantCulture);
}
