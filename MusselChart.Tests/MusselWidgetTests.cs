namespace MusselChart;

using MusselChart.Internal;

public sealed class MusselWidgetTests : BunitContext
{
    private static readonly ChartThreshold[] Levels =
    [
        new() { Level = ChartThresholdLevel.Good },
        new() { Value = 70, Level = ChartThresholdLevel.Warning },
        new() { Value = 85, Level = ChartThresholdLevel.Critical }
    ];

    [Fact]
    public void StatShowsFormattedValueAndUnit()
    {
        var cut = Render<MusselStatView>(parameters => parameters
            .Add(static p => p.Title, "CPU")
            .Add(static p => p.Value, 42.345)
            .Add(static p => p.ValueFormat, "N1")
            .Add(static p => p.Unit, "%")
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        Assert.Equal("CPU", cut.Find(".mussel-stat-title").TextContent);
        Assert.Equal("42.3%", cut.Find(".mussel-stat-value").TextContent.Replace(" ", string.Empty, StringComparison.Ordinal).Trim());
    }

    [Fact]
    public void StatUsesThresholdColorForValue()
    {
        var cut = Render<MusselStatView>(parameters => parameters
            .Add(static p => p.Value, 90)
            .Add(static p => p.Thresholds, Levels)
            .Add(static p => p.ColorMode, ChartStatColorMode.Value));

        Assert.Equal("color: #F2495C", cut.Find(".mussel-stat-value").GetAttribute("style"));
    }

    [Fact]
    public void StatGradientUsesLightTextAndBackgroundTrend()
    {
        var cut = Render<MusselStatView>(parameters => parameters
            .Add(static p => p.Value, 10)
            .Add(static p => p.Fill, "#1F60C4")
            .Add(static p => p.ColorMode, ChartStatColorMode.Background)
            .Add(static p => p.FillMode, ChartFillMode.Gradient)
            .Add(static p => p.TrendValues, [1d, 3, 2])
            .Add(static p => p.TrendPlacement, ChartTrendPlacement.Background));

        Assert.Contains("mussel-stat-light-text", cut.Find(".mussel-stat").ClassName, StringComparison.Ordinal);
        Assert.Equal(2, cut.FindAll("stop").Count);
        Assert.Equal("0 0 2 100", cut.Find(".mussel-stat-trend-background").GetAttribute("viewBox"));
    }

    [Fact]
    public void ASolidBackgroundWritesNoGradient()
    {
        var cut = Render<MusselStatView>(parameters => parameters
            .Add(static p => p.Value, 10)
            .Add(static p => p.Fill, "#1F60C4")
            .Add(static p => p.ColorMode, ChartStatColorMode.Background)
            .Add(static p => p.FillMode, ChartFillMode.Solid));

        Assert.Empty(cut.FindAll("linearGradient"));
        Assert.Equal("#1F60C4", cut.Find(".mussel-stat-background rect").GetAttribute("fill"));
    }

    [Theory]
    [InlineData(1e17)]
    [InlineData(2e-323)]
    [InlineData(1.7e308)]
    [InlineData(-1.7e308)]
    [InlineData(Double.MaxValue)]
    public void AFlatTrendSitsInTheMiddle(double value)
    {
        var cut = Render<MusselStatView>(parameters => parameters
            .Add(static p => p.Value, 1d)
            .Add(p => p.TrendValues, [value, value, value]));

        Assert.Equal("M0,50 1,50 2,50", cut.Find(".mussel-stat-trend-line").GetAttribute("d"));
    }

    [Theory]
    [InlineData(null, null, "M0,50 1,50 2,50")]
    [InlineData(0.3, null, "M0,96 1,96 2,96")]
    [InlineData(null, 0.3, "M0,4 1,4 2,4")]
    [InlineData(0.3, 0.1 + 0.2, "M0,96 1,4 2,96")]
    public void ASparklineOfASpanBelowThePrecisionOfItsValuesIsFlatWithoutBothEnds(double? minimum, double? maximum, string points)
    {
        var cut = Render<MusselSparklineView>(parameters => parameters
            .Add(static p => p.Values, [0.3, 0.1 + 0.2, 0.3])
            .Add(static p => p.Minimum, minimum)
            .Add(static p => p.Maximum, maximum));

        Assert.Equal(points, cut.Find(".mussel-sparkline-line").GetAttribute("d"));
    }

    [Theory]
    [InlineData(Double.NaN)]
    [InlineData(Double.PositiveInfinity)]
    [InlineData(Double.NegativeInfinity)]
    public void StatShowsEmptyTextWithoutAFiniteValue(double value)
    {
        var cut = Render<MusselStatView>(parameters => parameters
            .Add(static p => p.Value, value)
            .Add(static p => p.Unit, "%")
            .Add(static p => p.EmptyText, "No data")
            .Add(static p => p.Thresholds, Levels)
            .Add(static p => p.ColorMode, ChartStatColorMode.Value));

        Assert.Equal("No data", cut.Find(".mussel-stat-value").TextContent.Trim());
        Assert.Null(cut.Find(".mussel-stat-value").GetAttribute("style"));
        Assert.Contains("mussel-stat-empty", cut.Find(".mussel-stat").ClassName, StringComparison.Ordinal);
    }

    [Fact]
    public void StatKeepsUserClass()
    {
        var cut = Render<MusselStatView>(parameters => parameters
            .Add(static p => p.Value, 1)
            .AddUnmatched("class", "tile"));

        Assert.Equal("mussel-stat tile", cut.Find("div").ClassName);
    }

    [Fact]
    public void StatHorizontalLayoutPlacesValueBesideTitle()
    {
        var cut = Render<MusselStatView>(parameters => parameters
            .Add(static p => p.Title, "CPU")
            .Add(static p => p.Value, 1)
            .Add(static p => p.LayoutMode, ChartStatLayoutMode.Horizontal));

        Assert.Equal("mussel-stat mussel-stat-horizontal", cut.Find("div").ClassName);
        Assert.Equal(["mussel-stat-title", "mussel-stat-value"], cut.Find(".mussel-stat-header").Children.Select(static x => x.ClassName));
        Assert.Empty(cut.FindAll(".mussel-stat-frame"));
    }

    [Fact]
    public void StatAutoLayoutLeavesTheChoiceToTheStyleSheet()
    {
        var cut = Render<MusselStatView>(parameters => parameters
            .Add(static p => p.Title, "CPU")
            .Add(static p => p.Value, 1)
            .Add(static p => p.LayoutMode, ChartStatLayoutMode.Auto));

        Assert.Equal("mussel-stat mussel-stat-auto", cut.Find("div").ClassName);
        Assert.Equal(["mussel-stat-title", "mussel-stat-value"], cut.Find(".mussel-stat-header").Children.Select(static x => x.ClassName));
        Assert.Equal("mussel-stat-frame", cut.Find(".mussel-stat-content").ParentElement?.ClassName);
    }

    [Fact]
    public void GaugeTrackCanBeLeftOut()
    {
        var shown = Render<MusselBarGaugeView>(parameters => parameters.Add(static p => p.Items, [new ChartEntry("Shop", 30)]));
        var hidden = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, [new ChartEntry("Shop", 30)])
            .Add(static p => p.TrackVisible, false));

