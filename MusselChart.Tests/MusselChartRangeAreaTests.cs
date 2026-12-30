namespace MusselChart;

using MusselChart.Internal;

public sealed class MusselChartRangeAreaTests : BunitContext
{
    private const string Own = "#101010";

    private const string Other = "#202020";

    public MusselChartRangeAreaTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void ABandIsFilledBetweenItsLowAndItsHighWithoutALine()
    {
        var cut = RenderBand([new(0, 10, 30), new(1, 20, 50)]);

        Assert.Equal("RangeArea", cut.Find(".mussel-series").GetAttribute("data-kind"));
        var path = Assert.Single(cut.FindAll(".mussel-fill path"));
        Assert.Equal([(0, 30), (1, 50), (1, 20), (0, 10)], Points(cut, path.GetAttribute("d")!));
        Assert.Equal([Own, "0.35"], [path.GetAttribute("fill"), path.GetAttribute("fill-opacity")]);
        Assert.Empty(cut.FindAll(".mussel-stroke"));
        Assert.NotNull(cut.Find(".mussel-legend-marker rect"));
    }

    [Fact]
    public void TheEndsAreTakenInTheirOrderAndTheAxisDoesNotIncludeZero()
    {
        var cut = RenderBand([new(0, 1030, 1010), new(1, 1020, 1050)]);

        Assert.Equal([(0, 1030), (1, 1050), (1, 1020), (0, 1010)], Points(cut, cut.Find(".mussel-fill path").GetAttribute("d")!));
        Assert.DoesNotContain("0", cut.FindAll(".mussel-axis").SelectMany(static x => x.QuerySelectorAll("text[text-anchor=end]")).Select(static x => x.TextContent));
        Assert.Equal(["1,010 – 1,030"], cut.TipValues(0));
    }

    [Theory]
    [InlineData(false, 2)]
    [InlineData(true, 1)]
    public void ABandIsBrokenWhereAnEndIsMissing(bool connect, int count)
    {
        var cut = RenderBand([new(0, 10, 30), new(1, 20, 50), new(2, Double.NaN, 40), new(3, 20, Double.NaN), new(4, 10, 30), new(5, 20, 50)], series => series.Add(static p => p.ConnectNulls, connect));

        Assert.Equal(count, cut.FindAll(".mussel-fill path").Count);
        Assert.Equal(8, cut.FindAll(".mussel-fill path").Sum(static x => x.GetAttribute("d")!.Split('M', ' ').Count(static y => y.Contains(',', StringComparison.Ordinal))));
        Assert.Null(cut.Tip(2));
        Assert.Null(cut.Tip(3));
    }

    [Fact]
    public void TheTooltipAndTheLegendShowTheBandOnOneRow()
    {
        var cut = RenderBand(
            [new(0, 12, 25), new(1, 14, 28)],
            static series => series.Add(static p => p.ValueFormat, "0.0"),
            static parameters => parameters.Add(static p => p.LegendValues, ChartLegendValues.Max));

        Assert.Equal([new ChartTipRow(Own, "a", "12.0 – 25.0")], cut.Tip(0)!.Rows);
        Assert.Equal("Max: 28.0", Assert.Single(cut.FindAll(".mussel-legend-value")).TextContent);
    }

    [Fact]
    public void AStepBandHasItsCornersOnBothEdges()
    {
        var cut = RenderBand([new(0, 10, 30), new(1, 20, 50)], static series => series.Add(static p => p.Interpolation, ChartLineInterpolation.StepAfter));

        Assert.Equal([(0, 30), (1, 30), (1, 50), (1, 20), (1, 10), (0, 10)], Points(cut, cut.Find(".mussel-fill path").GetAttribute("d")!));
    }

