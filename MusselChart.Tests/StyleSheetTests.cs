namespace MusselChart;

using System.Text.RegularExpressions;

public sealed partial class StyleSheetTests
{
    [Fact]
    public void EveryThemeVariableIsDeclaredWithoutSpecificity()
    {
        var css = File.ReadAllText(Path.Combine(TestPaths.Root, "MusselChart", "wwwroot", "MusselChart.css"));

        var selectors = Rule().Matches(css)
            .Where(static x => Declaration().IsMatch(x.Groups["body"].Value))
            .SelectMany(static x => TopLevelComma().Split(x.Groups["selector"].Value))
            .Select(static x => x.Trim())
            .ToList();

        Assert.NotEmpty(selectors);
        Assert.All(selectors, static x => Assert.Matches(WhereOnly(), x));
    }

    [Fact]
    public void ScopedStyleSheetsDeclareNoThemeVariables()
    {
        var files = Directory.GetFiles(Path.Combine(TestPaths.Root, "MusselChart"), "*.razor.css", SearchOption.AllDirectories);

        Assert.NotEmpty(files);
        Assert.All(files, static x => Assert.DoesNotContain(Rule().Matches(File.ReadAllText(x)), static y => Declaration().IsMatch(y.Groups["body"].Value)));
    }

    [Theory]
    [InlineData("MusselChartView.razor.css", ".mussel-chart")]
    [InlineData("Internal/ChartFrame.razor.css", ".mussel-view")]
    [InlineData("MusselStatView.razor.css", ".mussel-stat")]
    [InlineData("MusselBarGaugeView.razor.css", ".mussel-gauge")]
    public void EveryViewWithTextTakesTheFontFamilyOfTheTheme(string file, string root)
    {
        var css = File.ReadAllText(Path.Combine(TestPaths.Root, "MusselChart", file));

        var body = Rule().Matches(css).Single(x => x.Groups["selector"].Value.Trim() == root).Groups["body"].Value;

        Assert.Contains("font-family: var(--mussel-font-family, inherit);", body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(".mussel-gauge-vertical", "grid-auto-flow: column;")]
    [InlineData(".mussel-gauge-vertical .mussel-gauge-row", "grid-template-areas: \"value\" \"bar\" \"label\";")]
    [InlineData(".mussel-gauge-vertical .mussel-gauge-bar", "transform: scaleY(-1);")]
    public void AVerticalGaugeLaysItsRowsOutAsColumnsThatGrowUpward(string selector, string declaration)
    {
        var css = File.ReadAllText(Path.Combine(TestPaths.Root, "MusselChart", "MusselBarGaugeView.razor.css"));

        var body = Rule().Matches(css).Single(x => x.Groups["selector"].Value.Trim() == selector).Groups["body"].Value;

        Assert.Contains(declaration, body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("MusselChartView.razor.css", ".mussel-legend-marker", "display: inline-block;")]
    [InlineData("MusselChartView.razor.css", ".mussel-legend-arrow", "display: inline-block;")]
    [InlineData("MusselRadialBarView.razor.css", ".mussel-radial-sweep div", "-webkit-print-color-adjust: exact;")]
    [InlineData("MusselRadialBarView.razor.css", ".mussel-radial-sweep div", " print-color-adjust: exact;")]
    public void PartsKeepTheirLookUnderTheStylesOfThePageAndOnPaper(string file, string selector, string declaration)
    {
        var css = File.ReadAllText(Path.Combine(TestPaths.Root, "MusselChart", file));

        var body = Rule().Matches(css).First(x => x.Groups["selector"].Value.Trim() == selector).Groups["body"].Value;

        Assert.Contains(declaration, body, StringComparison.Ordinal);
    }

    [Fact]
    public void AxisTitlesAreWrittenAsTheLabelsAre()
    {
        var css = File.ReadAllText(Path.Combine(TestPaths.Root, "MusselChart", "MusselChartView.razor.css"));

        var rule = Rule().Matches(css).Single(static x => TopLevelComma().Split(x.Groups["selector"].Value).Select(static y => y.Trim()).Contains(".mussel-axis-title text"));

        Assert.Contains(".mussel-axis text", rule.Groups["selector"].Value, StringComparison.Ordinal);
        Assert.Contains("font-size: 11px;", rule.Groups["body"].Value, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAutoTileTakesTheHorizontalLayoutWhenItIsTwoAndAHalfTimesAsWideAsItIsHigh()
    {
        var css = File.ReadAllText(Path.Combine(TestPaths.Root, "MusselChart", "MusselStatView.razor.css"));
        var rules = Rule().Matches(css).ToDictionary(static x => x.Groups["selector"].Value.Trim(), static x => x.Groups["body"].Value.Trim(), StringComparer.Ordinal);
        var wide = WideContainer().Match(css);

        Assert.Equal("display: grid;", rules[".mussel-stat-auto"]);
        Assert.Equal("container-type: size;", rules[".mussel-stat-frame"]);
        Assert.True(wide.Success);
        var auto = Rule().Matches(wide.Groups["body"].Value).ToDictionary(static x => x.Groups["selector"].Value.Trim(), static x => Spaces().Replace(x.Groups["body"].Value.Trim(), " "), StringComparer.Ordinal);
        Assert.True(auto.Remove(".mussel-stat-auto .mussel-stat-tall", out var tall));
        Assert.Equal("display: none;", tall);
        Assert.Equal("display: none;", rules[".mussel-stat-wide"]);
        var horizontal = rules
            .Where(static x => x.Key.StartsWith(".mussel-stat-horizontal ", StringComparison.Ordinal))
            .ToDictionary(static x => x.Key.Replace(".mussel-stat-horizontal ", ".mussel-stat-auto ", StringComparison.Ordinal), static x => Spaces().Replace(x.Value, " "), StringComparer.Ordinal);
        Assert.Contains(".mussel-stat-auto .mussel-stat-header", horizontal.Keys);
        Assert.Equal(horizontal, auto);
    }

    [Fact]
    public void TheLengthOfABasicBarMovesForASecondAndARowFadesUnlessMotionIsReduced()
    {
        var css = File.ReadAllText(Path.Combine(TestPaths.Root, "MusselChart", "MusselBarGaugeView.razor.css"));
        var rules = Rule().Matches(css).ToDictionary(static x => x.Groups["selector"].Value.Trim(), static x => x.Groups["body"].Value.Trim(), StringComparer.Ordinal);
        var reduced = ReducedMotionMedia().Match(css);

        Assert.Equal("transition: width 1s, height 1s;", rules[".mussel-gauge-fill"]);
        Assert.Equal("transition: x 1s, y 1s;", rules[".mussel-gauge-end"]);
        Assert.Contains("transition: opacity 150ms;", rules[".mussel-gauge-row"], StringComparison.Ordinal);
        Assert.True(reduced.Success);
        var rule = Assert.Single(Rule().Matches(reduced.Groups["body"].Value));
        Assert.Equal([".mussel-gauge-row", ".mussel-gauge-fill", ".mussel-gauge-end"], TopLevelComma().Split(rule.Groups["selector"].Value).Select(static x => x.Trim()));
        Assert.Equal("transition: none;", rule.Groups["body"].Value.Trim());
    }

    [Theory]
    [InlineData("MusselPieChartView.razor.css", ".mussel-slices-hover:hover .mussel-slice:not(:hover)")]
    [InlineData("MusselRadialBarView.razor.css", ".mussel-rings-hover:hover .mussel-ring:not(:hover)")]
    public void DimmingTheOthersNeedsAPointerThatHovers(string file, string selector)
    {
        var css = File.ReadAllText(Path.Combine(TestPaths.Root, "MusselChart", file));

        var media = HoverMedia().Match(css);

        Assert.True(media.Success);
        Assert.Contains(Rule().Matches(media.Groups["body"].Value), x => x.Groups["selector"].Value.Trim() == selector);
    }

    [Fact]
    public void ThresholdsAreGrayOnlyWithoutALevelOrAColor()
    {
        var css = File.ReadAllText(Path.Combine(TestPaths.Root, "MusselChart", "MusselChartView.razor.css"));
        string[] levels = ["mussel-neutral", "mussel-good", "mussel-warning", "mussel-serious", "mussel-critical"];

        var painted = Rule().Matches(css)
            .Where(static x => Paint().IsMatch(x.Groups["body"].Value))
            .SelectMany(static x => TopLevelComma().Split(x.Groups["selector"].Value))
            .Select(static x => x.Trim())
            .Where(static x => x.Contains("mussel-threshold", StringComparison.Ordinal) || x.Contains("mussel-band", StringComparison.Ordinal))
            .ToList();

        Assert.NotEmpty(painted);
        Assert.All(painted, x => Assert.Contains(levels, y => x.Contains(y, StringComparison.Ordinal)));
        Assert.Contains(".mussel-band.mussel-neutral", painted);
        Assert.Contains(".mussel-neutral .mussel-threshold-label", painted);
    }

    [Fact]
    public void ThresholdBandsHaveNoOutline()
    {
        var css = File.ReadAllText(Path.Combine(TestPaths.Root, "MusselChart", "MusselChartView.razor.css"));

        var stroked = Rule().Matches(css)
            .Where(static x => Stroke().IsMatch(x.Groups["body"].Value))
            .SelectMany(static x => TopLevelComma().Split(x.Groups["selector"].Value))
            .Select(static x => x.Trim())
            .ToList();

        Assert.Contains(".mussel-good .mussel-threshold", stroked);
        Assert.Contains(".mussel-neutral .mussel-threshold", stroked);
        Assert.DoesNotContain(stroked, static x => x.Contains("mussel-band", StringComparison.Ordinal));
    }

    [Fact]
    public void CornersAreNotRounded()
    {
        var files = Directory.GetFiles(Path.Combine(TestPaths.Root, "MusselChart"), "*.razor.css", SearchOption.AllDirectories)
            .Append(Path.Combine(TestPaths.Root, "MusselChart", "wwwroot", "MusselChart.css"))
            .ToList();
        var example = Rule().Matches(File.ReadAllText(Path.Combine(TestPaths.Root, "Example.Client", "wwwroot", "css", "app.css")))
            .Where(static x => !x.Groups["selector"].Value.Contains("components-reconnect", StringComparison.Ordinal))
            .Select(static x => x.Value)
            .ToList();

        Assert.True(files.Count > 1);
        Assert.Contains(example, static x => x.Contains(".sample-card", StringComparison.Ordinal));
        Assert.Contains(example, static x => x.Contains(".panel", StringComparison.Ordinal));
        Assert.All(files, static x => Assert.DoesNotMatch(RoundedCorner(), File.ReadAllText(x)));
        Assert.All(example, static x => Assert.DoesNotMatch(RoundedCorner(), x));
    }

    [GeneratedRegex(@"(?<selector>[^{}]+)\{(?<body>[^{}]*)\}")]
    private static partial Regex Rule();

    [GeneratedRegex(@"(?:^|;)\s*--mussel-[a-z0-9-]+\s*:")]
    private static partial Regex Declaration();

    [GeneratedRegex(@",(?![^(]*\))")]
    private static partial Regex TopLevelComma();

    [GeneratedRegex(@"border(?:-[a-z]+-[a-z]+)?-radius\s*:(?!\s*(?:0(?:px)?|50%)\s*[;}])")]
    private static partial Regex RoundedCorner();

    [GeneratedRegex(@"@media \(hover: hover\)\s*\{(?<body>(?:[^{}]*\{[^{}]*\})*[^{}]*)\}")]
    private static partial Regex HoverMedia();

    [GeneratedRegex(@"@container \(min-aspect-ratio: 5 / 2\)\s*\{(?<body>(?:[^{}]*\{[^{}]*\})*[^{}]*)\}")]
    private static partial Regex WideContainer();

    [GeneratedRegex(@"@media \(prefers-reduced-motion: reduce\)\s*\{(?<body>(?:[^{}]*\{[^{}]*\})*[^{}]*)\}")]
    private static partial Regex ReducedMotionMedia();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"^(?::where\([^()]*\)\s*)+$")]
    private static partial Regex WhereOnly();

    [GeneratedRegex(@"(?:^|;)\s*(?:stroke|fill)\s*:")]
    private static partial Regex Paint();

    [GeneratedRegex(@"(?:^|;)\s*stroke\s*:")]
    private static partial Regex Stroke();
}