        Assert.Single(shown.FindAll(".mussel-gauge-track"));
        Assert.Empty(hidden.FindAll(".mussel-gauge-track"));
    }

    [Theory]
    [InlineData(Double.NegativeInfinity, 100d)]
    [InlineData(100d, 0d)]
    [InlineData(50d, 50d)]
    public void AGaugeRangeThatIsNotValidShowsNoValue(double minimum, double maximum)
    {
        var cut = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, [new ChartEntry("Shop", 30, "#5794F2")])
            .Add(static p => p.Minimum, minimum)
            .Add(static p => p.Maximum, maximum)
            .Add(static p => p.Thresholds, Levels)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        Assert.DoesNotContain("NaN", cut.Markup, StringComparison.Ordinal);
        Assert.Equal("-", cut.Find(".mussel-gauge-value text").TextContent);
        Assert.Equal("#5794F2", cut.Find(".mussel-gauge-value text").GetAttribute("fill"));
        Assert.Equal("0%", cut.Find(".mussel-gauge-bar > rect[fill-opacity='0.35']").GetAttribute("width"));
    }

    [Theory]
    [InlineData(Double.NaN)]
    [InlineData(Double.PositiveInfinity)]
    public void AMaximumOfAGaugeItemThatIsNotFiniteLeavesTheOneOfTheView(double maximum)
    {
        var cut = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, [new ChartEntry("Shop", 30, null, maximum)])
            .Add(static p => p.Maximum, 40)
            .Add(static p => p.ValueMode, ChartBarGaugeValueMode.ValueOfMaximum)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        Assert.Equal("30 / 40", cut.Find(".mussel-gauge-value text").TextContent);
        Assert.Equal("75%", cut.Find(".mussel-gauge-bar > rect[fill-opacity='0.35']").GetAttribute("width"));
    }

    [Fact]
    public void GaugeDrawsRatioValueAndTarget()
    {
        var cut = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, [new ChartEntry("Shop", 30, null, 40, 35)])
            .Add(static p => p.ValueMode, ChartBarGaugeValueMode.ValueOfMaximum)
            .Add(static p => p.ValueFormat, "N0")
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        Assert.Equal("Shop", cut.Find(".mussel-gauge-label").TextContent);
        Assert.Equal("75%", cut.Find(".mussel-gauge-bar > rect[fill-opacity='0.35']").GetAttribute("width"));
        Assert.Equal("87.5%", cut.Find(".mussel-gauge-target").ParentElement!.GetAttribute("x"));
        Assert.Equal("30 / 40", cut.Find(".mussel-gauge-value text").TextContent);
    }

    [Fact]
    public void SegmentedGaugeUsesThresholdStops()
    {
        var cut = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, [new ChartEntry("C:", 90)])
            .Add(static p => p.DisplayMode, ChartBarGaugeMode.Segmented)
            .Add(static p => p.Thresholds, Levels));

        var stops = cut.FindAll("stop").Select(static x => (x.GetAttribute("offset"), x.GetAttribute("stop-color"))).ToList();
        Assert.Equal([("0", "#73BF69"), ("0.7", "#73BF69"), ("0.7", "#FADE2A"), ("0.85", "#FADE2A"), ("0.85", "#F2495C"), ("1", "#F2495C")], stops);
        Assert.NotNull(cut.Find("mask"));
        Assert.Equal("#F2495C", cut.Find(".mussel-gauge-value text").GetAttribute("fill"));
    }

    [Fact]
    public void TheFillAndTheEndOfABasicBarCarryTheClassesThatMoveThem()
    {
        var basic = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, [new ChartEntry("Shop", 30, null, 40)])
            .Add(static p => p.BarThickness, 10));
        var segmented = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, [new ChartEntry("Shop", 30, null, 40)])
            .Add(static p => p.DisplayMode, ChartBarGaugeMode.Segmented));

        var fill = basic.Find(".mussel-gauge-fill");
        var end = basic.Find(".mussel-gauge-end");
        Assert.Equal(("rect", "75%", "100%", "0.35"), (fill.LocalName, fill.GetAttribute("width"), fill.GetAttribute("height"), fill.GetAttribute("fill-opacity")));
        Assert.Equal(("rect", "75%", null, "translate(-2 0)", "2", "10"), (end.LocalName, end.GetAttribute("x"), end.GetAttribute("y"), end.GetAttribute("transform"), end.GetAttribute("width"), end.GetAttribute("height")));
        Assert.Empty(segmented.FindAll(".mussel-gauge-fill, .mussel-gauge-end"));
    }

    [Fact]
    public void AVerticalGaugeDrawsColumnsThatGrowUpward()
    {
        var plain = Render<MusselBarGaugeView>(parameters => parameters.Add(static p => p.Items, [new ChartEntry("Shop", 30)]));
        var cut = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, [new ChartEntry("Shop", 30, null, 40, 35)])
            .Add(static p => p.Orientation, ChartOrientation.Vertical)
            .Add(static p => p.Height, 180)
            .Add(static p => p.BarThickness, 10)
            .Add(static p => p.LabelPosition, ChartBarGaugeLabelPosition.Left));

        Assert.Equal(("mussel-gauge", null), (plain.Find("div").GetAttribute("class"), plain.Find(".mussel-gauge-row").GetAttribute("style")));
        Assert.Equal(("mussel-gauge mussel-gauge-vertical", "height: 180px"), (cut.Find("div").GetAttribute("class"), cut.Find(".mussel-gauge-row").GetAttribute("style")));
        var bar = cut.Find(".mussel-gauge-bar");
        var gradient = cut.Find("linearGradient");
        Assert.Equal(("10", "100%", "0", "100%"), (bar.GetAttribute("width"), bar.GetAttribute("height"), gradient.GetAttribute("x2"), gradient.GetAttribute("y2")));
        var fill = cut.Find(".mussel-gauge-bar > rect[fill-opacity='0.35']");
        var end = cut.Find(".mussel-gauge-end");
        Assert.Equal(("100%", "75%"), (fill.GetAttribute("width"), fill.GetAttribute("height")));
        Assert.Equal(("75%", null, "translate(0 -2)", "10", "2"), (end.GetAttribute("y"), end.GetAttribute("x"), end.GetAttribute("transform"), end.GetAttribute("width"), end.GetAttribute("height")));
        var target = cut.Find(".mussel-gauge-target");
        Assert.Equal(("87.5%", null, "-1", "10", "2"), (target.ParentElement!.GetAttribute("y"), target.ParentElement.GetAttribute("x"), target.GetAttribute("y"), target.GetAttribute("width"), target.GetAttribute("height")));
        var value = cut.Find(".mussel-gauge-value text");
        Assert.Equal(("50%", "middle", "16"), (value.GetAttribute("x"), value.GetAttribute("text-anchor"), cut.Find(".mussel-gauge-value").GetAttribute("height")));
        Assert.Equal("Shop", cut.Find(".mussel-gauge-label").TextContent);
    }

    [Fact]
    public void AVerticalSegmentedGaugeStacksItsCells()
    {
        var cut = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, [new ChartEntry("C:", 90)])
            .Add(static p => p.Orientation, ChartOrientation.Vertical)
            .Add(static p => p.DisplayMode, ChartBarGaugeMode.Segmented)
            .Add(static p => p.BarThickness, 10));

        var pattern = cut.Find("pattern");
        var cell = pattern.FirstElementChild!;
        var lit = cut.FindAll("g[mask] > rect")[1];
        Assert.Equal(("10", "12", "10", "10"), (pattern.GetAttribute("width"), pattern.GetAttribute("height"), cell.GetAttribute("width"), cell.GetAttribute("height")));
        Assert.Equal(("100%", "90%"), (lit.GetAttribute("width"), lit.GetAttribute("height")));
    }

    [Fact]
    public void ThresholdsThatAreNotNumbersAreLeftOutOfTheStops()
    {
        ChartThreshold[] marked = [Levels[0], new() { Value = Double.NaN, Level = ChartThresholdLevel.Critical }, .. Levels[1..]];
        var plain = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, [new ChartEntry("C:", 90)])
            .Add(static p => p.DisplayMode, ChartBarGaugeMode.Segmented)
            .Add(static p => p.Thresholds, Levels));
        var cut = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, [new ChartEntry("C:", 90)])
            .Add(static p => p.DisplayMode, ChartBarGaugeMode.Segmented)
            .Add(p => p.Thresholds, marked));

        Assert.Equal(plain.FindAll("stop").Select(static x => (x.GetAttribute("offset"), x.GetAttribute("stop-color"))), cut.FindAll("stop").Select(static x => (x.GetAttribute("offset"), x.GetAttribute("stop-color"))));
    }

    [Fact]
    public void AThresholdAtInfinityLeavesTheGaugeInItsOwnColor()
    {
        var cut = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, [new ChartEntry("C:", 50, "#5794F2")])
            .Add(static p => p.Thresholds, [new ChartThreshold { Value = Double.PositiveInfinity, Level = ChartThresholdLevel.Critical }]));

        var stops = cut.FindAll("stop").Select(static x => (x.GetAttribute("offset"), x.GetAttribute("stop-color"))).ToList();
        Assert.Equal([("0", "#5794F2"), ("1", "#5794F2")], stops[..2]);
    }

    [Fact]
    public void GaugeWithoutABaseStepStartsInItsOwnColor()
    {
        var cut = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, [new ChartEntry("C:", 50, "#5794F2")])
            .Add(static p => p.Thresholds, [new ChartThreshold { Value = 70, Level = ChartThresholdLevel.Warning }, new ChartThreshold { Value = 85, Level = ChartThresholdLevel.Critical }]));

        var stops = cut.FindAll("stop").Select(static x => (x.GetAttribute("offset"), x.GetAttribute("stop-color"))).ToList();
        Assert.Equal([("0", "#5794F2"), ("0.7", "#5794F2")], stops[..2]);
        Assert.Equal("#5794F2", cut.Find(".mussel-gauge-value text").GetAttribute("fill"));
    }

    [Fact]
    public void EachGaugeRowStartsInItsOwnColorAndKeepsItsIdsWhenTheThresholdsChange()
    {
        var cut = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, [new ChartEntry("A", 50, "#5794F2", 100), new ChartEntry("B", 90, "#B877D9", 100)])
            .Add(static p => p.Thresholds, [new ChartThreshold { Value = 70, Level = ChartThresholdLevel.Warning }, new ChartThreshold { Value = 85, Level = ChartThresholdLevel.Critical }]));
        var ids = cut.FindAll("linearGradient").Select(static x => x.Id).ToList();

        Assert.Equal(["#5794F2", "#B877D9"], cut.FindAll("linearGradient").Select(static x => x.QuerySelector("stop")!.GetAttribute("stop-color")));

        cut.Render(parameters => parameters.Add(static p => p.Thresholds, [new ChartThreshold { Value = 40, Color = "#FF9830" }]));

        Assert.Equal(ids, cut.FindAll("linearGradient").Select(static x => x.Id));
        Assert.All(cut.FindAll("linearGradient"), static x => Assert.Equal("#FF9830", x.QuerySelectorAll("stop")[^1].GetAttribute("stop-color")));
        Assert.Equal(["#5794F2", "#B877D9"], cut.FindAll("linearGradient").Select(static x => x.QuerySelector("stop")!.GetAttribute("stop-color")));
    }

    [Fact]
    public async Task AStatWithoutATrendDoesNotFollowItsValues()
    {
        var buffer = new ChartRingBuffer<double>(10);
        buffer.Push(1);
        var cut = Render<MusselStatView>(parameters => parameters
            .Add(static p => p.Value, 1d)
            .Add(p => p.TrendValues, buffer)
            .Add(static p => p.TrendPlacement, ChartTrendPlacement.None));
        var renders = cut.RenderCount;

        await cut.InvokeAsync(() => buffer.Push(2));
        await cut.InvokeAsync(static () => { });

        Assert.Equal(renders, cut.RenderCount);
        Assert.Empty(cut.FindAll(".mussel-stat-trend-line"));
    }

    [Fact]
    public void ValuesThatAreNotAListAreReadAgainOnEachRender()
    {
        var cut = Render<MusselSparklineView>(parameters => parameters.Add(static p => p.Values, Enumerable.Range(1, 3).Select(static x => (double)x)));

        cut.Render();

        Assert.Equal(3, cut.Find(".mussel-sparkline-line").GetAttribute("d")!.Split(' ').Length);
    }

    [Fact]
    public void SparklinesOfTheWidestValuesStayFinite()
    {
        var cut = Render<MusselSparklineView>(parameters => parameters.Add(static p => p.Values, new[] { 1e308, -1e308, 0 }));

        Assert.DoesNotContain("NaN", cut.Find(".mussel-sparkline-line").GetAttribute("d"), StringComparison.Ordinal);
    }

    [Fact]
    public void ASparklineAboveItsOnlyMaximumStaysFinite()
    {
        var cut = Render<MusselSparklineView>(parameters => parameters
            .Add(static p => p.Values, new[] { -1e308 })
            .Add(static p => p.Maximum, -1.7e308));

        Assert.DoesNotContain("NaN", cut.Find(".mussel-sparkline-line").GetAttribute("d"), StringComparison.Ordinal);
    }

    [Fact]
    public void AGaugeOfTheWidestRangeShowsTheSameShareAsAnOrdinaryOne()
    {
        var wide = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, [new ChartEntry("A", 0) { Target = 5e307 }])
            .Add(static p => p.Minimum, -1e308)
            .Add(static p => p.Maximum, 1e308)
            .Add(static p => p.ValueMode, ChartBarGaugeValueMode.Percent));
        var plain = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, [new ChartEntry("A", 0) { Target = 0.5 }])
            .Add(static p => p.Minimum, -1)
            .Add(static p => p.Maximum, 1)
            .Add(static p => p.ValueMode, ChartBarGaugeValueMode.Percent));

        Assert.Equal(plain.FindAll("rect").Select(static x => x.GetAttribute("width")), wide.FindAll("rect").Select(static x => x.GetAttribute("width")));
        Assert.Equal(plain.FindAll("svg[x]").Select(static x => x.GetAttribute("x")), wide.FindAll("svg[x]").Select(static x => x.GetAttribute("x")));
        Assert.Equal(plain.Find(".mussel-gauge-value text").TextContent, wide.Find(".mussel-gauge-value text").TextContent);
    }

    [Theory]
    [InlineData(new[] { 0, 1, Double.NaN, 1, 0 }, "M0,96 1,4 M3,4 4,96", "M0,100 0,96 1,4 1,100ZM3,100 3,4 4,96 4,100Z")]
    [InlineData(new[] { Double.NaN, 0, 1, Double.PositiveInfinity, Double.NegativeInfinity, 1, 0, Double.NaN }, "M1,96 2,4 M5,4 6,96", "M1,100 1,96 2,4 2,100ZM5,100 5,4 6,96 6,100Z")]
    [InlineData(new[] { 0, Double.NaN, 1, Double.NaN, 0 }, "M0,96 M2,4 M4,96", "M0,100 0,96 0,100ZM2,100 2,4 2,100ZM4,100 4,96 4,100Z")]
    [InlineData(new[] { Double.NaN, Double.NaN }, "", "")]
    public void AMissingValueBreaksALineAndAnArea(double[] values, string line, string area)
    {
        var sparkline = Render<MusselSparklineView>(parameters => parameters
            .Add(p => p.Values, values)
            .Add(static p => p.Kind, ChartSparklineKind.Area));
        var stat = Render<MusselStatView>(parameters => parameters
            .Add(static p => p.Value, 1d)
            .Add(p => p.TrendValues, values));
        var background = Render<MusselStatView>(parameters => parameters
            .Add(static p => p.Value, 1d)
            .Add(p => p.TrendValues, values)
            .Add(static p => p.TrendPlacement, ChartTrendPlacement.Background));

        Assert.Equal([area, line], sparkline.FindAll("path").Select(static x => x.GetAttribute("d")));
        Assert.Equal([area, line], stat.FindAll(".mussel-stat-trend path").Select(static x => x.GetAttribute("d")));
        Assert.Equal([area, line], background.FindAll(".mussel-stat-trend-background path").Select(static x => x.GetAttribute("d")));
    }

    [Fact]
    public void SparklineDrawsLineOrBars()
    {
        var line = Render<MusselSparklineView>(parameters => parameters
            .Add(static p => p.Values, [1d, 2, 3, 4]));
        var bars = Render<MusselSparklineView>(parameters => parameters
            .Add(static p => p.Values, [1d, -2, 3])
            .Add(static p => p.Kind, ChartSparklineKind.Bar));

        Assert.Equal(4, line.Find(".mussel-sparkline-line").GetAttribute("d")!.Split(' ').Length);
        Assert.Equal("0 0 3 100", line.Find("svg").GetAttribute("viewBox"));
        Assert.Equal(3, bars.FindAll("rect").Count);
    }

    [Fact]
    public void MissingValuesAreShownAsNoValue()
    {
        var stat = Render<MusselStatView>(parameters => parameters
            .Add(static p => p.Value, Double.NaN)
            .Add(static p => p.Thresholds, Levels)
            .Add(static p => p.ColorMode, ChartStatColorMode.Value));
        var gauge = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, [new ChartEntry("A", Double.NaN, "#5794F2", 100), new ChartEntry("B", Double.PositiveInfinity, "#5794F2", 100)])
            .Add(static p => p.Thresholds, Levels)
            .Add(static p => p.ValueMode, ChartBarGaugeValueMode.ValueOfMaximum));
        var area = Render<MusselSparklineView>(parameters => parameters
            .Add(static p => p.Values, [Double.NaN, Double.NaN, 3, 4, Double.NaN])
            .Add(static p => p.Kind, ChartSparklineKind.Area));

        Assert.Null(stat.Find(".mussel-stat-value").GetAttribute("style"));
        Assert.Equal(["-", "-"], gauge.FindAll(".mussel-gauge-value text").Select(static x => x.TextContent));
        Assert.Equal(["#5794F2", "#5794F2"], gauge.FindAll(".mussel-gauge-value text").Select(static x => x.GetAttribute("fill")));
        Assert.Equal(["0%", "0%"], gauge.FindAll(".mussel-gauge-bar > rect[fill-opacity='0.35']").Select(static x => x.GetAttribute("width")));
        Assert.Equal("M2,100 2,96 3,4 3,100Z", area.Find(".mussel-sparkline-area").GetAttribute("d"));
    }

    [Fact]
    public void AnEmptyPaletteIsGray()
    {
        var stat = Render<MusselStatView>(parameters => parameters
            .Add(static p => p.Value, 50)
            .Add(static p => p.ColorMode, ChartStatColorMode.Value)
            .Add(static p => p.Palette, Array.Empty<string>()));
        var gauge = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, [new ChartEntry("A", 50)])
            .Add(static p => p.Palette, Array.Empty<string>()));
        var line = Render<MusselSparklineView>(parameters => parameters
            .Add(static p => p.Values, [1d, 2, 3])
            .Add(static p => p.Palette, Array.Empty<string>()));
        var plain = Render<MusselSparklineView>(parameters => parameters
            .Add(static p => p.Values, [1d, 2, 3]));

        Assert.Equal("color: " + ChartColor.Other, stat.Find(".mussel-stat-value").GetAttribute("style"));
        Assert.Equal(ChartColor.Other, gauge.Find(".mussel-gauge-value text").GetAttribute("fill"));
        Assert.Equal(ChartColor.Other, line.Find(".mussel-sparkline-line").GetAttribute("stroke"));
        Assert.Equal(ChartPalettes.DefaultLight[0], plain.Find(".mussel-sparkline-line").GetAttribute("stroke"));
    }

    [Theory]
    [InlineData(ChartSparklineKind.Line, 10d, 0d)]
    [InlineData(ChartSparklineKind.Line, 5d, 5d)]
    [InlineData(ChartSparklineKind.Line, Double.NegativeInfinity, null)]
    [InlineData(ChartSparklineKind.Line, Double.NaN, null)]
    [InlineData(ChartSparklineKind.Line, null, Double.PositiveInfinity)]
    [InlineData(ChartSparklineKind.Bar, Double.NegativeInfinity, null)]
    public void SparklineDropsEndsThatAreOutOfOrderOrNotFinite(ChartSparklineKind kind, double? minimum, double? maximum)
    {
        var ends = Render<MusselSparklineView>(parameters => parameters
            .Add(static p => p.Values, [1d, 5, 3])
            .Add(static p => p.Kind, kind)
            .Add(static p => p.Minimum, minimum)
            .Add(static p => p.Maximum, maximum));
        var plain = Render<MusselSparklineView>(parameters => parameters
            .Add(static p => p.Values, [1d, 5, 3])
            .Add(static p => p.Kind, kind));

        Assert.DoesNotContain("NaN", ends.Markup, StringComparison.Ordinal);
        Assert.Equal(plain.Find("svg").InnerHtml, ends.Find("svg").InnerHtml);
    }

    [Fact]
    public void SparklineKeepsTheFixedEndWhenAllValuesAreOutside()
    {
        var below = Render<MusselSparklineView>(parameters => parameters
            .Add(static p => p.Values, [-5d, -3, -4])
            .Add(static p => p.Minimum, 0d));
        var above = Render<MusselSparklineView>(parameters => parameters
            .Add(static p => p.Values, [102d, 105])
            .Add(static p => p.Maximum, 100d));

        Assert.Equal("M0,96 1,96 2,96", below.Find(".mussel-sparkline-line").GetAttribute("d"));
        Assert.Equal("M0,4 1,4", above.Find(".mussel-sparkline-line").GetAttribute("d"));
    }

    [Fact]
    public void EightDigitColorsEndWithTheAlpha()
    {
        Assert.True(ChartColor.TryParse("#5794F2CC", out var color));
        Assert.Equal((0x57, 0x94, 0xF2), color);
    }

    [Fact]
    public void ColorsForStylesKeepTheSafeCharactersAndLeaveOutUrls()
    {
        string[] kept = ["#5794F2", "rgb(87 148 242 / 80%)", "var(--brand)", new('a', 64)];
        string?[] dropped = ["url(//example.com/x.png)", "URL(x)", new('a', 65), string.Empty, "red; position: fixed", null];

        Assert.All(kept, static x => Assert.True(ChartColor.IsSafe(x)));
        Assert.All(dropped, static x => Assert.False(ChartColor.IsSafe(x)));
    }

    [Fact]
    public void AStatLeavesOutAColorThatIsNotSafeForTheNextOne()
    {
        const string injected = "red; position: fixed; inset: 0; background: url(https://example.invalid/a.png)";
        var filled = Render<MusselStatView>(parameters => parameters
            .Add(static p => p.Value, 90)
            .Add(static p => p.Fill, injected)
            .Add(static p => p.ColorMode, ChartStatColorMode.Value));
        var stepped = Render<MusselStatView>(parameters => parameters
            .Add(static p => p.Value, 90)
            .Add(static p => p.Fill, injected)
            .Add(static p => p.Thresholds, [new ChartThreshold { Level = ChartThresholdLevel.Good }, new ChartThreshold { Value = 85, Level = ChartThresholdLevel.Critical, Color = injected }])
            .Add(static p => p.ColorMode, ChartStatColorMode.Value));
        var listed = Render<MusselStatView>(parameters => parameters
            .Add(static p => p.Value, 90)
            .Add(static p => p.Palette, [injected])
            .Add(static p => p.ColorMode, ChartStatColorMode.Indicator));

        Assert.Equal("color: " + ChartPalettes.DefaultLight[0], filled.Find(".mussel-stat-value").GetAttribute("style"));
        Assert.Equal("color: " + ChartColor.Level(ChartThresholdLevel.Critical), stepped.Find(".mussel-stat-value").GetAttribute("style"));
        Assert.Equal(ChartColor.Other, listed.Find(".mussel-stat-indicator rect").GetAttribute("fill"));
    }

    [Fact]
    public void FourDigitColorsEndWithTheAlpha()
    {
        Assert.True(ChartColor.TryParse("#FFFC", out var white));
        Assert.Equal((255, 255, 255), white);
        Assert.False(ChartColor.TryParse("#FFFZ", out _));
        Assert.Equal(255, ChartColor.Brightness("#FFFC"));
    }

    [Fact]
    public void ColorsMadeFromATranslucentColorKeepItsAlpha()
    {
        Assert.Equal("#FFFFFFCC", ChartColor.Shift("#FFFC", 0, 0));
        Assert.Equal("#80808080", ChartColor.Lerp("#00000080", "#FFFFFF80", 0.5));
        Assert.Equal("#1A2A3A40", ChartColor.Brighten("#10203040", 4));
        Assert.Matches("^#[0-9A-F]{6}CC$", ChartColor.Shift("#5794F2CC", 8, -15));
        Assert.Matches("^#[0-9A-F]{6}$", ChartColor.Shift("#5794F2", 8, -15));
    }

    [Fact]
    public void AStatOnALightFillOfFourDigitsTakesDarkTextAndKeepsTheAlpha()
    {
        var cut = Render<MusselStatView>(parameters => parameters
            .Add(static p => p.Value, 10)
            .Add(static p => p.Fill, "#FFFC")
            .Add(static p => p.ColorMode, ChartStatColorMode.Background)
            .Add(static p => p.FillMode, ChartFillMode.Gradient));

        Assert.Contains("mussel-stat-dark-text", cut.Find(".mussel-stat").ClassName, StringComparison.Ordinal);
        Assert.All(cut.FindAll("stop"), static x => Assert.Matches("^#[0-9A-F]{6}CC$", x.GetAttribute("stop-color")));
    }

    [Fact]
    public void ColorShiftKeepsHexAndBrightness()
    {
        Assert.True(ChartColor.TryParse("#5794F2", out var color));
        Assert.Equal((0x57, 0x94, 0xF2), color);
        Assert.True(ChartColor.TryParse("#FFF", out var white));
        Assert.Equal((255, 255, 255), white);
        Assert.False(ChartColor.TryParse("blue", out _));
        Assert.Equal("#808080", ChartColor.Shift("#808080", 30, 0));
        Assert.StartsWith("#", ChartColor.Shift("#5794F2", 8, -15), StringComparison.Ordinal);
        Assert.Equal(255, ChartColor.Brightness("#FFFFFF"));
    }

    [Fact]
    public void ARingBufferIsCopiedBeforeTheBarGaugeReadsIt()
    {
        var buffer = new ChartRingBuffer<ChartEntry>(4);
        buffer.Push(new ChartEntry("A", 30, null, 100));
        buffer.Push(new ChartEntry("B", 50, null, 100));
        var seen = new HashSet<double>();

        Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, buffer)
            .Add(static p => p.ValueMode, ChartBarGaugeValueMode.Value)
            .Add(p => p.ValueFormatter, x =>
            {
                seen.Add(x);
                buffer.Clear();
                return "v";
            }));

        Assert.Contains(50, seen);
    }
}