    [Fact]
    public void ALowAtOrBelowZeroIsAtTheBottomOfALogarithmicAxis()
    {
        var cut = RenderBand(
            [new(0, -5, 100), new(1, 10, 1000)],
            null,
            static parameters => parameters.AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log).Add(static p => p.Minimum, 1).Add(static p => p.Maximum, 1000)));

        var points = Points(cut, cut.Find(".mussel-fill path").GetAttribute("d")!);
        Assert.Equal([2, 3, 1], points.Take(3).Select(static x => x.Y));
        Assert.True(points[3].Y <= 0);
        Assert.Equal(["-5 – 100"], cut.TipValues(0));
    }

    [Fact]
    public void ABandHasNoLabelsAndNoPointsAndIsNotStacked()
    {
        var cut = RenderBand([new(0, 10, 30)], null, static parameters => parameters.Add(static p => p.DataLabelsMode, ChartDataLabelsMode.All));

        Assert.Empty(cut.FindAll(".mussel-data-label"));
        Assert.Empty(cut.FindAll(".mussel-point-caps"));
    }

    [Fact]
    public void ThresholdsColorABandByItsHeight()
    {
        var cut = RenderBand([new(0, 10, 30), new(1, 20, 50)], static series => series.Add(static p => p.Thresholds, [new ChartThreshold { Value = 25, Color = Other }]));

        Assert.Equal($"url(#{cut.Find("linearGradient").Id})", cut.Find(".mussel-fill path").GetAttribute("fill"));
        Assert.Equal([Own, Other], cut.FindAll("linearGradient stop").Select(static x => x.GetAttribute("stop-color")));
    }

    [Fact]
    public void ManyPointsKeepTheLowestLowAndTheHighestHigh()
    {
        var items = Enumerable.Range(0, 20000).Select(static i => new Band(i, i == 7003 ? -100 : 10, i == 12007 ? 200 : 20)).ToArray();

        var cut = RenderBand(items);

        var points = cut.FindAll(".mussel-fill path").SelectMany(x => Points(cut, x.GetAttribute("d")!)).ToList();
        Assert.InRange(points.Count, 1000, 10000);
        Assert.Contains((7003, -100), points);
        Assert.Contains((12007, 200), points);
    }

    [Fact]
    public void ABandFollowsTheLegendAndItsParameters()
    {
        var cut = RenderBand([new(0, 10, 30), new(1, 20, 50)], null, static parameters => parameters.Add(static p => p.LegendToggleEnabled, true).AddChildContent<LineSeries<Band>>(static series => series.Add(static p => p.Items, [new(0, 10, 30)]).Add(static p => p.XValue, static x => x.X).Add(static p => p.Y, static x => x.High)));
        var series = cut.FindComponent<RangeAreaSeries<Band>>();

        series.Render(static parameters => parameters.Add(static p => p.FillOpacity, 0.5).Add(static p => p.Low, static x => x.Low / 2));
        Assert.Equal("0.5", cut.Find(".mussel-fill path").GetAttribute("fill-opacity"));
        Assert.Equal((0, 5), Points(cut, cut.Find(".mussel-fill path").GetAttribute("d")!)[^1]);

        cut.Find(".mussel-legend-item").Click();
        Assert.Empty(cut.FindAll(".mussel-fill path"));
    }

    private static (double X, double Y)[] Places(string path) =>
        path.Split(['M', 'L', 'Z', 'z', ' '], StringSplitOptions.RemoveEmptyEntries).Select(static x => (Double.Parse(x.Split(',')[0], CultureInfo.InvariantCulture), Double.Parse(x.Split(',')[1], CultureInfo.InvariantCulture))).ToArray();

    private static (double X, double Y)[] Points(IRenderedComponent<MusselChartView> cut, string path) =>
        Places(path).Select(x => (x.X, Math.Round((x.Y / cut.ValueScale()) + cut.ValueBase(), 3))).ToArray();

    private IRenderedComponent<MusselChartView> RenderBand(Band[] items, Action<ComponentParameterCollectionBuilder<RangeAreaSeries<Band>>>? setup = null, Action<ComponentParameterCollectionBuilder<MusselChartView>>? chart = null) =>
        Render<MusselChartView>(parameters =>
        {
            parameters.AddChildContent<RangeAreaSeries<Band>>(series =>
            {
                series
                    .Add(static p => p.Items, items)
                    .Add(static p => p.XValue, static x => x.X)
                    .Add(static p => p.Low, static x => x.Low)
                    .Add(static p => p.High, static x => x.High)
                    .Add(static p => p.Title, "a")
                    .Add(static p => p.Color, Own);
                setup?.Invoke(series);
            });
            parameters.Add(static p => p.LegendVisible, true);
            chart?.Invoke(parameters);
        });

    private sealed record Band(double X, double Low, double High);
}
