namespace MusselChart.E2ETests;

using static Microsoft.Playwright.Assertions;

public sealed class StatE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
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
    public async Task AnAutoTileChoosesItsLayoutFromItsOwnSizeEvenWhenItsHostHasNoHeight()
    {
        opened = await app.OpenAsync("widgets", ForcedMode ?? "server", charts: false);
        var page = opened.Page;
        await Expect(page.Locator(".mussel-stat-auto")).ToBeVisibleAsync();

        Assert.Equal("block", await LayoutAsync(page, 200, null));
        Assert.Equal("flex", await LayoutAsync(page, 215, null));
        Assert.Equal("block", await LayoutAsync(page, 200, 120));
    }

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
                const layout = getComputedStyle(host.querySelector('.mussel-stat-header')).display;
                host.remove();
                return layout;
            }
            """,
            new { width, height });
}
