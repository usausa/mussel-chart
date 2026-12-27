namespace MusselChart.E2ETests;

using System.Collections.Concurrent;
using System.Text.Json;

public sealed class SamplePage(IBrowserContext context, IPage page, Func<string> appLog) : IAsyncDisposable
{
    private readonly ConcurrentQueue<string> events = new();

    public IPage Page => page;

    public ILocator Legend => page.Locator("input[data-action=legend]");

    public ILocator Probes => page.Locator("body > [style*='-100000px']");

    public ILocator Card(string view) => page.Locator($".sample-card:has([data-view={view}])");

    public ILocator Message(string view) => page.Locator($".export-menu:has([data-view={view}]) .mud-error-text");

    public async Task OpenMenuAsync(string view)
    {
        await Assertions.Expect(page.Locator("[data-action^=export-]")).ToHaveCountAsync(0).ConfigureAwait(true);
        await page.Locator($"[data-action=export][data-view={view}] button").ClickAsync().ConfigureAwait(true);
    }

    public Task<int[]> SizeAsync(string view) =>
        page.EvaluateAsync<int[]>(
            """
            view => {
                const content = document.querySelector(`[data-view="${view}"]`).closest('.sample-card').lastElementChild;
                const root = content.matches('[class*="mussel-"]') ? content : content.querySelector('[class*="mussel-"]');
                const frame = root.getBoundingClientRect();
                const scroller = root.querySelector('.mussel-scroll');
                const width = Math.ceil(frame.width - 0.05) + (scroller ? scroller.scrollWidth - scroller.clientWidth : 0);
                const height = Math.ceil(frame.height - 0.05) - (scroller ? 12 : 0);
                let [left, right] = [0, width];
                for (const text of root.querySelectorAll('svg text')) {
                    if ((getComputedStyle(text).visibility !== 'visible') || text.closest('.mussel-tooltip, .mussel-cross, .mussel-hover, .mussel-range')) {
                        continue;
                    }

                    const matrix = text.getScreenCTM();
                    for (let index = 0; index < text.getNumberOfChars(); index++) {
                        const extent = text.getExtentOfChar(index);
                        for (const x of [extent.x, extent.x + extent.width]) {
                            const point = new DOMPoint(x, extent.y + (extent.height / 2)).matrixTransform(matrix);
                            left = Math.min(left, Math.round((point.x - frame.left) * 100) / 100);
                            right = Math.max(right, Math.round((point.x - frame.left) * 100) / 100);
                        }
                    }
                }

                return [(right > width + 1 ? Math.ceil(right) : width) - (left < -1 ? Math.floor(left) : 0), height];
            }
            """,
            view);

    public Task HoverAsync(string view) =>
        page.EvaluateAsync(
            """
            view => {
                const chart = document.querySelector(`[data-view="${view}"]`).closest('.sample-card').querySelector('.mussel-chart');
                const rect = chart.querySelector('.mussel-plot').getBoundingClientRect();
                chart.dispatchEvent(new PointerEvent('pointermove', { clientX: rect.left + (rect.width / 2), clientY: rect.top + (rect.height / 2), pointerId: 1, pointerType: 'mouse', isPrimary: true, bubbles: true }));
            }
            """,
            view);

    public void Watch()
    {
        page.Console += (_, m) => events.Enqueue($"{DateTime.Now:HH:mm:ss.fff} console {m.Type}: {m.Text}");
        page.PageError += (_, e) => events.Enqueue($"{DateTime.Now:HH:mm:ss.fff} pageerror: {e}");
        page.RequestFailed += (_, r) => events.Enqueue($"{DateTime.Now:HH:mm:ss.fff} requestfailed: {r.Url} {r.Failure}");
        page.FrameNavigated += (_, f) => events.Enqueue($"{DateTime.Now:HH:mm:ss.fff} navigated: {f.Url}");
    }

    public Task WaitForChartsAsync() =>
        page.WaitForFunctionAsync(
            "() => { const roots = document.querySelectorAll('.mussel-chart, .mussel-view-plot'); return (roots.length > 0) && [...roots].every((root) => root.hasAttribute('data-attached')) && (document.querySelector('.mussel-unmeasured, .mussel-prerendering') === null); }",
            null,
            new() { Timeout = 30_000 });

    public ValueTask DisposeAsync() => CloseAsync(TestContext.Current.TestState?.Result == TestResult.Failed);

    public async ValueTask CloseAsync(bool failed)
    {
        try
        {
            if (failed && (Environment.GetEnvironmentVariable("MUSSELCHART_E2E_DUMP") is { Length: > 0 } folder))
            {
                await DumpAsync(folder).ConfigureAwait(false);
            }
        }
        finally
        {
            await context.DisposeAsync().ConfigureAwait(false);
        }
    }

    private async Task DumpAsync(string folder)
    {
        Directory.CreateDirectory(folder);
        var name = String.Concat((TestContext.Current.Test?.TestDisplayName ?? "test").Select(static x => Char.IsAsciiLetterOrDigit(x) ? x : '_'));
        string state;
        try
        {
            var data = await page.EvaluateAsync<JsonElement>(
                """
                () => {
                    const error = document.getElementById('blazor-error-ui');
                    return {
                        url: location.href,
                        roots: [...document.querySelectorAll('.mussel-chart, .mussel-view-plot')].map((root) => ({ attached: root.hasAttribute('data-attached'), root: root.getAttribute('class'), svg: root.querySelector('svg')?.getAttribute('class') })),
                        messages: [...document.querySelectorAll('.export-menu .mud-error-text')].map((message) => message.textContent),
                        errorUi: error ? getComputedStyle(error).display : null
                    };
                }
                """).ConfigureAwait(false);
            state = data.GetRawText();
        }
        catch (PlaywrightException e)
        {
            state = e.Message;
        }

        try
        {
            await page.ScreenshotAsync(new() { Path = Path.Combine(folder, name + ".png"), FullPage = true }).ConfigureAwait(false);
        }
        catch (Exception e) when (e is PlaywrightException or TimeoutException)
        {
            state += $"{Environment.NewLine}screenshot: {e.Message}";
        }

        await File.WriteAllTextAsync(Path.Combine(folder, name + ".txt"), $"{state}{Environment.NewLine}{String.Join(Environment.NewLine, events)}{Environment.NewLine}--- app{Environment.NewLine}{appLog()}").ConfigureAwait(false);
    }
}
