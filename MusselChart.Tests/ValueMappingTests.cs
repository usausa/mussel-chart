namespace MusselChart;

using AngleSharp.Dom;

using MusselChart.Internal;

public sealed class ValueMappingTests : BunitContext
{
    private const string Stopped = "#707070";

    private const string Hot = "#FF0000";

    private static readonly ChartValueMapping[] States =
    [
        new() { Value = 0, Text = "Stopped", Color = Stopped },
        new() { Value = 1m, Text = "Running", Level = ChartThresholdLevel.Good },
        new() { Value = 100, Color = Stopped }
    ];

    private static readonly ChartThreshold[] Steps = [new() { Value = 0, Color = Hot }];

    public ValueMappingTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void OnlyTheFirstNumberEqualToTheValueIsFound()
    {
        ChartValueMapping[] mappings =
        [
            new() { Value = "1", Text = "text" },
            new() { Value = true, Text = "bool" },
            new() { Value = null, Text = "null" },
            new() { Value = Double.NaN, Text = "nan" },
            new() { Value = 1L, Text = "first" },
            new() { Value = 1.0, Text = "second" }
        ];

        Assert.Equal("first", ValueMap.Find(mappings, 1)?.Text);
        Assert.Null(ValueMap.Find(mappings, 1.0001));
        Assert.Null(ValueMap.Find(mappings, Double.NaN));
        Assert.Null(ValueMap.Find([], 1));
        Assert.Null(ValueMap.Find(null, 1));
    }

    [Fact]
    public void TheColorOfAMappingComesBeforeItsLevel()
    {
        Assert.Equal(Hot, ValueMap.ColorOf(new ChartValueMapping { Color = Hot, Level = ChartThresholdLevel.Good }));
        Assert.Equal(ChartColor.Level(ChartThresholdLevel.Good), ValueMap.ColorOf(new ChartValueMapping { Color = "url(//example.com/x.png)", Level = ChartThresholdLevel.Good }));
        Assert.Null(ValueMap.ColorOf(new ChartValueMapping { Text = "a" }));
        Assert.Null(ValueMap.ColorOf(null));
    }

    [Fact]
    public void AStatShowsTheTextOfItsValueWithoutTheUnitInTheColorOfTheMapping()
    {
        var cut = RenderStat(0);

        Assert.Equal("Stopped", cut.Find(".mussel-stat-number").TextContent);
        Assert.Empty(cut.FindAll(".mussel-stat-unit"));
        Assert.Equal($"color: {Stopped}", cut.Find(".mussel-stat-value").GetAttribute("style"));
    }

    [Fact]
    public void AStatWithAMappingOfOnlyAColorKeepsItsValueAndUnit()
    {
        var cut = RenderStat(100);

        Assert.Equal(["100", "%"], [cut.Find(".mussel-stat-number").TextContent, cut.Find(".mussel-stat-unit").TextContent]);
        Assert.Equal($"color: {Stopped}", cut.Find(".mussel-stat-value").GetAttribute("style"));
    }

    [Theory]
    [InlineData(50, "50")]
    [InlineData(Double.NaN, "-")]
    public void AStatOfAnotherValueIsAsWithoutMappings(double value, string expected)
    {
        var mapped = RenderStat(value);
        var plain = RenderStat(value, false);

        Assert.Equal(expected, mapped.Find(".mussel-stat-number").TextContent);
        Assert.Equal([plain.Find(".mussel-stat-value").TextContent, plain.Find(".mussel-stat-value").GetAttribute("style")], [mapped.Find(".mussel-stat-value").TextContent, mapped.Find(".mussel-stat-value").GetAttribute("style")]);
    }

