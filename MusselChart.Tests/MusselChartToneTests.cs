namespace MusselChart;

using AngleSharp.Dom;

using MusselChart.Internal;

public sealed class MusselChartToneTests : BunitContext
{
    private const string Own = "#101010";

    private const string Middle = "#202020";

    private const string High = "#303030";

    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly ChartThreshold[] Steps = [new() { Value = 20, Color = High }, new() { Value = 10, Color = Middle }];

    public MusselChartToneTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void ASeriesWithoutThresholdsIsDrawnInOneColor()
    {
        var cut = RenderChart(static parameters =>
        {
            parameters.Add(static p => p.Thresholds, Steps);
            parameters.Add(static p => p.ThresholdsMode, ChartThresholdsMode.Lines);
            AddLine(parameters, [5, 15, 25], static series => series.Add(static p => p.ColorBy, ChartColorBy.Last));
            AddBars(parameters, [5, 15, 25]);
            AddLine(parameters, [5, 15, 25], static series => series.Add(static p => p.Thresholds, []));
        });

        Assert.DoesNotContain("data-tones", cut.Markup, StringComparison.Ordinal);
        Assert.DoesNotContain("linearGradient", cut.Markup, StringComparison.OrdinalIgnoreCase);
        Assert.All(cut.FindAll(".mussel-bars rect"), static x => Assert.False(x.HasAttribute("fill")));
        Assert.All(cut.FindAll(".mussel-stroke path"), static x => Assert.Equal(Own, x.GetAttribute("stroke")));
    }

    [Fact]
    public void ALineAndItsFillChangeColorAtTheHeightOfEachThreshold()
    {
        var cut = RenderChart(static parameters => AddArea(parameters, [5, 10, 20, 25], static series => series.Add(static p => p.Thresholds, Steps)));

        var gradient = cut.Find(".mussel-series linearGradient");
        var paint = $"url(#{gradient.Id})";
        Assert.Equal(paint, cut.Find(".mussel-stroke path").GetAttribute("stroke"));
        Assert.Equal(paint, cut.Find(".mussel-fill path").GetAttribute("fill"));
        Assert.Equal(Own, cut.Find(".mussel-series").GetAttribute("data-color"));

        var heights = Heights(cut);
        var stops = Stops(gradient);
        Assert.Equal([Own, Middle, Middle, High], stops.Select(static x => x.Color));
        Assert.Equal(heights[1], stops[0].Place, 4);
        Assert.Equal(heights[1], stops[1].Place, 4);
        Assert.Equal(heights[2], stops[2].Place, 4);
        Assert.Equal(heights[2], stops[3].Place, 4);
    }

    [Fact]
    public void EachSeriesHasItsOwnThresholds()
    {
        var cut = RenderChart(static parameters =>
        {
            AddLine(parameters, [5, 15], static series => series.Add(static p => p.Thresholds, Steps));
            AddLine(parameters, [5, 15], static series => series.Add(static p => p.Thresholds, [new ChartThreshold { Value = 12, Color = High }]));
        });

        var gradients = cut.FindAll("linearGradient");
        Assert.Equal(2, gradients.Select(static x => x.Id).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal([$"url(#{gradients[0].Id})", $"url(#{gradients[1].Id})"], cut.FindAll(".mussel-stroke path").Select(static x => x.GetAttribute("stroke")));
    }

    [Fact]
    public void ThresholdsOutsideTheAxisOnlyChooseTheColorBesideThem()
    {
        var cut = RenderChart(static parameters =>
        {
            parameters.AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.Minimum, 1000).Add(static p => p.Maximum, 1010));
            AddLine(parameters, [1001, 1009], static series => series.Add(static p => p.Thresholds, [new ChartThreshold { Value = 10, Color = Middle }, new ChartThreshold { Value = 5000, Color = High }]));
        });

