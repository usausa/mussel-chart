namespace MusselChart;

using AngleSharp.Dom;

using Microsoft.AspNetCore.Components;

public sealed class MusselChartLogAxisTests : BunitContext
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public MusselChartLogAxisTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void ValuesAreDrawnAtTheirLogPositionsWithLabelsAtThePowers()
    {
        var cut = RenderLine([1, 10, 100]);

        var line = cut.Find(".mussel-stroke path");
        Assert.Equal("M0,0 1,1 2,2", line.GetAttribute("d"));
        Assert.Equal("1 10 100", line.GetAttribute("data-values"));
        Assert.Equal(["1", "10", "100"], AxisTexts(cut));
    }

    [Fact]
    public void ZeroAndNegativeValuesFallFarBelowThePlotAndStayOutOfTheRange()
    {
        var cut = RenderLine([0, -5, 0.01, 10]);

        var line = cut.Find(".mussel-stroke path");
        Assert.Equal("-2", cut.Find("svg").GetAttribute("data-value-base"));
        Assert.Equal("M0,-398 1,-398 2,0 3,3", line.GetAttribute("d"));
        Assert.Equal("0 -5 0.01 10", line.GetAttribute("data-values"));
        Assert.Equal(["0.01", "0.1", "1", "10"], AxisTexts(cut));
    }

    [Fact]
    public void WithoutPositiveValuesTheAxisShowsOneToAHundred()
    {
        var cut = RenderLine([0, -1]);

        Assert.Equal(["1", "10", "100"], AxisTexts(cut));
    }

    [Fact]
    public void LabelsUseTheDigitsOfTheirOwnDecade()
    {
        var cut = RenderLine([0.002, 8], height: 600);

        Assert.Equal(["0.001", "0.002", "0.005", "0.01", "0.02", "0.05", "0.1", "0.2", "0.5", "1", "2", "5", "10"], AxisTexts(cut));

        var large = RenderLine([3, 50000], height: 600);
        Assert.Equal(["1", "10", "100", "1,000", "10K", "100K"], AxisTexts(large));
    }

    [Fact]
    public void LabelsBelowAMillionthTakeAnExponent()
    {
        Assert.Equal(["1e-16", "1e-12", "1e-8", "1e-4", "1e0"], AxisTexts(RenderLine([1e-18, 1])));
        Assert.Equal(["0", "1e-16", "2e-16", "3e-16", "4e-16", "5e-16"], AxisTexts(RenderLine([0, 5e-16], scale: ChartScaleDistribution.Linear)));
    }

    [Fact]
    public void AllTicksOfAnAxisWithATickBelowAMillionthTakeAnExponent()
    {
        Assert.Equal(["0", "2e-7", "4e-7", "6e-7", "8e-7", "1e-6"], AxisTexts(RenderLine([0, 1e-6], scale: ChartScaleDistribution.Linear)));
        Assert.Equal(["-1e-6", "-5e-7", "0", "5e-7", "1e-6"], AxisTexts(RenderLine([-1e-6, 1e-6], scale: ChartScaleDistribution.Linear)));
    }

    [Fact]
    public void TicksOfAnAxisFromAMillionthUpKeepTheirDecimals()
    {
        Assert.Equal(["1", "1.0000001", "1.0000002", "1.0000003", "1.0000004", "1.0000005"], AxisTexts(RenderLine([1, 1.0000005], scale: ChartScaleDistribution.Linear)));
        Assert.Equal(["0.000001", "0.0000015", "0.000002"], AxisTexts(RenderLine([1e-6, 2e-6], axis: static x => x.Add(static p => p.NiceRange, false).Add(static p => p.MaxLabelCount, 3), scale: ChartScaleDistribution.Linear)));
    }

    [Fact]
    public void AnAxisWithAFormatKeepsItAcrossAMillionth()
    {
        Assert.Equal(["0.0E+000", "2.0E-007", "4.0E-007", "6.0E-007", "8.0E-007", "1.0E-006"], AxisTexts(RenderLine([0, 1e-6], axis: static x => x.Add(static p => p.LabelFormat, "0.0E+000"), scale: ChartScaleDistribution.Linear)));
    }

    [Fact]
    public void FaintGridLinesFillTheOtherMultiplesOfEachDecade()
    {
        var cut = RenderLine([0.002, 8], height: 600);

        var labeled = cut.FindAll(".mussel-grid line:not(.mussel-minor)").Select(static x => Number(x, "y1")).ToList();
        var faint = cut.FindAll(".mussel-grid line.mussel-minor").Select(static x => Number(x, "y1")).ToList();
        Assert.Equal(13, labeled.Count);
        Assert.Equal(24, faint.Count);
        Assert.All(faint, y => Assert.DoesNotContain(y, labeled));

        Assert.Empty(RenderLine([1, 1e12]).FindAll(".mussel-grid line.mussel-minor"));
        Assert.Empty(RenderLine([1, 100], scale: ChartScaleDistribution.Linear).FindAll(".mussel-grid line.mussel-minor"));
    }

    [Fact]
    public void ANarrowRangeWithoutTwoLabeledValuesLabelsItsLinearTicks()
    {
        var cut = RenderLine([1.0015, 1.0085], axis: static axis => axis.Add(static p => p.NiceRange, false));

        Assert.Equal(["1.002", "1.004", "1.006", "1.008"], AxisTexts(cut));
    }

    [Fact]
    public void ANarrowRangeWithOnePowerKeepsItWhenTheLinearTicksAreNoMore()
    {
        Assert.Equal(["10"], AxisTexts(RenderLine([3.2, 31], axis: static axis => axis.Add(static p => p.NiceRange, false), height: 100)));
        Assert.Equal(["10"], AxisTexts(RenderLine([3.2, 31], axis: static axis => axis.Add(static p => p.NiceRange, false).Add(static p => p.MaxLabelCount, 1))));
        Assert.Equal(["10"], AxisTexts(RenderLine([3.2, 31], axis: static axis => axis.Add(static p => p.NiceRange, false).Add(static p => p.MaxLabelCount, 2))));
        Assert.Equal(["10"], AxisTexts(RenderLine([3.2, 31], axis: static axis => axis.Add(static p => p.NiceRange, false), height: 120)));
    }

    [Fact]
    public void ALinearAxisWithOneDivisionHalvesItsStepUntilATickIsInTheRange()
    {
        Assert.Equal(["25"], AxisTexts(RenderLine([3.2, 31], axis: static axis => axis.Add(static p => p.NiceRange, false), height: 100, scale: ChartScaleDistribution.Linear)));
        Assert.Equal(["25"], AxisTexts(RenderLine([3.2, 31], axis: static axis => axis.Add(static p => p.NiceRange, false).Add(static p => p.MaxLabelCount, 2), scale: ChartScaleDistribution.Linear)));
        Assert.Equal(["25"], AxisTexts(RenderLine([3.2, 31], axis: static axis => axis.Add(static p => p.Minimum, 3.2).Add(static p => p.Maximum, 31).Add(static p => p.MaxLabelCount, 2), scale: ChartScaleDistribution.Linear)));
        Assert.Equal(["10", "20", "30"], AxisTexts(RenderLine([3.2, 31], axis: static axis => axis.Add(static p => p.NiceRange, false), scale: ChartScaleDistribution.Linear)));
    }

    [Fact]
    public void TheMaximumLabelCountLimitsTheLabels()
    {
        var cut = RenderLine([0.001, 1000], axis: static axis => axis.Add(static p => p.MaxLabelCount, 4));

        Assert.Equal(["0.01", "1", "100"], AxisTexts(cut));
    }

    [Fact]
    public void ABinaryAxisLabelsThePowersOfTwo()
    {
        var cut = RenderLine([1, 8], axis: static axis => axis.Add(static p => p.LogBase, 2));

        Assert.Equal(["1", "2", "4", "8"], AxisTexts(cut));
        Assert.Empty(cut.FindAll(".mussel-grid line.mussel-minor"));
    }

    [Fact]
    public void BinaryLabelsBelowOneKeepThreeSignificantDigits()
    {
        var cut = RenderLine([1d / 256, 1], axis: static axis => axis.Add(static p => p.LogBase, 2), height: 600);

        Assert.Equal(["0.00391", "0.00781", "0.0156", "0.0313", "0.0625", "0.125", "0.25", "0.5", "1"], AxisTexts(cut));
    }

    [Fact]
    public void AnotherLogBaseActsAsTen()
    {
        var cut = RenderLine([1, 100], axis: static axis => axis.Add(static p => p.LogBase, 3));

        Assert.Equal(["1", "10", "100"], AxisTexts(cut));
    }

    [Fact]
    public void RangeSettingsAtOrBelowZeroAreIgnored()
    {
        var cut = RenderLine([2, 50], axis: static axis => axis.Add(static p => p.Minimum, 0d).Add(static p => p.SoftMaximum, -5d).Add(static p => p.IncludeZero, true));

        Assert.Equal(["1", "10", "100"], AxisTexts(cut));
    }

    [Fact]
    public void ASmoothLineIsShapedInLogCoordinates()
    {
        var log = RenderLine([1, 10, 1000], interpolation: ChartLineInterpolation.Smooth);
        var linear = RenderLine([0, 1, 3], interpolation: ChartLineInterpolation.Smooth, scale: ChartScaleDistribution.Linear);

        Assert.Equal(linear.Find(".mussel-stroke path").GetAttribute("d"), log.Find(".mussel-stroke path").GetAttribute("d"));
    }

    [Fact]
    public void AnAreaFallsToTheFloorAndAStackedAreaFollowsTheSeriesBelow()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log))
            .AddChildContent<AreaSeries<Sample>>(series => series.Add(static p => p.Items, Samples([1, 10])).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value))
            .AddChildContent<AreaSeries<Sample>>(series => series.Add(static p => p.Items, Samples([1, 10])).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value).Add(static p => p.StackGroup, "s"))
            .AddChildContent<AreaSeries<Sample>>(series => series.Add(static p => p.Items, Samples([9, 90])).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value).Add(static p => p.StackGroup, "s")));

        var areas = cut.FindAll(".mussel-fill path").Select(static x => x.GetAttribute("d")).ToList();
        Assert.Equal("M0,0 1,1 L1,-400 0,-400Z", areas[0]);
        Assert.Equal("M0,1 1,2 L1,1 0,0Z", areas[2]);
        Assert.Equal("9 90", cut.FindAll(".mussel-stroke path")[2].GetAttribute("data-values"));
    }

    [Fact]
    public void TheLowerEdgeOfASmoothStackedAreaFollowsTheLogShapeOfTheSeriesBelow()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log))
            .AddChildContent<AreaSeries<Sample>>(series => series.Add(static p => p.Items, Samples([1, 10, 1000])).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value).Add(static p => p.StackGroup, "s").Add(static p => p.Interpolation, ChartLineInterpolation.Smooth))
            .AddChildContent<AreaSeries<Sample>>(series => series.Add(static p => p.Items, Samples([1, 1, 1])).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value).Add(static p => p.StackGroup, "s")));

        var below = Curves(cut.FindAll(".mussel-stroke path")[0].GetAttribute("d")!);
        var edge = Curves(cut.FindAll(".mussel-fill path")[1].GetAttribute("d")!.Split(" L")[1]);
        Assert.Equal(2, edge.Count);
        Assert.Equal(below[1].Second, edge[0].First, 6);
        Assert.Equal(below[1].First, edge[0].Second, 6);
        Assert.Equal(below[0].Second, edge[1].First, 6);
        Assert.Equal(below[0].First, edge[1].Second, 6);
    }

    [Fact]
    public void BarsStartAtTheBottomOfTheAxis()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log))
            .AddChildContent<BarSeries<CategoryItem>>(series => series.Add(static p => p.Items, [new("A", 5), new("B", 500), new("C", 0)]).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Value))
            .AddChildContent<LineSeries<CategoryItem>>(series => series.Add(static p => p.Items, [new("A", 50), new("B", 50), new("C", 50)]).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Value).Add(static p => p.ShowMarkers, ChartVisibilityMode.Always).Add(static p => p.MarkerShape, ChartMarkerShape.Diamond)));

        var bars = cut.FindAll(".mussel-bars rect").ToList();
        var origin = Number(cut.Find("svg"), "data-value-base");
        Assert.Equal(3, bars.Count);
        Assert.Equal(0, origin + Number(bars[0], "y"), 6);
        Assert.Equal(Math.Log10(5), Number(bars[0], "height"), 6);
        Assert.Equal(0, origin + Number(bars[1], "y"), 6);
        Assert.Equal(Math.Log10(500), Number(bars[1], "height"), 6);
        Assert.Equal("0", bars[2].GetAttribute("height"));
        Assert.Equal("500", bars[1].GetAttribute("data-v"));
        Assert.Null(bars[0].GetAttribute("data-low"));
    }

    [Fact]
    public void RangeBarsWithALowAtOrBelowZeroStartAtTheBottomOfTheAxis()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log))
            .AddChildContent<RangeBarSeries<CategoryItem>>(series => series.Add(static p => p.Items, [new("A", 0, 100), new("B", 10, 1000), new("C", -5, 20)]).Add(static p => p.Category, static x => x.Name).Add(static p => p.Low, static x => x.Value).Add(static p => p.High, static x => x.Other)));

        var bars = cut.FindAll(".mussel-bars rect").ToList();
        var origin = Number(cut.Find("svg"), "data-value-base");
        Assert.All(bars, x => Assert.Equal(1, origin + Number(x, "y"), 6));
        Assert.Equal(1, Number(bars[0], "height"), 6);
        Assert.Equal(2, Number(bars[1], "height"), 6);
        Assert.Equal(Math.Log10(20) - 1, Number(bars[2], "height"), 6);
        Assert.Equal(["0", "10", "-5"], bars.Select(static x => x.GetAttribute("data-low")));
    }

    [Fact]
    public void StackedBarsKeepTheOuterEndAtTheLogOfTheTotal()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log))
            .AddChildContent<BarSeries<CategoryItem>>(series => series.Add(static p => p.Items, [new("A", 10)]).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Value).Add(static p => p.StackGroup, "s"))
            .AddChildContent<BarSeries<CategoryItem>>(series => series.Add(static p => p.Items, [new("A", 90)]).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Value).Add(static p => p.StackGroup, "s")));

        var bars = cut.FindAll(".mussel-bars rect").ToList();
        var origin = Number(cut.Find("svg"), "data-value-base");
        Assert.Equal(2, origin + Number(bars[1], "y") + Number(bars[1], "height"), 6);
        Assert.True(origin + Number(bars[0], "y") + Number(bars[0], "height") < 1);
        Assert.True(origin + Number(bars[1], "y") > 1);
    }

    [Fact]
    public void RangeBarsPassTheirOriginalLowAndTheLogOfTheirHighForTheTooltip()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log))
            .AddChildContent<RangeBarSeries<CategoryItem>>(series => series.Add(static p => p.Items, [new("A", 0, 100), new("B", 10, 1000)]).Add(static p => p.Category, static x => x.Name).Add(static p => p.Low, static x => x.Value).Add(static p => p.High, static x => x.Other)));

        var bars = cut.FindAll(".mussel-bars rect").ToList();
        var origin = Number(cut.Find("svg"), "data-value-base");
        Assert.Equal([2d, 3d], bars.Select(x => Math.Round(origin + Number(x, "data-y"), 6)));
        Assert.Equal(["0", "10"], bars.Select(static x => x.GetAttribute("data-low")));
        Assert.Equal(["100", "1000"], bars.Select(static x => x.GetAttribute("data-v")));

        var linear = Render<MusselChartView>(parameters => parameters
            .AddChildContent<RangeBarSeries<CategoryItem>>(series => series.Add(static p => p.Items, [new("A", 10, 100)]).Add(static p => p.Category, static x => x.Name).Add(static p => p.Low, static x => x.Value).Add(static p => p.High, static x => x.Other)));
        Assert.Null(linear.Find(".mussel-bars rect").GetAttribute("data-low"));
        Assert.Null(linear.Find(".mussel-bars rect").GetAttribute("data-y"));
    }

    [Fact]
    public void ScatterMarkersSitAtTheLogOfTheirValueAndPassTheValueForTheTooltip()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log))
            .AddChildContent<ScatterSeries<PointItem>>(series => series.Add(static p => p.Items, [new(1, 100), new(2, 0.5)]).Add(static p => p.XValue, static x => x.X).Add(static p => p.Y, static x => x.Y)));

        var markers = cut.FindAll(".mussel-markers circle").OrderBy(static x => Number(x, "data-x")).ToList();
        var valueBase = Number(cut.Find("svg"), "data-value-base");
        Assert.Equal(2, valueBase + Number(markers[0], "data-y"), 8);
        Assert.Equal(Math.Log10(0.5), valueBase + Number(markers[1], "data-y"), 8);
        Assert.Equal(["100", "0.5"], markers.Select(static x => x.GetAttribute("data-v")));
        var origin = Double.Parse(cut.Find(".mussel-markers").GetAttribute("transform")!.Split(' ')[1].TrimEnd(')'), CultureInfo.InvariantCulture);
        var labels = cut.FindAll(".mussel-axis:not([data-axis]) text[text-anchor='end']").ToDictionary(static x => x.TextContent, static x => Number(x, "y"));
        Assert.Equal(labels["100"], origin + Number(markers[0], "cy"), 1);

        var linear = Render<MusselChartView>(parameters => parameters
            .AddChildContent<ScatterSeries<PointItem>>(series => series.Add(static p => p.Items, [new(1, 100)]).Add(static p => p.XValue, static x => x.X).Add(static p => p.Y, static x => x.Y)));
        Assert.Null(linear.Find(".mussel-markers circle").GetAttribute("data-v"));
    }

    [Fact]
    public void APercentStackedAxisStaysLinear()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.StackMode, ChartStackMode.Percent)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log))
            .AddChildContent<BarSeries<CategoryItem>>(series => series.Add(static p => p.Items, [new("A", 1)]).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Value).Add(static p => p.StackGroup, "s"))
            .AddChildContent<BarSeries<CategoryItem>>(series => series.Add(static p => p.Items, [new("A", 3)]).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Value).Add(static p => p.StackGroup, "s")));

        Assert.Equal("100 %", AxisTexts(cut)[^1]);
        Assert.Empty(cut.FindAll(".mussel-grid line.mussel-minor"));
    }

    [Fact]
    public void ALogSecondaryAxisIsAlwaysIndependent()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<SecondaryNumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log))
            .AddChildContent<LineSeries<Sample>>(series => series.Add(static p => p.Items, Samples([0, 50])).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value))
            .AddChildContent<LineSeries<Sample>>(series => series.Add(static p => p.Items, Samples([1, 1000])).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value).Add(static p => p.YAxis, ChartAxisTarget.Secondary)));

        Assert.Equal(["1", "10", "100", "1,000"], cut.FindAll(".mussel-axis[data-axis] text").Select(static x => x.TextContent));
        Assert.Equal(4, cut.FindAll(".mussel-grid line").Count(static x => (x.GetAttribute("x2") != x.GetAttribute("x1")) && ((Number(x, "x2") - Number(x, "x1")) < 5)));
        Assert.Equal("M0,0 1,3", cut.FindAll(".mussel-stroke path")[1].GetAttribute("d"));
    }

    [Fact]
    public void ThresholdsAndAnnotationsSitAtTheirLogPositionsAndEndsAtOrBelowZeroReachTheBottom()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.Thresholds, [new ChartThreshold { Value = 10 }, new ChartThreshold { Value = -1 }])
            .Add(static p => p.ThresholdsMode, ChartThresholdsMode.Lines)
            .Add(static p => p.Annotations, [new ChartReferenceBand { Start = -5, End = 10 }, new ChartReferenceLine { Value = 0 }, new ChartReferenceLine { Value = 1e5 }])
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log))
            .AddChildContent<LineSeries<Sample>>(series => series.Add(static p => p.Items, Samples([1, 100])).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value)));

        var labels = cut.FindAll(".mussel-axis:not([data-axis]) text[text-anchor='end']").ToDictionary(static x => x.TextContent, static x => Number(x, "y"));
        Assert.Equal("100K", labels.Keys.Last());
        var threshold = Assert.Single(cut.FindAll(".mussel-threshold"));
        Assert.Equal(labels["10"], Number(threshold, "y1"), 1);
        var line = Assert.Single(cut.FindAll(".mussel-annotation-line"));
        Assert.Equal(labels["100K"], Number(line, "y1"), 1);
        var (top, bottom) = Band(cut.Find(".mussel-annotation-band").GetAttribute("d")!);
        Assert.Equal(labels["10"], top, 1);
        Assert.Equal(labels["1"], bottom, 1);
    }

    [Fact]
    public void DataLabelsAndMarkersLeaveOutValuesAtOrBelowZeroAndShowTheOriginalValue()
    {
        var cut = RenderLine([0, 2, 100], chart: static p => p.Add(static x => x.DataLabelsMode, ChartDataLabelsMode.All), shape: ChartMarkerShape.Diamond);

        Assert.Equal(["100", "2"], cut.FindAll(".mussel-data-label").Select(static x => x.TextContent).Order(StringComparer.Ordinal));
        Assert.Equal(["translate:1px 0px", "translate:2px 1.69897px"], cut.FindAll(".mussel-point-markers path").Select(static x => x.GetAttribute("style")));
    }

    [Fact]
    public void TheLastDataLabelIsLeftOutWhenTheLastValueIsAtOrBelowZero()
    {
        Assert.Empty(RenderLine([5, 10, 0], chart: static p => p.Add(static x => x.DataLabelsMode, ChartDataLabelsMode.Last), live: true).FindAll(".mussel-data-label"));
        Assert.Equal(["20"], RenderLine([5, 10, 20], chart: static p => p.Add(static x => x.DataLabelsMode, ChartDataLabelsMode.Last)).FindAll(".mussel-data-label").Select(static x => x.TextContent));
        Assert.Equal(["10", "5"], RenderLine([5, 10, 0], chart: static p => p.Add(static x => x.DataLabelsMode, ChartDataLabelsMode.All)).FindAll(".mussel-data-label").Select(static x => x.TextContent).Order(StringComparer.Ordinal));

        var bars = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.Last)
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log))
            .AddChildContent<BarSeries<CategoryItem>>(series => series.Add(static p => p.Items, [new("A", 50), new("B", 20), new("C", 0)]).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Value)));
        Assert.Empty(bars.FindAll(".mussel-data-label"));
    }

    [Fact]
    public void TheSmallestDataLabelIsTheSmallestValueAboveZero()
    {
        var line = RenderLine([0, 2, 100], chart: static p => p.Add(static x => x.DataLabelsMode, ChartDataLabelsMode.MinMax));
        Assert.Equal(["100", "2"], line.FindAll(".mussel-data-label").Select(static x => x.TextContent).Order(StringComparer.Ordinal));

        var bars = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.MinMax)
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log))
            .AddChildContent<BarSeries<CategoryItem>>(series => series.Add(static p => p.Items, [new("A", 10), new("B", 0), new("C", 500)]).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Value)));
        Assert.Equal(["10", "500"], bars.FindAll(".mussel-data-label").Select(static x => x.TextContent).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void ThresholdBandsSitBetweenTheLogsOfTheirValues()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.Thresholds, [new ChartThreshold { Value = 0 }, new ChartThreshold { Value = 10 }])
            .Add(static p => p.ThresholdsMode, ChartThresholdsMode.Bands)
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log))
            .AddChildContent<LineSeries<Sample>>(series => series.Add(static p => p.Items, Samples([1, 100])).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value)));

        var labels = cut.FindAll(".mussel-axis:not([data-axis]) text[text-anchor='end']").ToDictionary(static x => x.TextContent, static x => Number(x, "y"));
        var bands = cut.FindAll(".mussel-band").OrderBy(static x => Number(x, "y")).ToList();
        Assert.Equal(2, bands.Count);
        Assert.Equal(labels["100"], Number(bands[0], "y"), 1);
        Assert.Equal(labels["10"], Number(bands[0], "y") + Number(bands[0], "height"), 1);
        Assert.Equal(labels["10"], Number(bands[1], "y"), 1);
        Assert.Equal(labels["1"], Number(bands[1], "y") + Number(bands[1], "height"), 1);
    }

    [Fact]
    public void BarAndRangeBarLabelsLeaveOutEndsAtOrBelowZero()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.All)
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log))
            .AddChildContent<BarSeries<CategoryItem>>(series => series.Add(static p => p.Items, [new("A", 10), new("B", 0)]).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Value))
            .AddChildContent<RangeBarSeries<CategoryItem>>(series => series.Add(static p => p.Items, [new("A", 0, 100), new("B", 2, 50)]).Add(static p => p.Category, static x => x.Name).Add(static p => p.Low, static x => x.Value).Add(static p => p.High, static x => x.Other)));

        Assert.Equal(["10", "100", "2", "50"], cut.FindAll(".mussel-data-label").Select(static x => x.TextContent).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void TheLivePointSitsAtTheLogOfTheLastValueAndLeavesOutValuesAtOrBelowZero()
    {
        var cut = RenderLine([1, 100], live: true);
        var labels = cut.FindAll(".mussel-axis:not([data-axis]) text[text-anchor='end']").ToDictionary(static x => x.TextContent, static x => Number(x, "y"));
        Assert.Equal(labels["100"], Number(cut.Find(".mussel-live-ring"), "cy"), 1);

        Assert.Empty(RenderLine([1, 0], live: true).FindAll(".mussel-live"));
    }

    [Fact]
    public void ChangingTheScaleRedrawsTheSeries()
    {
        var items = new ChartRingBuffer<Sample>(10);
        foreach (var item in Samples([1, 10, 100]))
        {
            items.Push(item);
        }

        RenderFragment Children(ChartScaleDistribution scale) => builder =>
        {
            builder.OpenComponent<NumericAxis>(0);
            builder.AddAttribute(1, nameof(NumericAxis.ScaleDistribution), scale);
            builder.CloseComponent();
            builder.OpenComponent<LineSeries<Sample>>(2);
            builder.AddAttribute(3, nameof(LineSeries<>.Items), items);
            builder.AddAttribute(4, nameof(LineSeries<>.X), (Func<Sample, DateTime>)(static x => x.Time));
            builder.AddAttribute(5, nameof(LineSeries<>.Y), (Func<Sample, double>)(static x => x.Value));
            builder.CloseComponent();
        };

        var cut = Render<MusselChartView>(parameters => parameters.Add(static p => p.TimeZone, TimeZoneInfo.Utc).Add(static p => p.ChildContent, Children(ChartScaleDistribution.Linear)));
        Assert.Equal("M0,0 1,9 2,99", cut.Find(".mussel-stroke path").GetAttribute("d"));

        cut.Render(parameters => parameters.Add(static p => p.ChildContent, Children(ChartScaleDistribution.Log)));
        Assert.Equal("M0,0 1,1 2,2", cut.Find(".mussel-stroke path").GetAttribute("d"));

        cut.Render(parameters => parameters.Add(static p => p.ChildContent, Children(ChartScaleDistribution.Linear)));
        Assert.Equal("M0,0 1,9 2,99", cut.Find(".mussel-stroke path").GetAttribute("d"));
    }

    [Fact]
    public void AppendedPointsAreDrawnAtTheirLogPositions()
    {
        var buffer = new ChartRingBuffer<Sample>(10);
        buffer.Push(new Sample(Start, 1));
        buffer.Push(new Sample(Start.AddSeconds(1), 10));
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log))
            .AddChildContent<LineSeries<Sample>>(series => series.Add(static p => p.Items, buffer).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value)));
        Assert.Equal("M0,0 1,1", cut.Find(".mussel-stroke path").GetAttribute("d"));

        buffer.Push(new Sample(Start.AddSeconds(2), 0));
        buffer.Push(new Sample(Start.AddSeconds(3), 1000));
        cut.Render();

        var line = cut.Find(".mussel-stroke path");
        Assert.Equal("M0,0 1,1 2,-400 3,3", line.GetAttribute("d"));
        Assert.Equal("1 10 0 1000", line.GetAttribute("data-values"));
    }

    [Fact]
    public void TheLegendKeepsTheOriginalValues()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.LegendVisible, true)
            .Add(static p => p.LegendMode, ChartLegendMode.Table)
            .Add(static p => p.LegendValues, ChartLegendValues.Min | ChartLegendValues.Max)
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log))
            .AddChildContent<LineSeries<Sample>>(series => series.Add(static p => p.Items, Samples([0, 2, 100])).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value).Add(static p => p.Title, "A")));

        Assert.Equal(["0", "100"], cut.FindAll(".mussel-legend-row td").Skip(1).Select(static x => x.TextContent));
    }

    private static Sample[] Samples(IEnumerable<double> values) => [.. values.Select(static (x, i) => new Sample(Start.AddSeconds(i), x))];

    private static List<string> AxisTexts(IRenderedComponent<MusselChartView> cut) =>
        [.. cut.FindAll(".mussel-axis:not([data-axis]) text[text-anchor='end']").OrderByDescending(static x => Number(x, "y")).Select(static x => x.TextContent)];

    private static double Number(IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);

    private static List<(double First, double Second)> Curves(string path)
    {
        var curves = new List<(double First, double Second)>();
        foreach (var segment in path.Split('C')[1..])
        {
            var points = segment.Trim().Split(' ');
            curves.Add((Double.Parse(points[0].Split(',')[1], CultureInfo.InvariantCulture), Double.Parse(points[1].Split(',')[1], CultureInfo.InvariantCulture)));
        }

        return curves;
    }

    private static (double Top, double Bottom) Band(string path)
    {
        var top = Double.Parse(path[1..].Split('H')[0].Split(',')[1], CultureInfo.InvariantCulture);
        var size = Double.Parse(path.Split('v')[1].Split('H')[0], CultureInfo.InvariantCulture);
        return (top, top + size);
    }

    private IRenderedComponent<MusselChartView> RenderLine(
        IEnumerable<double> values,
        Action<ComponentParameterCollectionBuilder<NumericAxis>>? axis = null,
        Action<ComponentParameterCollectionBuilder<MusselChartView>>? chart = null,
        double height = 240,
        ChartScaleDistribution scale = ChartScaleDistribution.Log,
        ChartLineInterpolation interpolation = ChartLineInterpolation.Linear,
        ChartMarkerShape? shape = null,
        bool live = false) =>
        Render<MusselChartView>(parameters =>
        {
            parameters
                .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
                .Add(static p => p.Culture, CultureInfo.InvariantCulture)
                .Add(static p => p.Height, height)
                .AddChildContent<NumericAxis>(builder =>
                {
                    builder.Add(static p => p.ScaleDistribution, scale);
                    axis?.Invoke(builder);
                });
            chart?.Invoke(parameters);
            parameters.AddChildContent<LineSeries<Sample>>(series =>
            {
                series
                    .Add(static p => p.Items, Samples(values))
                    .Add(static p => p.X, static x => x.Time)
                    .Add(static p => p.Y, static x => x.Value)
                    .Add(static p => p.Interpolation, interpolation)
                    .Add(static p => p.LiveIndicatorVisible, live);
                if (shape is { } marker)
                {
                    series.Add(static p => p.ShowMarkers, ChartVisibilityMode.Always).Add(static p => p.MarkerShape, marker);
                }
            });
        });
}
