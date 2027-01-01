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
        var cut = RenderBand([new(0, 10, 30), new(1, 20, 50)], null, static parameters => parameters.Add(static p => p.DataLabelsMode, ChartDataLabelsMode.All));

        Assert.Empty(cut.FindAll(".mussel-data-label"));
        Assert.Empty(cut.FindAll(".mussel-point-caps"));
    }

    [Fact]
    public void APointWithoutAnotherBesideItHasADotOnBothEnds()
    {
        var one = RenderBand([new(0, 10, 30)]);
        var gaps = RenderBand([new(0, 11, 31), new(1, Double.NaN, 3), new(2, 12, 32), new(3, 1, Double.NaN), new(4, 13, 33), new(5, 14, 34), new(6, Double.NaN, 3), new(7, 15, 35)]);

        Assert.Equal([(0, 30), (0, 10)], Dots(one));
        Assert.Equal([(0, 31), (0, 11), (2, 32), (2, 12), (7, 35), (7, 15)], Dots(gaps));
        var dots = Assert.Single(gaps.FindAll(".mussel-point-caps"));
        Assert.Equal([Own, "8", "round"], [dots.GetAttribute("stroke"), dots.GetAttribute("stroke-width"), dots.GetAttribute("stroke-linecap")]);
        Assert.Empty(gaps.FindAll(".mussel-stroke"));
        Assert.Empty(one.Find(".mussel-empty").TextContent);
        Assert.Equal(PlotLeft(gaps) - 4, Double.Parse(gaps.Find("clipPath rect").GetAttribute("x")!, CultureInfo.InvariantCulture), 1);
    }

    [Fact]
    public void ConnectedPointsHaveNoDots()
    {
        var cut = RenderBand([new(0, 10, 30), new(1, Double.NaN, 3), new(2, 12, 32)], static series => series.Add(static p => p.ConnectNulls, true));

        Assert.Empty(cut.FindAll(".mussel-point-caps"));
    }

    [Fact]
    public void PointsApartByMoreThanTheLongestGapHaveDots()
    {
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var cut = Render<MusselChartView>(parameters => parameters.AddChildContent<RangeAreaSeries<Band>>(series => series
            .Add(static p => p.Items, [new(0, 10, 30), new(1, 11, 31), new(9, 12, 32)])
            .Add(static p => p.X, x => start.AddMinutes(x.X))
            .Add(static p => p.Low, static x => x.Low)
            .Add(static p => p.High, static x => x.High)
            .Add(static p => p.MaxGap, TimeSpan.FromMinutes(2))));

        Assert.Equal([32, 12], Dots(cut).Select(static x => x.Y));
    }

    [Fact]
    public void ADotOutsideTheViewIsNotDrawn()
    {
        var cut = RenderBand(
            [new(0, 11, 31), new(1, Double.NaN, 3), new(2, 12, 32), new(3, 13, 33), new(4, Double.NaN, 3), new(5, 14, 34)],
            null,
            static parameters => parameters.AddChildContent<NumericXAxis>(static axis => axis.Add(static p => p.Minimum, 1.5).Add(static p => p.Maximum, 3.5)));

        Assert.Empty(cut.FindAll(".mussel-point-caps"));
    }

    [Fact]
    public void ADotOutsideTheViewIsNotDrawnWhenXGoesBack()
    {
        var cut = RenderBand(
            [new(5, 14, 34), new(4, Double.NaN, 3), new(3, 13, 33), new(2, Double.NaN, 3), new(0, 11, 31)],
            null,
            static parameters => parameters.AddChildContent<NumericXAxis>(static axis => axis.Add(static p => p.Minimum, 1.5).Add(static p => p.Maximum, 3.5)));

        Assert.Equal([33, 13], Dots(cut).Select(static x => x.Y));
    }

    [Fact]
    public void EachDotTakesTheColorOfItsHeight()
    {
        var cut = RenderBand([new(0, 10, 30)], static series => series.Add(static p => p.Thresholds, [new ChartThreshold { Value = 25, Color = Other }]), Select);

        var marks = cut.FindAll(".mussel-point-caps");
        Assert.Equal([Own, Other], marks.Select(static x => x.GetAttribute("stroke")));
        Assert.Equal([(0, 10), (0, 30)], Dots(cut));
        Assert.Equal([Other, Own], cut.FindAll(".mussel-selection-marks > circle").Select(static x => x.GetAttribute("fill")));

        static void Select(ComponentParameterCollectionBuilder<MusselChartView> parameters) => parameters.Add(static p => p.SelectionMode, ChartSelectionMode.Item).Add(static p => p.SelectedItem, new Band(0, 10, 30));
    }

    [Theory]
    [InlineData(5, 20.95, false)]
    [InlineData(5, 20.95, true)]
    [InlineData(19.05, 35, false)]
    [InlineData(19.05, 35, true)]
    public void APointThatIsJoinedOutsideTheViewHasNoDot(double from, double to, bool log)
    {
        Band[] items = [.. Enumerable.Range(0, 40).Select(static i => new Band(i, i == 20 ? Double.NaN : 10, 30))];
        var cut = RenderBand(items, null, parameters => parameters
            .AddChildContent<NumericXAxis>(axis => axis.Add(static p => p.Minimum, from).Add(static p => p.Maximum, to))
            .AddChildContent<NumericAxis>(axis => axis.Add(static p => p.ScaleDistribution, log ? ChartScaleDistribution.Log : ChartScaleDistribution.Linear)));

        Assert.Empty(Dots(cut));
    }

    [Fact]
    public void AnIsolatedPointBesideTheViewKeepsItsDots()
    {
        Band[] items = [.. Enumerable.Range(0, 40).Select(static i => new Band(i, i is 20 or 22 ? Double.NaN : 10, 30))];
        var cut = RenderBand(items, null, static parameters => parameters.AddChildContent<NumericXAxis>(static axis => axis.Add(static p => p.Minimum, 5).Add(static p => p.Maximum, 20.95)));

        Assert.Equal([30, 10], Dots(cut).Select(static x => x.Y));
    }

    [Theory]
    [InlineData(new[] { 1, 3 }, 5, 30)]
    [InlineData(new[] { 5 }, 37, 90)]
    public void AFlowingBandKeepsTheDotsOfItsPoints(int[] missing, int cycle, int count)
    {
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var buffer = new ChartRingBuffer<Band>(6);
        for (var i = 0; i < 6; i++)
        {
            Push(i);
        }

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<RangeAreaSeries<Band>>(series => series
                .Add(static p => p.Items, buffer)
                .Add(static p => p.X, x => start.AddSeconds(x.X))
                .Add(static p => p.Low, static x => x.Low)
                .Add(static p => p.High, static x => x.High)));
        for (var i = 6; i < count; i++)
        {
            Push(i);
            cut.Render();

            var expected = buffer.Where((x, index) => Double.IsFinite(x.Low) && ((index == 0) || Double.IsNaN(buffer[index - 1].Low)) && ((index == buffer.Count - 1) || Double.IsNaN(buffer[index + 1].Low))).SelectMany(static x => new[] { x.High, x.Low });
            Assert.Equal(expected, Dots(cut).Select(static x => x.Y));
        }

        void Push(int index) => buffer.Push(new Band(index, missing.Contains(index % cycle) ? Double.NaN : index, index + 100));
    }

    [Theory]
    [InlineData(ChartSelectionMode.Item)]
    [InlineData(ChartSelectionMode.Category)]
    public void ASelectedPointHasADotOnBothEnds(ChartSelectionMode mode)
    {
        Band[] items = [new(0, 10, 30), new(1, 20, 50), new(2, 10, 40)];
        var cut = RenderBand(items, null, parameters => parameters.Add(static p => p.SelectionMode, mode).Add(static p => p.MultiSelectEnabled, true).Add(static p => p.SelectedItems, [new ChartSelection(null, items[1]), new ChartSelection(null, items[2])]));

        var marks = cut.FindAll(".mussel-selection-marks > circle");
        Assert.Equal(4, marks.Count);
        Assert.All(marks, static x => Assert.Equal([Own, "4"], [x.GetAttribute("fill"), x.GetAttribute("r")]));
        Assert.Equal(2, marks.Select(static x => x.GetAttribute("cx")).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal([50, 20, 40, 10], marks.Select(x => Math.Round(ValueAt(cut, x.GetAttribute("cy")!), 1)));
        Assert.Equal("mussel-series", cut.Find(".mussel-series").GetAttribute("class"));
    }

    [Fact]
    public void ALowOutsideALogarithmicAxisHasNoDot()
    {
        Band[] items = [new(0, -5, 100), new(1, Double.NaN, 3), new(2, 10, 1000)];
        var cut = RenderBand(items, null, parameters => parameters
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItem, items[0])
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log)));

        Assert.Single(cut.FindAll(".mussel-selection-marks > circle"));
        Assert.Equal([2, 3, 1], Dots(cut).Select(static x => Math.Round(x.Y, 6)));
    }

    [Fact]
    public void APointBelowALogarithmicAxisHasNoDot()
    {
        var cut = RenderBand([new(0, -5, -1), new(1, Double.NaN, 3), new(2, 10, 1000)], null, static parameters => parameters.AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log)));

        Assert.Equal([3, 1], Dots(cut).Select(static x => Math.Round(x.Y, 6)));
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

    private static (double X, double Y)[] Dots(IRenderedComponent<MusselChartView> cut) =>
        cut.FindAll(".mussel-point-caps path").SelectMany(x => Points(cut, x.GetAttribute("d")!.Replace("h5e-4", string.Empty, StringComparison.Ordinal))).ToArray();

    private static double[] Matrix(IRenderedComponent<MusselChartView> cut) =>
        cut.Find(".mussel-plot").GetAttribute("transform")!["matrix(".Length..^1].Split(' ').Select(static x => Double.Parse(x, CultureInfo.InvariantCulture)).ToArray();

    private static double PlotLeft(IRenderedComponent<MusselChartView> cut) => Matrix(cut)[4];

    private static double ValueAt(IRenderedComponent<MusselChartView> cut, string y)
    {
        var matrix = Matrix(cut);
        return ((Double.Parse(y, CultureInfo.InvariantCulture) - matrix[5]) / matrix[3] / cut.ValueScale()) + cut.ValueBase();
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
