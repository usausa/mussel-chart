namespace MusselChart.E2ETests;

using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using System.Text.RegularExpressions;

using static Microsoft.Playwright.Assertions;

public sealed partial class ExportE2ETests(AppFixture app) : IClassFixture<AppFixture>, IAsyncDisposable
{
    private static readonly string? ForcedMode = Environment.GetEnvironmentVariable("MUSSELCHART_E2E_MODE");

    private static readonly (string View, string[] Texts)[] Views =
    [
        ("chart", ["Tokyo", "Osaka", "Mean"]),
        ("bars", ["web-01", "web-40", "CPU"]),
        ("pie", ["Total", "Housing", "45%"]),
        ("radial", ["CPU"]),
        ("radar", ["Speed", "Product A"]),
        ("heatmap", ["web-01", "00:00"]),
        ("timeline", ["web-01", "Running"]),
        ("stat", ["Requests"]),
        ("gauge", ["C: System"]),
        ("sparkline", [])
    ];

    private static readonly string[] Removed = [" class=", " style=", " data-", "vector-effect", "foreignObject", "dominant-baseline", "translate(", "scale(", "<title"];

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
    public async Task EveryViewIsWrittenAsAPlainSvgOfItsFrameAndTheLabelsThatStickOut(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var language = await sample.Page.EvaluateAsync<string>("() => document.documentElement.lang");
        var problems = new List<string>();

        foreach (var (view, texts) in Views)
        {
            var size = await sample.SizeAsync(view);
            var text = await SvgAsync(sample, view);

            var written = SvgSize(text);
            if (!text.StartsWith($"<svg xmlns=\"http://www.w3.org/2000/svg\" xml:lang=\"{language}\" ", StringComparison.Ordinal) || !written.SequenceEqual(size))
            {
                problems.Add($"{view}: {size[0]}x{size[1]} {written[0]}x{written[1]}");
            }

            problems.AddRange(texts.Where(x => !text.Contains($">{x}<", StringComparison.Ordinal)).Select(x => $"{view}: no {x}"));
            problems.AddRange(Removed.Where(x => text.Contains(x, StringComparison.Ordinal)).Select(x => $"{view}: {x}"));
        }

        Assert.Empty(problems);
        await Expect(sample.Probes).ToHaveCountAsync(0);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task ImagesComeAsPngAndJpegAtTheScaleOnTheColorBehindTheView(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);

        var svg = await SvgAsync(sample, "chart");
        var png = await DownloadAsync(sample, "chart", "png", "chart.png");
        var jpeg = await DownloadAsync(sample, "chart", "jpeg", "chart.jpg");

        var size = SvgSize(svg);
        Assert.Contains($"<rect x=\"0\" y=\"0\" width=\"{size[0]}\" height=\"{size[1]}\" fill=\"#", svg, StringComparison.Ordinal);
        Assert.Equal([0x89, 0x50, 0x4E, 0x47], png[..4]);
        Assert.Equal([size[0] * 2, size[1] * 2], PngSize(png));
        Assert.Equal(255, FirstAlpha(png));
        Assert.Equal([0xFF, 0xD8, 0xFF], jpeg[..3]);
        Assert.Equal([size[0] * 2, size[1] * 2], JpegSize(jpeg));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheQueryGivesAnImageAtTheSizeOfTheViewWithoutABackground(string mode)
    {
        var sample = await OpenAsync("?scale=1&background=transparent", mode);

        var svg = await SvgAsync(sample, "chart");
        var png = await DownloadAsync(sample, "chart", "png", "chart.png");

        var size = SvgSize(svg);
        Assert.DoesNotContain($"<rect x=\"0\" y=\"0\" width=\"{size[0]}\" height=\"{size[1]}\"", svg, StringComparison.Ordinal);
        Assert.Equal(size, PngSize(png));
        Assert.Equal(0, FirstAlpha(png));
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheBarsOfAGaugeAndTheColorOfATileLieOnWholePixels(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        await sample.Page.AddStyleTagAsync(new() { Content = ".mussel-gauge, .mussel-stat { margin: 0.35px 0.4px 0 0.3px; }" });

        foreach (var view in new[] { "gauge", "stat" })
        {
            var rects = RectPattern().Matches(await SvgAsync(sample, view)).Select(static x => x.Groups.Values.Skip(1).Select(static y => Double.Parse(y.Value, CultureInfo.InvariantCulture)).ToArray()).ToList();

            Assert.NotEmpty(rects);
            Assert.All(rects, static x => Assert.Equal([Math.Round(x[1]), Math.Round(x[1] + x[3])], [x[1], Math.Round(x[1] + x[3], 2)]));
            Assert.Contains(rects, static x => (x[2] > 50) && (Math.Abs(x[0] + x[2] - Math.Round(x[0] + x[2])) < 0.011));
        }
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheLegendSwitchLeavesTheLegendsOut(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        Assert.Contains(">Mean<", await SvgAsync(sample, "chart"), StringComparison.Ordinal);
        Assert.Contains(">Housing<", await SvgAsync(sample, "pie"), StringComparison.Ordinal);

        await sample.Legend.ClickAsync();
        await Expect(sample.Legend).Not.ToBeCheckedAsync();
        var chart = await SvgAsync(sample, "chart");
        var pie = await SvgAsync(sample, "pie");

        Assert.DoesNotContain(">Mean<", chart, StringComparison.Ordinal);
        Assert.DoesNotContain(">Housing<", pie, StringComparison.Ordinal);
        Assert.Equal(240, SvgSize(chart)[1]);
        Assert.Equal(240, SvgSize(pie)[1]);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task TheTooltipAndTheCrosshairAreLeftOut(string mode)
    {
        var sample = await OpenAsync(string.Empty, mode);
        var plain = await SvgAsync(sample, "chart");

        await sample.OpenMenuAsync("chart");
        await sample.HoverAsync("chart");
        await Expect(sample.Card("chart").Locator(".mussel-tooltip")).ToBeVisibleAsync();
        await Expect(sample.Card("chart").Locator(".mussel-cross").First).ToHaveAttributeAsync("visibility", "visible");
        var hovered = Encoding.UTF8.GetString(await TakeAsync(sample, "svg", "chart.svg"));

        await Expect(sample.Card("chart").Locator(".mussel-tooltip")).ToBeVisibleAsync();
        Assert.Equal(IdPattern().Replace(plain, "mussel-"), IdPattern().Replace(hovered, "mussel-"));
    }

    [Fact]
    public async Task AShiftedViewIsWrittenWhereItIsDrawn()
    {
        var sample = await OpenAsync(string.Empty, "server");

        foreach (var (view, root) in new[] { ("chart", ".mussel-chart"), ("timeline", ".mussel-view-plot") })
        {
            var plain = await SvgAsync(sample, view);
            var target = sample.Card(view).Locator(root);
            await target.EvaluateAsync(
                """
                x => {
                    x.classList.add('mussel-shifted');
                    for (const part of x.querySelectorAll('.mussel-pan')) {
                        part.style.translate = '80px 5px';
                        part.parentNode.style.clipPath = 'inset(20px)';
                    }
                }
                """);
            var shifted = await SvgAsync(sample, view);

            Assert.Equal(IdPattern().Replace(plain, "mussel-"), IdPattern().Replace(shifted, "mussel-"));
            Assert.Equal(["80px 5px inset(20px)"], await target.EvaluateAsync<string[]>("x => [...new Set([...x.querySelectorAll('.mussel-pan')].map(part => `${part.style.translate} ${part.parentNode.style.clipPath}`))]"));
        }
    }

    [Fact]
    public async Task AWideChartIsWrittenWholeWhereverItAndThePageAreScrolled()
    {
        var sample = await OpenAsync(string.Empty, "server");
        var scroller = sample.Card("bars").Locator(".mussel-scroll");
        await sample.Page.EvaluateAsync("() => scrollTo({ top: document.documentElement.scrollHeight, behavior: 'instant' })");
        var whole = await SvgAsync(sample, "bars");

        await sample.Page.EvaluateAsync("() => scrollBy({ top: -60, behavior: 'instant' })");
        await scroller.EvaluateAsync("x => { x.scrollLeft = 300; }");
        var scrolled = await SvgAsync(sample, "bars");
        var png = await DownloadAsync(sample, "bars", "png", "bars.png");

        var last = Numbers(LastServerPattern().Match(whole))[0];
        Assert.All(ClipPattern().Matches(whole).Select(Numbers), x => Assert.True(x[0] + x[1] > last));
        Assert.Equal(IdPattern().Replace(whole, "mussel-"), IdPattern().Replace(scrolled, "mussel-"));
        Assert.Equal(SvgSize(whole).Select(static x => x * 2), PngSize(png));
        await Expect(scroller).ToHaveJSPropertyAsync("scrollLeft", 300);
    }

    [Fact]
    public async Task TheBoxOfAWideChartIsWrittenAtItsWholeSize()
    {
        var sample = await OpenAsync(string.Empty, "server");
        await sample.Card("bars").Locator(".mussel-chart").EvaluateAsync("x => { x.style.cssText = 'overflow: hidden; background: #123456'; }");
        var size = await sample.SizeAsync("bars");

        var svg = await SvgAsync(sample, "bars");

        Assert.Equal(size, SvgSize(svg));
        Assert.Equal(size, BoxSize(svg));
        Assert.Contains(">web-40<", svg, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AnImageDroppedWhileItIsBuiltIsNotKept()
    {
        var sample = await OpenAsync(string.Empty, "server");

        var sizes = await sample.Page.EvaluateAsync<int[]>(
            """
            async () => {
                const { exportView, takeExport, dropExport } = await import('./_content/MusselChart/MusselChartExport.js');
                const root = document.querySelector('.mussel-chart');
                const kept = exportView(root, -1, 'png', true, true, true, 1, 0.92);
                const dropped = exportView(root, -2, 'png', true, true, true, 1, 0.92);
                dropExport(root, -2);
                await Promise.all([kept, dropped]);
                return [takeExport(root, -1).size, takeExport(root, -1).size, takeExport(root, -2).size];
            }
            """);

        Assert.True(sizes[0] > 0);
        Assert.Equal([0, 0], sizes[1..]);
    }

    [Theory]
    [MemberData(nameof(Modes))]
    public async Task AnImageTooLargeForTheBrowserGivesTheReason(string mode)
    {
        var sample = await OpenAsync("?scale=100", mode);

        await sample.OpenMenuAsync("chart");
        await sample.Page.Locator("[data-action=export-png]").ClickAsync();

        await Expect(sample.Message("chart")).ToHaveTextAsync("The image is too large for the browser.");
        await Expect(sample.Probes).ToHaveCountAsync(0);
    }

    [GeneratedRegex("<rect x=\"([-0-9.]+)\" y=\"([-0-9.]+)\" width=\"([0-9.]+)\" height=\"([0-9.]+)\"")]
    private static partial Regex RectPattern();

    [GeneratedRegex("^<svg[^>]* width=\"([0-9]+)\" height=\"([0-9]+)\"")]
    private static partial Regex SizePattern();

    [GeneratedRegex("mussel-[0-9a-z]+-")]
    private static partial Regex IdPattern();

    [GeneratedRegex("<rect x=\"0\" y=\"0\" width=\"([0-9.]+)\" height=\"([0-9.]+)\" fill=\"#123456\"")]
    private static partial Regex BoxPattern();

    [GeneratedRegex("<clipPath[^>]*><rect x=\"([-0-9.]+)\" y=\"[-0-9.]+\" width=\"([0-9.]+)\"")]
    private static partial Regex ClipPattern();

    [GeneratedRegex("<text x=\"([0-9.]+)\"[^>]*>web-40<")]
    private static partial Regex LastServerPattern();

    private static int[] SvgSize(string svg)
    {
        var match = SizePattern().Match(svg);
        return [Int32.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture), Int32.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture)];
    }

    private static int[] BoxSize(string svg) => [.. Numbers(BoxPattern().Match(svg)).Select(static x => (int)Math.Ceiling(x))];

    private static double[] Numbers(Match match) => [.. match.Groups.Values.Skip(1).Select(static x => Double.Parse(x.Value, CultureInfo.InvariantCulture))];

    private static int[] PngSize(byte[] png) => [BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16, 4)), BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20, 4))];