        Assert.Equal([Middle], cut.FindAll("linearGradient stop").Select(static x => x.GetAttribute("stop-color")));
    }

    [Fact]
    public void ABarTakesTheColorOfItsValue()
    {
        var cut = RenderChart(static parameters => AddBars(parameters, [9.9, 10, 20, -5], static series => series.Add(static p => p.Thresholds, Steps)));

        Assert.Equal([Own, Middle, High, Own], cut.FindAll(".mussel-bars rect").Select(static x => x.GetAttribute("fill")));
    }

    [Fact]
    public void AStackedBarTakesTheColorOfItsValueAndAStackedAreaTheOneOfItsHeight()
    {
        var bars = RenderChart(static parameters =>
        {
            AddBars(parameters, [15, 5], static series => series.Add(static p => p.StackGroup, "s"));
            AddBars(parameters, [8, 12], static series => series.Add(static p => p.StackGroup, "s").Add(static p => p.Thresholds, Steps));
        });
        var areas = RenderChart(static parameters =>
        {
            AddArea(parameters, [15, 5], static series => series.Add(static p => p.StackGroup, "s"));
            AddArea(parameters, [8, 1], static series => series.Add(static p => p.StackGroup, "s").Add(static p => p.Thresholds, Steps).Add(static p => p.ShowMarkers, ChartVisibilityMode.Always));
        });

        Assert.Equal([Own, Middle], bars.FindAll(".mussel-bars")[1].QuerySelectorAll("rect").Select(static x => x.GetAttribute("fill")));
        Assert.Equal([(Own, 1), (Middle, 0), (High, 1)], Marks(areas.FindAll(".mussel-series")[1]));
    }

    [Fact]
    public void APercentStackIsComparedInPercent()
    {
        var cut = RenderChart(static parameters =>
        {
            parameters.Add(static p => p.StackMode, ChartStackMode.Percent);
            AddBars(parameters, [90, 1], static series => series.Add(static p => p.StackGroup, "s"));
            AddBars(parameters, [10, 9], static series => series.Add(static p => p.StackGroup, "s").Add(static p => p.Thresholds, [new ChartThreshold { Value = 50, Color = High }]));
        });

        Assert.Equal([Own, High], cut.FindAll(".mussel-bars")[1].QuerySelectorAll("rect").Select(static x => x.GetAttribute("fill")));
    }

    [Theory]
    [InlineData(ChartMarkerShape.Circle)]
    [InlineData(ChartMarkerShape.Diamond)]
    public void APointTakesTheColorOfItsValue(ChartMarkerShape shape)
    {
        var cut = RenderChart(parameters => AddLine(parameters, [5, 10, 15, 20], series => series
            .Add(static p => p.Thresholds, Steps)
            .Add(static p => p.ShowMarkers, ChartVisibilityMode.Always)
            .Add(static p => p.MarkerShape, shape)));

        if (shape == ChartMarkerShape.Circle)
        {
            Assert.Equal([(Own, 1), (Middle, 2), (High, 1)], Marks(cut.Find(".mussel-series")));
        }
        else
        {
            Assert.Equal([Own, Middle, Middle, High], cut.FindAll(".mussel-point-shapes path").Select(static x => x.GetAttribute("fill")));
        }
    }

    [Fact]
    public void APointLeftAloneTakesTheColorOfItsValue()
    {
        var values = Enumerable.Range(0, 400).Select(static i => i is 100 or 102 or 200 or 202 ? Double.NaN : i == 101 ? 15 : i == 201 ? 25 : 5d).ToArray();

        var cut = RenderChart(parameters => AddLine(parameters, values, static series => series.Add(static p => p.Thresholds, Steps)));

        Assert.Equal([(Own, 0), (Middle, 1), (High, 1)], Marks(cut.Find(".mussel-series")));
    }

    [Fact]
    public void AppendedPointsAreMarkedInTheirColors()
    {
        var buffer = new ChartRingBuffer<Sample>(100);
        buffer.Push(new Sample(0, 5));
        buffer.Push(new Sample(1, 15));
        var cut = RenderChart(parameters => parameters
            .Add(static p => p.Downsampling, ChartDownsampling.None)
            .AddChildContent<LineSeries<Sample>>(series => Setup(series, buffer)
                .Add(static p => p.Thresholds, Steps)
                .Add(static p => p.ShowMarkers, ChartVisibilityMode.Always)));

        buffer.Push(new Sample(2, 14));
        cut.Render();

        Assert.Equal([(Own, 1), (Middle, 2), (High, 0)], Marks(cut.Find(".mussel-series")));
    }

    [Fact]
    public void APointBetweenTwoPathsIsMarkedOnce()
    {
        var values = Enumerable.Range(0, 100).Select(static i => (double)(i % 30)).ToArray();

        var cut = RenderChart(parameters => AddLine(parameters, values, static series => series.Add(static p => p.Thresholds, Steps).Add(static p => p.ShowMarkers, ChartVisibilityMode.Always)));

        Assert.Equal([(Own, 40), (Middle, 30), (High, 30)], Marks(cut.Find(".mussel-series")));
    }

    [Fact]
    public void AScatteredPointTakesTheColorOfItsValue()
    {
        var cut = RenderChart(static parameters => parameters.AddChildContent<ScatterSeries<Sample>>(static series => Setup(series, Items([5, 15, 25])).Add(static p => p.Thresholds, Steps)));

        var points = cut.FindAll(".mussel-markers circle");
        Assert.Equal([Own, Middle, High], points.Select(static x => x.GetAttribute("fill")));
        Assert.Equal([Own, Middle, High], points.Select(static x => x.GetAttribute("stroke")));
    }

    [Fact]
    public void ARangeBarTakesTheColorOfItsHighValue()
    {
        var cut = RenderChart(static parameters => parameters.AddChildContent<RangeBarSeries<Sample>>(static series => series
            .Add(static p => p.Items, Items([5, 15, 25]))
            .Add(static p => p.X, static x => Start.AddSeconds(x.Second))
            .Add(static p => p.Low, static _ => 1)
            .Add(static p => p.High, static x => x.Value)
            .Add(static p => p.Color, Own)
            .Add(static p => p.Thresholds, Steps)));

        Assert.Equal([Own, Middle, High], cut.FindAll(".mussel-bars rect").Select(static x => x.GetAttribute("fill")));
    }

    [Fact]
    public void TheLegendKeepsTheColorOfTheSeries()
    {
        var cut = RenderChart(static parameters =>
        {
            parameters.Add(static p => p.LegendVisible, true);
            AddLine(parameters, [5, 25], static series => series.Add(static p => p.Thresholds, Steps));
        });

        Assert.Equal(Own, cut.Find(".mussel-legend-marker rect").GetAttribute("fill"));
    }

    [Fact]
    public void TheLastValueColorsTheWholeSeriesAndItsLegend()
    {
        var cut = RenderChart(static parameters =>
        {
            parameters.Add(static p => p.LegendVisible, true);
            AddArea(parameters, [25, 5, 15, Double.NaN], static series => series.Add(static p => p.Thresholds, Steps).Add(static p => p.ColorBy, ChartColorBy.Last).Add(static p => p.ShowMarkers, ChartVisibilityMode.Always));
            AddBars(parameters, [5, 15, 25, 25], static series => series.Add(static p => p.Thresholds, Steps).Add(static p => p.ColorBy, ChartColorBy.Last));
        });

        Assert.Empty(cut.FindAll("linearGradient"));
        Assert.Equal([Middle], cut.FindAll(".mussel-stroke path").Select(static x => x.GetAttribute("stroke")));
        Assert.Equal([Middle], cut.FindAll(".mussel-fill path").Select(static x => x.GetAttribute("fill")));
        Assert.Equal([(Middle, 3)], Marks(cut.Find(".mussel-series")));
        Assert.Equal(High, cut.Find(".mussel-bars").GetAttribute("fill"));
        Assert.All(cut.FindAll(".mussel-bars rect"), static x => Assert.False(x.HasAttribute("fill")));
        Assert.Equal([Middle, High], cut.FindAll(".mussel-legend-marker > *").Select(static x => x.GetAttribute("fill")));
    }

    [Fact]
    public void TheLastValueIsTheLastOneInTheRange()
    {
        var cut = RenderChart(static parameters =>
        {
            parameters.AddChildContent<DateTimeAxis>(static axis => axis.Add(static p => p.Minimum, Start).Add(static p => p.Maximum, Start.AddSeconds(2)));
            AddLine(parameters, [5, 5, 15, 25], static series => series.Add(static p => p.Thresholds, Steps).Add(static p => p.ColorBy, ChartColorBy.Last));
        });

        Assert.Equal(Middle, cut.Find(".mussel-stroke path").GetAttribute("stroke"));
    }

    [Fact]
    public void TheLastValueOfPointsInAnyOrderIsTheLastOneInTheRange()
    {
        Sample[] items = [new(3, 25), new(0, 5), new(2, 15), new(9, 25)];
        var cut = RenderChart(parameters => parameters
            .AddChildContent<DateTimeAxis>(static axis => axis.Add(static p => p.Minimum, Start).Add(static p => p.Maximum, Start.AddSeconds(4)))
            .AddChildContent<LineSeries<Sample>>(series => Setup(series, items).Add(static p => p.Thresholds, Steps).Add(static p => p.ColorBy, ChartColorBy.Last)));

        Assert.Equal(Middle, cut.Find(".mussel-stroke path").GetAttribute("stroke"));
    }

    [Fact]
    public void TheLastValueOfAStackIsItsOwn()
    {
        var cut = RenderChart(static parameters =>
        {
            AddArea(parameters, [15, 15], static series => series.Add(static p => p.StackGroup, "s"));
            AddArea(parameters, [1, 8], static series => series.Add(static p => p.StackGroup, "s").Add(static p => p.Thresholds, Steps).Add(static p => p.ColorBy, ChartColorBy.Last));
        });

        Assert.Equal([Own, Own], cut.FindAll(".mussel-stroke path").Select(static x => x.GetAttribute("stroke")));
    }

    [Fact]
    public void LevelsUseTheColorsOfTheOtherViews()
    {
        ChartThreshold[] levels =
        [
            new() { Level = ChartThresholdLevel.Good },
            new() { Value = 10, Level = ChartThresholdLevel.Critical },
            new() { Value = 20 },
            new() { Value = 30, Level = ChartThresholdLevel.Warning, Color = High },
            new() { Value = Double.PositiveInfinity, Color = Middle },
            new() { Value = Double.NaN, Color = Middle }
        ];

        var cut = RenderChart(parameters => AddBars(parameters, [5, 15, 25, 35], series => series.Add(static p => p.Thresholds, levels)));

        Assert.Equal([ChartColor.Level(ChartThresholdLevel.Good), ChartColor.Level(ChartThresholdLevel.Critical), Own, High], cut.FindAll(".mussel-bars rect").Select(static x => x.GetAttribute("fill")));
    }

    [Fact]
    public void AThresholdForAllValuesColorsTheSeriesButNotItsLegend()
    {
        var cut = RenderChart(static parameters =>
        {
            parameters.Add(static p => p.LegendVisible, true);
            AddLine(parameters, [5, 25], static series => series.Add(static p => p.Thresholds, [new ChartThreshold { Color = High }]));
        });

        Assert.Equal(High, cut.Find(".mussel-stroke path").GetAttribute("stroke"));
        Assert.Equal(Own, cut.Find(".mussel-legend-marker rect").GetAttribute("fill"));
        Assert.Equal("[\"#303030\"]", cut.Find(".mussel-series").GetAttribute("data-tones"));
    }

    [Fact]
    public void TheLastOfTheThresholdsAtTheSameValueIsUsed()
    {
        var cut = RenderChart(static parameters => AddBars(parameters, [15], static series => series.Add(static p => p.Thresholds, [new ChartThreshold { Value = 10, Color = Middle }, new ChartThreshold { Value = 10, Color = High }])));

        Assert.Equal(High, cut.Find(".mussel-bars rect").GetAttribute("fill"));
    }

    [Fact]
    public void ALogarithmicAxisIsCutAtTheValues()
    {
        var cut = RenderChart(static parameters =>
        {
            parameters.AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log));
            AddLine(parameters, [1, 10, 1000], static series => series.Add(static p => p.Thresholds, [new ChartThreshold { Value = -5, Color = Middle }, new ChartThreshold { Value = 10, Color = High }]));
        });

        var stops = Stops(cut.Find("linearGradient"));
        Assert.Equal([Middle, High], stops.Select(static x => x.Color));
        Assert.Equal(Heights(cut)[1], stops[0].Place, 4);
    }

    [Fact]
    public void ASeriesOnTheSecondaryAxisIsComparedWithItsOwnValues()
    {
        var cut = RenderChart(static parameters =>
        {
            parameters.AddChildContent<SecondaryNumericAxis>();
            AddLine(parameters, [1000, 3000]);
            AddLine(parameters, [5, 10, 15], static series => series
                .Add(static p => p.YAxis, ChartAxisTarget.Secondary)
                .Add(static p => p.Thresholds, [new ChartThreshold { Value = 10, Color = High, YAxis = ChartAxisTarget.Primary }]));
        });

        var series = cut.Find(".mussel-series[data-axis=secondary]");
        Assert.Equal(PathHeights(series.QuerySelector(".mussel-stroke path")!)[1], Stops(series.QuerySelector("linearGradient")!)[0].Place, 4);
    }

    [Fact]
    public async Task TheTooltipTheRingAndTheSelectionTakeTheColorOfTheHeight()
    {
        var items = Items([5, 15, 25]);
        var cut = RenderChart(parameters =>
        {
            parameters.Add(static p => p.SelectionMode, ChartSelectionMode.Item);
            parameters.Add(static p => p.SelectedItem, items[1]);
            parameters.AddChildContent<LineSeries<Sample>>(series => Setup(series, items).Add(static p => p.Thresholds, Steps).Add(static p => p.LiveIndicatorVisible, true));
        });

        Assert.Contains($"[\"{Middle}\",", await Tip(cut), StringComparison.Ordinal);
        Assert.Equal([High, High], cut.FindAll(".mussel-live circle").Select(static x => x.GetAttribute("fill")));
        Assert.Equal(Middle, cut.Find(".mussel-selection-marks > *").GetAttribute("fill"));
    }

    [Fact]
    public async Task TheTooltipOfAStackTakesTheColorOfItsHeight()
    {
        var cut = RenderChart(static parameters =>
        {
            AddArea(parameters, [15, 15], static series => series.Add(static p => p.StackGroup, "s"));
            AddArea(parameters, [8, 8], static series => series.Add(static p => p.StackGroup, "s").Add(static p => p.Thresholds, Steps));
        });

        Assert.Contains($"[\"{High}\",\"Value\",\"8\"]", await Tip(cut), StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheTooltipIsAskedAgainWhenTheLastValueChangesItsColor()
    {
        var buffer = new ChartRingBuffer<Sample>(100);
        buffer.Push(new Sample(0, 5));
        buffer.Push(new Sample(1, 5));
        var cut = RenderChart(parameters => parameters.AddChildContent<LineSeries<Sample>>(series => Setup(series, buffer)
            .Add(static p => p.Thresholds, Steps)
            .Add(static p => p.ColorBy, ChartColorBy.Last)));
        Assert.Contains(Own, await Tip(cut), StringComparison.Ordinal);

        await cut.InvokeAsync(() => buffer.Push(new Sample(2, 6)));
        await cut.WaitForAssertionAsync(() => Assert.Equal(3, PointCount(cut)));
        Assert.False(cut.Find(".mussel-chart").HasAttribute("data-tip-version"));

        await cut.InvokeAsync(() => buffer.Push(new Sample(3, 15)));
        await cut.WaitForAssertionAsync(() => Assert.Equal(4, PointCount(cut)));
        Assert.True(cut.Find(".mussel-chart").HasAttribute("data-tip-version"));
        Assert.Contains(Middle, await Tip(cut), StringComparison.Ordinal);
    }

    private static int PointCount(IRenderedComponent<MusselChartView> cut) => cut.Find(".mussel-stroke path").GetAttribute("d")!.Split(' ').Length;

    [Fact]
    public void ALabelInsideABarIsReadableOnTheColorOfTheBar()
    {
        var cut = RenderChart(static parameters =>
        {
            parameters.Add(static p => p.DataLabelsMode, ChartDataLabelsMode.All);
            AddBars(parameters, [50, 51], static series => series.Add(static p => p.StackGroup, "s"));
            AddBars(parameters, [40, 60], static series => series.Add(static p => p.StackGroup, "s").Add(static p => p.Thresholds, [new ChartThreshold { Value = 50, Color = "#FFFFFF" }]));
        });

        var labels = cut.FindAll(".mussel-data-label").ToDictionary(static x => x.TextContent, static x => x.GetAttribute("fill"), StringComparer.Ordinal);
        Assert.Equal(ChartColor.Contrast(Own), labels["40"]);
        Assert.Equal(ChartColor.Contrast("#FFFFFF"), labels["60"]);
    }

    [Fact]
    public void ChangingTheThresholdsChangesTheColors()
    {
        var cut = RenderChart(static parameters => AddBars(parameters, [15], static series => series.Add(static p => p.Thresholds, Steps)));
        var bars = cut.FindComponent<BarSeries<Sample>>();

        bars.Render(static parameters => parameters.Add(static p => p.Thresholds, [new ChartThreshold { Value = 12, Color = High }]));
        Assert.Equal(High, cut.Find(".mussel-bars rect").GetAttribute("fill"));

        bars.Render(static parameters => parameters.Add(static p => p.ColorBy, ChartColorBy.Last));
        Assert.Equal(High, cut.Find(".mussel-bars").GetAttribute("fill"));

        bars.Render(static parameters => parameters.Add(static p => p.Thresholds, null));
        Assert.Equal(Own, cut.Find(".mussel-bars").GetAttribute("fill"));
        Assert.False(cut.Find(".mussel-series").HasAttribute("data-tones"));
    }

    [Fact]
    public void ABarIsColoredByAnotherValue()
    {
        var cut = RenderChart(static parameters => AddBars(parameters, [30, 30, 30, 30], static series => series
            .Add(static p => p.Thresholds, Steps)
            .Add(static p => p.ColorValue, static x => x.Second switch { 0 => 5, 1 => 15, 2 => 25, _ => Double.NaN })));

        Assert.Equal([Own, Middle, High, Own], cut.FindAll(".mussel-bars rect").Select(static x => x.GetAttribute("fill")));
        Assert.Equal(["30"], cut.TipValues(1));
        Assert.Equal(Middle, cut.Tip(1)!.Rows[0].Color);
    }

    [Theory]
    [InlineData(Double.NaN)]
    [InlineData(Double.PositiveInfinity)]
    [InlineData(Double.NegativeInfinity)]
    public void AnItemWithoutAColorValueHasTheColorOfItsSeriesUnderAThresholdForEveryValue(double missing)
    {
        ChartThreshold[] all = [new() { Value = Double.NegativeInfinity, Color = Middle }];
        ChartThreshold[] steps = [.. all, new() { Value = 20, Color = High }];
        var cut = RenderChart(parameters =>
        {
            AddBars(parameters, [30, 30, 30], series => series.Add(static p => p.Thresholds, steps).Add(static p => p.ColorValue, ColorOf));
            AddBars(parameters, [30, 30, 30], series => series.Add(static p => p.Thresholds, all).Add(static p => p.ColorValue, ColorOf));
            parameters.AddChildContent<ScatterSeries<Sample>>(series => Setup(series, Items([1, 2, 3])).Add(static p => p.Thresholds, steps).Add(static p => p.ColorValue, ColorOf));
            parameters.AddChildContent<ScatterSeries<Sample>>(series => Setup(series, Items([1, 2, 3])).Add(static p => p.Thresholds, all).Add(static p => p.ColorValue, ColorOf));
        });

        var bars = cut.FindAll(".mussel-bars");
        var markers = cut.FindAll(".mussel-markers");
        Assert.Equal([Middle, Own, High], bars[0].QuerySelectorAll("rect").Select(static x => x.GetAttribute("fill")));
        Assert.Equal([Middle, Own, Middle], bars[1].QuerySelectorAll("rect").Select(static x => x.GetAttribute("fill")));
        Assert.Equal([Middle, Own, High], markers[0].QuerySelectorAll("circle").Select(static x => x.GetAttribute("fill")));
        Assert.Equal([Middle, Own, Middle], markers[1].QuerySelectorAll("circle").Select(static x => x.GetAttribute("stroke")));
        Assert.Equal([Own, Own, Own, Own], cut.Tip(1)!.Rows.Select(static x => x.Color));

        double ColorOf(Sample item) => item.Second switch { 0 => 5, 1 => missing, _ => 25 };
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(Double.NaN, false)]
    public void AGradientOfOneColorIsUsedWhileEveryBarHasAColorValue(double value, bool graded)
    {
        var cut = RenderChart(parameters =>
        {
            parameters.Add(static p => p.FillMode, ChartFillMode.Gradient);
            AddBars(parameters, [30, 30, Double.NaN], series => series
                .Add(static p => p.Thresholds, [new ChartThreshold { Value = Double.NegativeInfinity, Color = Middle }])
                .Add(static p => p.ColorValue, x => x.Second == 0 ? value : x.Second == 1 ? 1 : Double.NaN));
        });

        Assert.Equal(graded ? 1 : 0, cut.FindAll("linearGradient").Count);
        Assert.Equal(graded ? [null, null] : [Own, Middle], cut.FindAll(".mussel-bars rect").Select(static x => x.GetAttribute("fill")));
    }

    [Fact]
    public void ABarAddedWithoutAColorValueHasTheColorOfItsSeries()
    {
        var buffer = new ChartRingBuffer<Sample>(10);
        buffer.Push(new Sample(0, 30));
        buffer.Push(new Sample(1, 30));
        var cut = RenderChart(parameters => parameters.AddChildContent<BarSeries<Sample>>(series => series
            .Add(static p => p.Items, buffer)
            .Add(static p => p.X, static x => Start.AddSeconds(x.Second))
            .Add(static p => p.Y, static x => x.Value)
            .Add(static p => p.Color, Own)
            .Add(static p => p.Thresholds, [new ChartThreshold { Value = Double.NegativeInfinity, Color = Middle }])
            .Add(static p => p.ColorValue, static x => x.Second == 2 ? Double.NaN : 1)));
        Assert.All(cut.FindAll(".mussel-bars rect"), static x => Assert.False(x.HasAttribute("fill")));

        buffer.Push(new Sample(2, 30));
        cut.Render();

        Assert.Equal([Middle, Middle, Own], cut.FindAll(".mussel-bars rect").Select(static x => x.GetAttribute("fill")));
    }

    [Theory]
    [InlineData(Double.NaN)]
    [InlineData(Double.PositiveInfinity)]
    public void ALastColorValueThatIsMissingGivesTheColorOfTheSeries(double missing)
    {
        var own = Draw(x => x.Second == 2 ? missing : 15);
        var last = Draw(x => x.Second == 0 ? missing : 15);

        Assert.Equal([Own, Own], [own.Find(".mussel-bars").GetAttribute("fill"), own.Tip(0)!.Rows[0].Color]);
        Assert.Equal([Middle, Middle], [last.Find(".mussel-bars").GetAttribute("fill"), last.Tip(0)!.Rows[0].Color]);
        Assert.All(last.FindAll(".mussel-bars rect"), static x => Assert.False(x.HasAttribute("fill")));

        IRenderedComponent<MusselChartView> Draw(Func<Sample, double> color) => RenderChart(parameters => AddBars(parameters, [5, 5, 5], series => series
            .Add(static p => p.Thresholds, Steps)
            .Add(static p => p.ColorBy, ChartColorBy.Last)
            .Add(static p => p.ColorValue, color)));
    }

    [Theory]
    [InlineData(ChartStackMode.Normal)]
    [InlineData(ChartStackMode.Percent)]
    public void AStackedBarIsColoredByTheValueAsItIs(ChartStackMode mode)
    {
        var cut = RenderChart(parameters =>
        {
            parameters.Add(static p => p.StackMode, mode);
            AddBars(parameters, [90, 90], static series => series.Add(static p => p.StackGroup, "s"));
            AddBars(parameters, [10, 10], static series => series.Add(static p => p.StackGroup, "s").Add(static p => p.Thresholds, Steps).Add(static p => p.ColorValue, static x => x.Second == 0 ? 15 : 25));
        });

        Assert.Equal([Middle, High], cut.FindAll(".mussel-bars")[1].QuerySelectorAll("rect").Select(static x => x.GetAttribute("fill")));
    }

    [Fact]
    public void AScatteredPointAndABubbleAreColoredByAnotherValue()
    {
        var cut = RenderChart(static parameters => parameters
            .AddChildContent<ScatterSeries<Sample>>(static series => Setup(series, Items([1, 2, 3])).Add(static p => p.Thresholds, Steps).Add(static p => p.ColorValue, static x => x.Second * 10))
            .AddChildContent<BubbleSeries<Sample>>(static series => Setup(series, Items([1, 2, 3])).Add(static p => p.Size, static _ => 1).Add(static p => p.Thresholds, Steps).Add(static p => p.ColorValue, static x => 20 - (x.Second * 10))));

        var markers = cut.FindAll(".mussel-markers");
        Assert.Equal([Own, Middle, High], markers[0].QuerySelectorAll("circle").Select(static x => x.GetAttribute("fill")));
        Assert.Equal([High, Middle, Own], markers[1].QuerySelectorAll("circle").OrderBy(static x => Number(x.GetAttribute("data-x")!)).Select(static x => x.GetAttribute("fill")));
        Assert.Equal(Middle, cut.PointTip(markers[0].QuerySelectorAll("circle")[1])!.Rows[0].Color);
    }

    [Fact]
    public void TheLastColorValueColorsTheWholeSeries()
    {
        var cut = RenderChart(static parameters => AddBars(parameters, [5, 5, 5], static series => series
            .Add(static p => p.Thresholds, Steps)
            .Add(static p => p.ColorBy, ChartColorBy.Last)
            .Add(static p => p.ColorValue, static x => x.Second == 2 ? 15 : 25)));

        Assert.Equal(Middle, cut.Find(".mussel-bars").GetAttribute("fill"));
    }

    [Fact]
    public async Task ColorValuesFollowTheirPointsWhenTheOldestOnesLeave()
    {
        var buffer = new ChartRingBuffer<Sample>(4);
        for (var i = 0; i < 4; i++)
        {
            buffer.Push(new Sample(i, 30));
        }

        var cut = RenderChart(parameters => parameters.AddChildContent<BarSeries<Sample>>(series => Setup(series, buffer)
            .Add(static p => p.Thresholds, Steps)
            .Add(static p => p.ColorValue, static x => (x.Second % 3) * 10)));
        for (var i = 4; i < 7; i++)
        {
            buffer.Push(new Sample(i, 30));
            await cut.Instance.RefreshAsync();
        }

        Assert.Equal([Own, Middle, High, Own], cut.FindAll(".mussel-bars rect").Select(static x => x.GetAttribute("fill")));
    }

    [Fact]
    public void AColorValueWithoutThresholdsChangesNothing()
    {
        var cut = RenderChart(static parameters => AddBars(parameters, [30, 30], static series => series.Add(static p => p.ColorValue, static x => x.Second)));

        Assert.All(cut.FindAll(".mussel-bars rect"), static x => Assert.False(x.HasAttribute("fill")));
        Assert.Equal(["30"], cut.TipValues(1));
    }

    [Fact]
    public void ChangingTheColorValueChangesTheColors()
    {
        var cut = RenderChart(static parameters => AddBars(parameters, [30], static series => series.Add(static p => p.Thresholds, Steps).Add(static p => p.ColorValue, static _ => 5)));

        cut.FindComponent<BarSeries<Sample>>().Render(static parameters => parameters.Add(static p => p.ColorValue, static _ => 15));

        Assert.Equal(Middle, cut.Find(".mussel-bars rect").GetAttribute("fill"));
    }

    private static Task<string?> Tip(IRenderedComponent<MusselChartView> cut)
    {
        var svg = cut.Find("svg");
        return cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnTooltipAsync(svg.GetAttribute("data-base")!, svg.GetAttribute("data-position-scale"), 1));
    }

    private static double[] Heights(IRenderedComponent<MusselChartView> cut) => PathHeights(cut.Find(".mussel-stroke path"));

    private static double[] PathHeights(IElement path) =>
        path.GetAttribute("d")!.TrimStart('M').Split(' ').Select(static x => Number(x.Split(',')[1])).ToArray();

    private static (double Place, string Color)[] Stops(IElement gradient)
    {
        var start = Number(gradient.GetAttribute("y1")!);
        var end = Number(gradient.GetAttribute("y2")!);
        return gradient.QuerySelectorAll("stop").Select(x => (start + (Number(x.GetAttribute("offset")!) * (end - start)), x.GetAttribute("stop-color")!)).ToArray();
    }

    private static (string Color, int Count)[] Marks(IElement series) =>
        series.QuerySelectorAll(".mussel-point-caps").Select(static x => (x.GetAttribute("stroke")!, x.QuerySelectorAll("path").Sum(static y => y.GetAttribute("d")!.Count(static c => c == 'M')))).ToArray();

    private static double Number(string text) => Double.Parse(text, CultureInfo.InvariantCulture);

    private static Sample[] Items(double[] values) => Enumerable.Range(0, values.Length).Select(i => new Sample(i, values[i])).ToArray();

    private static ComponentParameterCollectionBuilder<TSeries> Setup<TSeries>(ComponentParameterCollectionBuilder<TSeries> series, IReadOnlyList<Sample> items)
        where TSeries : XySeries<Sample> => series
        .Add(static p => p.Items, items)
        .Add(static p => p.X, static x => Start.AddSeconds(x.Second))
        .Add(static p => p.Y, static x => x.Value)
        .Add(static p => p.Title, "Value")
        .Add(static p => p.Color, Own);

    private static void AddLine(ComponentParameterCollectionBuilder<MusselChartView> chart, double[] values, Action<ComponentParameterCollectionBuilder<LineSeries<Sample>>>? setup = null) =>
        chart.AddChildContent<LineSeries<Sample>>(series =>
        {
            Setup(series, Items(values));
            setup?.Invoke(series);
        });

    private static void AddArea(ComponentParameterCollectionBuilder<MusselChartView> chart, double[] values, Action<ComponentParameterCollectionBuilder<AreaSeries<Sample>>>? setup = null) =>
        chart.AddChildContent<AreaSeries<Sample>>(series =>
        {
            Setup(series, Items(values));
            setup?.Invoke(series);
        });

    private static void AddBars(ComponentParameterCollectionBuilder<MusselChartView> chart, double[] values, Action<ComponentParameterCollectionBuilder<BarSeries<Sample>>>? setup = null) =>
        chart.AddChildContent<BarSeries<Sample>>(series =>
        {
            Setup(series, Items(values));
            setup?.Invoke(series);
        });

    private IRenderedComponent<MusselChartView> RenderChart(Action<ComponentParameterCollectionBuilder<MusselChartView>> setup) =>
        Render<MusselChartView>(parameters =>
        {
            parameters.Add(static p => p.TimeZone, TimeZoneInfo.Utc);
            setup(parameters);
        });

    private sealed record Sample(int Second, double Value);
}