    [Theory]
    [InlineData(ChartFillMode.Solid)]
    [InlineData(ChartFillMode.Gradient)]
    public void ABarGaugeRowOfAMappedValueIsInOneColorWithItsText(ChartFillMode mode)
    {
        var cut = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, [new ChartEntry("a", 1), new ChartEntry("b", 50), new ChartEntry("c", 100)])
            .Add(static p => p.Thresholds, Steps)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.ValueMode, ChartBarGaugeValueMode.Value)
            .Add(static p => p.ValueMappings, States)
            .Add(p => p.FillMode, mode));

        var colors = cut.FindAll("linearGradient").Select(static x => x.QuerySelectorAll("stop").Select(static y => y.GetAttribute("stop-color")).ToList()).ToList();
        Assert.Equal(["Running", "50", "100"], cut.FindAll(".mussel-gauge-value text").Select(static x => x.TextContent.Trim()));
        Assert.Equal([ChartColor.Level(ChartThresholdLevel.Good)], colors[0]);
        Assert.Contains(Hot, colors[1]);
        Assert.Equal([Stopped], colors[2]);
    }

    [Fact]
    public void ARingOfAMappedValueShowsItsTextEverywhere()
    {
        var cut = RenderRings([new ChartEntry("a", 1), new ChartEntry("b", 50)]);

        Assert.Equal("Running", cut.Find(".mussel-radial-center").TextContent);
        Assert.Equal(["Running", "50"], cut.FindAll(".mussel-view-legend-value").Select(static x => x.TextContent));
        Assert.Contains("\"Running\"", cut.FindAll(".mussel-ring")[0].GetAttribute("data-tip"), StringComparison.Ordinal);
        Assert.Contains("\"50 (50%)\"", cut.FindAll(".mussel-ring")[1].GetAttribute("data-tip")!.Replace(" %", "%", StringComparison.Ordinal), StringComparison.Ordinal);
        Assert.Equal([ChartColor.Level(ChartThresholdLevel.Good), Hot], cut.FindAll(".mussel-ring").Select(static x => Filled(x)[0]));
    }

    [Fact]
    public void ARingWithAMappingOfOnlyAColorKeepsItsShare()
    {
        var cut = RenderRings([new ChartEntry("a", 100)]);

        Assert.Equal("100%", cut.Find(".mussel-radial-center").TextContent.Replace(" ", string.Empty, StringComparison.Ordinal));
        Assert.Equal(Stopped, Filled(cut.Find(".mussel-ring"))[0]);
    }

    [Fact]
    public void TheCellsAndTheGradientOfAMappedRingUseItsColor()
    {
        var cells = RenderRings([new ChartEntry("a", 100)], static parameters => parameters.Add(static p => p.DisplayMode, ChartRadialBarMode.Segmented).Add(static p => p.SegmentCount, 5));
        var graded = RenderRings([new ChartEntry("a", 100)], static parameters => parameters.Add(static p => p.FillMode, ChartFillMode.Gradient));

        Assert.Equal([Stopped, Stopped, Stopped, Stopped, Stopped], Filled(cells.Find(".mussel-ring")));
        Assert.DoesNotContain(Hot, graded.Find(".mussel-ring .mussel-radial-sweep div").GetAttribute("style"), StringComparison.Ordinal);
    }

    [Fact]
    public void TheTotalOfTheRingsIsNotMapped()
    {
        var cut = RenderRings([new ChartEntry("a", 0), new ChartEntry("b", 1)], static parameters => parameters.Add(static p => p.CenterValueMode, ChartCenterValueMode.Total));

        Assert.Equal("1", cut.Find(".mussel-radial-center").TextContent);
    }

    private static List<string?> Filled(IElement ring) =>
        ring.QuerySelectorAll("path[stroke]").Select(static x => x.GetAttribute("stroke")).ToList();

    private IRenderedComponent<MusselStatView> RenderStat(double value, bool mapped = true) =>
        Render<MusselStatView>(parameters => parameters
            .Add(static p => p.Value, value)
            .Add(static p => p.Unit, "%")
            .Add(static p => p.Fill, "#123456")
            .Add(static p => p.Thresholds, Steps)
            .Add(static p => p.ColorMode, ChartStatColorMode.Value)
            .Add(static p => p.ValueMappings, mapped ? States : null));

    private IRenderedComponent<MusselRadialBarView> RenderRings(ChartEntry[] items, Action<ComponentParameterCollectionBuilder<MusselRadialBarView>>? setup = null) =>
        Render<MusselRadialBarView>(parameters =>
        {
            parameters
                .Add(static p => p.Items, items)
                .Add(static p => p.Culture, CultureInfo.InvariantCulture)
                .Add(static p => p.LegendVisible, true)
                .Add(static p => p.LegendValueMode, ChartLegendValueMode.Value)
                .Add(static p => p.Thresholds, Steps)
                .Add(static p => p.ValueMappings, States);
            setup?.Invoke(parameters);
        });
}