    private static int FirstAlpha(byte[] png)
    {
        using var data = new MemoryStream();
        for (var offset = 8; offset < png.Length;)
        {
            var length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset, 4));
            if (png.AsSpan(offset + 4, 4).SequenceEqual("IDAT"u8))
            {
                data.Write(png, offset + 8, length);
            }

            offset += length + 12;
        }

        data.Position = 0;
        using var pixels = new ZLibStream(data, CompressionMode.Decompress);
        var first = new byte[5];
        pixels.ReadExactly(first);
        return png[25] == 6 ? first[4] : 255;
    }

    private static int[] JpegSize(byte[] jpeg)
    {
        var offset = 2;
        while (jpeg[offset + 1] is not (0xC0 or 0xC1 or 0xC2))
        {
            offset += 2 + BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(offset + 2, 2));
        }

        return [BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(offset + 7, 2)), BinaryPrimitives.ReadUInt16BigEndian(jpeg.AsSpan(offset + 5, 2))];
    }

    private static async Task<string> SvgAsync(SamplePage sample, string view) =>
        Encoding.UTF8.GetString(await DownloadAsync(sample, view, "svg", $"{view}.svg").ConfigureAwait(true));

    private static async Task<byte[]> DownloadAsync(SamplePage sample, string view, string format, string name)
    {
        await sample.OpenMenuAsync(view).ConfigureAwait(true);
        return await TakeAsync(sample, format, name).ConfigureAwait(true);
    }

    private static async Task<byte[]> TakeAsync(SamplePage sample, string format, string name)
    {
        var download = await sample.Page.RunAndWaitForDownloadAsync(() => sample.Page.Locator($"[data-action=export-{format}]").ClickAsync()).ConfigureAwait(true);
        Assert.Equal(name, download.SuggestedFilename);
        var path = await download.PathAsync().ConfigureAwait(true);
        return await File.ReadAllBytesAsync(path).ConfigureAwait(true);
    }

    private async Task<SamplePage> OpenAsync(string path, string mode) =>
        opened = await app.OpenAsync($"export{path}", ForcedMode ?? mode).ConfigureAwait(true);
}
