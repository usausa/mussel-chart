namespace MusselChart;

using AngleSharp.Dom;

public sealed class MusselChartPlotScaleTests : BunitContext
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly Sample[] Narrow = [new(Start, 0.001), new(Start.AddSeconds(1), 0.005), new(Start.AddSeconds(2), 0.003)];

    private static readonly Sample[] Outlier = [new(Start, 1e6), new(Start.AddSeconds(1), 1e6 + 0.5), new(Start.AddSeconds(2), 0), new(Start.AddSeconds(3), 1e6 + 0.25)];

    private static readonly Sample[] LogOutlier = [new(Start, 100), new(Start.AddSeconds(1), 100.0005), new(Start.AddSeconds(2), 0), new(Start.AddSeconds(3), 100.001)];

    public MusselChartPlotScaleTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void ANarrowLineIsWrittenLargerSoThePlotScaleStaysWithinAThousand()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Narrow).Add(static p => p.ShowMarkers, ChartVisibilityMode.Always)));

        var matrix = Matrix(cut.Find(".mussel-plot"));
        Assert.InRange(-matrix[3], 100, 1000);
        Assert.Equal("100", cut.Find("svg").GetAttribute("data-value-scale"));
        Assert.Equal(Pixels(cut, 0.001, 0.005, 0.003), Round(Points(cut.Find(".mussel-stroke path").GetAttribute("d")!).Select(x => Apply(matrix, x.X, x.Y).Y)));
        Assert.Equal(Pixels(cut, 0.001, 0.005, 0.003), Round(Points(cut.Find(".mussel-point-markers path").GetAttribute("d")!).Select(x => Apply(matrix, x.X, x.Y).Y)));
    }

    [Fact]
    public void TheShapesOfANarrowLineStayAtTheirPointsAndKeepTheirSize()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Narrow).Add(static p => p.ShowMarkers, ChartVisibilityMode.Always).Add(static p => p.MarkerShape, ChartMarkerShape.Diamond)));

        var plot = cut.Find(".mussel-plot");
        var matrix = Matrix(plot);
        var style = plot.GetAttribute("style")!.Split(';').Select(static x => x.Split(':')).ToDictionary(static x => x[0], static x => Double.Parse(x[1], CultureInfo.InvariantCulture));
        Assert.InRange(-matrix[3], 100, 1000);
        Assert.Equal(-1 / matrix[3], style["--mussel-inverse-y"], 9);
        var centers = cut.FindAll(".mussel-point-shapes path")
            .Select(static x => x.GetAttribute("style")!["translate:".Length..].Split(' ').Select(static y => Double.Parse(y[..^2], CultureInfo.InvariantCulture)).ToArray())
            .Select(x => Apply(matrix, x[0], x[1]).Y);
        Assert.Equal(Pixels(cut, 0.001, 0.005, 0.003), Round(centers));
    }

    [Fact]
    public void TheBarsOfANarrowSeriesKeepTheirPixels()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<BarSeries<Sample>>(series => series
                .Add(static p => p.Items, Narrow)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)));

        var matrix = Matrix(cut.Find(".mussel-plot"));
        Assert.InRange(-matrix[3], 100, 1000);
        var bars = cut.FindAll(".mussel-bars rect").ToList();
        Assert.Equal(Pixels(cut, 0, 0, 0), Round(bars.Select(x => Apply(matrix, 0, Number(x, "y")).Y)));
        Assert.Equal(Pixels(cut, 0.001, 0.005, 0.003), Round(bars.Select(x => Apply(matrix, 0, Number(x, "y") + Number(x, "height")).Y)));
    }

    [Fact]
    public void TheMarkersOfANarrowSeriesPassThroughThePlotToTheirPixels()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Narrow))
            .AddChildContent<ScatterSeries<Sample>>(series => series
                .Add(static p => p.Items, Narrow)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)));

        var matrix = Matrix(cut.Find(".mussel-plot"));
        var markers = cut.Find(".mussel-markers");
        var offset = markers.GetAttribute("transform")!["translate(".Length..^1].Split(' ').Select(static x => Double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        foreach (var marker in markers.QuerySelectorAll("circle"))
        {
            var (x, y) = Apply(matrix, Number(marker, "data-x"), Number(marker, "data-y"));
            Assert.Equal(Number(marker, "cx") + offset[0], x, 6);
            Assert.Equal(Number(marker, "cy") + offset[1], y, 6);
        }
    }

    [Fact]
    public void AHorizontalChartScalesTheValuesOfItsNarrowSeriesToo()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Orientation, ChartOrientation.Horizontal)
            .AddChildContent<BarSeries<Sample>>(series => series
                .Add(static p => p.Items, Narrow)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)));

        var matrix = Matrix(cut.Find(".mussel-plot"));
        Assert.InRange(matrix[2], 100, 1000);
        Assert.Equal("1000", cut.Find("svg").GetAttribute("data-value-scale"));
    }

    [Fact]
    public void TheScaleFollowsTheRangeAndRewritesThePointsWhenItChanges()
    {
        var buffer = new ChartRingBuffer<Sample>(3);
        buffer.Push(new Sample(Start, 0));
        buffer.Push(new Sample(Start.AddSeconds(1), 50));
        buffer.Push(new Sample(Start.AddSeconds(2), 100));
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, buffer)));
        Assert.Null(cut.Find("svg").GetAttribute("data-value-scale"));

        foreach (var (second, value) in new[] { (3, 0.001), (4, 0.005), (5, 0.003) })
        {
            buffer.Push(new Sample(Start.AddSeconds(second), value));
        }

        cut.Render();

        var matrix = Matrix(cut.Find(".mussel-plot"));
        Assert.InRange(-matrix[3], 100, 1000);
        Assert.Equal("100", cut.Find("svg").GetAttribute("data-value-scale"));
        Assert.Equal(Pixels(cut, 0.001, 0.005, 0.003), Round(Points(cut.Find(".mussel-stroke path").GetAttribute("d")!).Select(x => Apply(matrix, x.X, x.Y).Y)));

        foreach (var (second, value) in new[] { (6, 0d), (7, 5000d), (8, 10000d) })
        {
            buffer.Push(new Sample(Start.AddSeconds(second), value));
        }

        cut.Render();

        Assert.Null(cut.Find("svg").GetAttribute("data-value-scale"));
        Assert.InRange(-Matrix(cut.Find(".mussel-plot"))[3], 0.001, 1000);
    }

    [Fact]
    public async Task PointsThatArriveWhileTheScaleIsChosenAgainKeepThePlotScaleWithinAThousand()
    {
        var buffer = new ChartRingBuffer<Sample>(3);
        buffer.Push(new Sample(Start, 0));
        buffer.Push(new Sample(Start.AddSeconds(1), 50));
        buffer.Push(new Sample(Start.AddSeconds(2), 100));
        var arriving = false;
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, buffer)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, x =>
                {
                    if (arriving)
                    {
                        arriving = false;
                        foreach (var (second, value) in new[] { (6, 0.0030001), (7, 0.0030002), (8, 0.0030003) })
                        {
                            buffer.Push(new Sample(Start.AddSeconds(second), value));
                        }
                    }

                    return x.Value;
                })));

        var scale = 0d;
        List<double> drawn = [];
        List<double> expected = [];
        await cut.InvokeAsync(() =>
        {
            foreach (var (second, value) in new[] { (3, 0.001), (4, 0.005), (5, 0.003) })
            {
                buffer.Push(new Sample(Start.AddSeconds(second), value));
            }

            arriving = true;
            cut.Render();
            var matrix = Matrix(cut.Find(".mussel-plot"));
            scale = -matrix[3];
            drawn = Round(Points(cut.Find(".mussel-stroke path").GetAttribute("d")!).Select(x => Apply(matrix, x.X, x.Y).Y));
            expected = Pixels(cut, 0.0030001, 0.0030002, 0.0030003);
        });

        Assert.InRange(scale, 1, 1000);
        Assert.Equal(expected, drawn);
    }

    [Fact]
    public void ANewPointOfTheSameRangeLeavesTheWrittenChunksAlone()
    {
        var buffer = new ChartRingBuffer<Sample>(100);
        for (var i = 0; i < 40; i++)
        {
            buffer.Push(new Sample(Start.AddSeconds(i), 0.001 + (0.004 * (i % 5) / 4)));
        }

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, buffer)));
        var before = cut.Find(".mussel-stroke path").GetAttribute("d");

        buffer.Push(new Sample(Start.AddSeconds(40), 0.002));
        cut.Render();

        Assert.Equal("100", cut.Find("svg").GetAttribute("data-value-scale"));
        Assert.Equal(before, cut.Find(".mussel-stroke path").GetAttribute("d"));
    }

    [Fact]
    public void ASmallerChangeOfRangeKeepsTheScaleAndTheWrittenChunks()
    {
        var buffer = new ChartRingBuffer<Sample>(100);
        for (var i = 0; i < 40; i++)
        {
            buffer.Push(new Sample(Start.AddSeconds(i), 0.001 + (0.004 * (i % 5) / 4)));
        }

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, buffer)));
        var before = cut.Find(".mussel-stroke path").GetAttribute("d");

        buffer.Push(new Sample(Start.AddSeconds(40), 0.03));
        cut.Render();

        Assert.Equal("100", cut.Find("svg").GetAttribute("data-value-scale"));
        Assert.InRange(-Matrix(cut.Find(".mussel-plot"))[3], 1, 100);
        Assert.Equal(before, cut.Find(".mussel-stroke path").GetAttribute("d"));
    }

    [Fact]
    public void ARangeFixedFarFromTheLowestValueMovesTheOriginToItSoSinglePrecisionKeepsThePointsInPlace()
    {
        var cut = RenderRange(Outlier, 1e6, 1e6 + 1, ChartScaleDistribution.Linear);

        var matrix = Matrix(cut.Find(".mussel-plot"));
        var points = Points(cut.Find(".mussel-stroke path").GetAttribute("d")!).Where(static (_, i) => i != 2).ToList();
        Assert.Equal("1000000", cut.Find("svg").GetAttribute("data-value-base"));
        Assert.All(points.Zip(Frame(cut, 0, 0.5, 0.25)), x => Assert.Equal(x.Second, Apply(matrix, x.First.X, x.First.Y).Y, 0.01));
        Assert.All(points, x => Assert.Equal(Apply(matrix, x.X, x.Y).Y, Single(matrix, x.X, x.Y), 0.01));
    }

    [Fact]
    public void ANarrowLogRangeTakesTheOriginFromTheLowestPositiveValueSoSinglePrecisionKeepsThePointsInPlace()
    {
        var cut = RenderRange(LogOutlier, 100, 100.001, ChartScaleDistribution.Log);

        var matrix = Matrix(cut.Find(".mussel-plot"));
        var points = Points(cut.Find(".mussel-stroke path").GetAttribute("d")!).Where(static (_, i) => i != 2).ToList();
        var fractions = new[] { 100, 100.0005, 100.001 }.Select(static x => (Math.Log10(x) - 2) / (Math.Log10(100.001) - 2)).ToArray();
        Assert.Equal("2", cut.Find("svg").GetAttribute("data-value-base"));
        Assert.All(points.Zip(Frame(cut, fractions)), x => Assert.Equal(x.Second, Apply(matrix, x.First.X, x.First.Y).Y, 0.01));
        Assert.All(points, x => Assert.Equal(Apply(matrix, x.X, x.Y).Y, Single(matrix, x.X, x.Y), 0.01));
    }

    [Theory]
    [InlineData(ChartScaleDistribution.Linear)]
    [InlineData(ChartScaleDistribution.Log)]
    public void PointsFarOutsideANarrowRangeStopWithinTheReachOfTheBrowsersAndKeepTheirValues(ChartScaleDistribution distribution)
    {
        var cut = distribution == ChartScaleDistribution.Log ? RenderRange(LogOutlier, 100, 100.001, distribution) : RenderRange(Outlier, 1e6, 1e6 + 1, distribution);

        var matrix = Matrix(cut.Find(".mussel-plot"));
        var line = cut.Find(".mussel-stroke path");
        var (x, y) = Points(line.GetAttribute("d")!).ElementAt(2);
        Assert.InRange(Apply(matrix, x, y).Y - Frame(cut, 0)[0], 1e6, 8e6);
        Assert.Equal("0", line.GetAttribute("data-values")!.Split(' ')[2]);
    }

    [Theory]
    [InlineData(5e7)]
    [InlineData(-5e7)]
    public void ANewPointFarOutsideTheRangeIsWrittenWithinTheNumbersOfTheBrowsers(double value)
    {
        var buffer = new ChartRingBuffer<Sample>(10);
        buffer.Push(new Sample(Start, 100));
        var cut = RenderRange(buffer, -2400, 2400, ChartScaleDistribution.Linear);
        Assert.Null(cut.Find("svg").GetAttribute("data-value-scale"));

        buffer.Push(new Sample(Start.AddSeconds(1), value));
        cut.Render();

        var svg = cut.Find("svg");
        Assert.Equal("0.1", svg.GetAttribute("data-value-scale"));
        Assert.Equal((value - Number(svg, "data-value-base")) / 10, Points(cut.Find(".mussel-stroke path").GetAttribute("d")!).Last().Y);
    }

    [Fact]
    public void WideningTheRangeAgainDrawsTheFarPointWhereItIs()
    {
        var cut = RenderRange(Outlier, 1e6, 1e6 + 1, ChartScaleDistribution.Linear);

        cut.FindComponent<NumericAxis>().Render(static parameters => parameters.Add(static p => p.Minimum, 0).Add(static p => p.Maximum, 2e6));

        var matrix = Matrix(cut.Find(".mussel-plot"));
        var line = cut.Find(".mussel-stroke path");
        var (x, y) = Points(line.GetAttribute("d")!).ElementAt(2);
        Assert.Equal(Frame(cut, 0)[0], Apply(matrix, x, y).Y, 0.01);
        Assert.Null(line.GetAttribute("data-values"));
    }

    [Fact]
    public void ALiveChartMovesItsOriginToANarrowRangeAndKeepsItForTheNextPoints()
    {
        var buffer = new ChartRingBuffer<Sample>(10);
        buffer.Push(new Sample(Start, 0));
        buffer.Push(new Sample(Start.AddSeconds(1), 1e6));
        var cut = RenderRange(buffer, 1e6, 1e6 + 1, ChartScaleDistribution.Linear);
        var before = cut.Find(".mussel-stroke path").GetAttribute("d");

        buffer.Push(new Sample(Start.AddSeconds(2), 1e6 + 0.5));
        cut.Render();

        Assert.Equal("1000000", cut.Find("svg").GetAttribute("data-value-base"));
        Assert.Equal(before + " 2,0.5", cut.Find(".mussel-stroke path").GetAttribute("d"));
    }

    [Theory]
    [InlineData(1, "100")]
    [InlineData(1e10, "0.001")]
    [InlineData(1e15, "1E-08")]
    public void StackedBarsOfAnyHeightTakeThePixelsOfTheSameBarsOfPlainNumbers(double factor, string scale)
    {
        var scaled = RenderStackedBars(factor);
        var plain = RenderStackedBars(1000);

        Assert.Equal(scale, scaled.Find("svg").GetAttribute("data-value-scale"));
        Assert.Null(plain.Find("svg").GetAttribute("data-value-scale"));
        Assert.InRange(-Matrix(scaled.Find(".mussel-plot"))[3], 0.001, 1000);
        Assert.Equal(BarPixels(plain), BarPixels(scaled));
    }

    [Theory]
    [InlineData(1, "100")]
    [InlineData(1e10, "0.001")]
    [InlineData(1e15, "1E-08")]
    public void AStackedSmoothAreaOfAnyHeightTakesThePixelsOfTheSameAreaOfPlainNumbers(double factor, string scale)
    {
        var scaled = RenderStackedAreas(factor);
        var plain = RenderStackedAreas(1000);

        Assert.Equal(scale, scaled.Find("svg").GetAttribute("data-value-scale"));
        Assert.Equal(PathPixels(plain, ".mussel-fill path"), PathPixels(scaled, ".mussel-fill path"));
        Assert.Equal(PathPixels(plain, ".mussel-stroke path"), PathPixels(scaled, ".mussel-stroke path"));
    }

    [Fact]
    public void ARangeBarOnATallLogAxisPassesTheScaledLogOfItsHighForTheDot()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Height, 1500)
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log))
            .AddChildContent<RangeBarSeries<CategoryItem>>(series => series.Add(static p => p.Items, [new("A", 2, 8), new("B", 3, 5)]).Add(static p => p.Category, static x => x.Name).Add(static p => p.Low, static x => x.Value).Add(static p => p.High, static x => x.Other)));

        Assert.Equal("10", cut.Find("svg").GetAttribute("data-value-scale"));
        foreach (var bar in cut.FindAll(".mussel-bars rect"))
        {
            Assert.Equal(Number(bar, "y") + Number(bar, "height"), Number(bar, "data-y"), 6);
        }
    }

    [Fact]
    public void TheSecondAxisHasAScaleOfItsOwn()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, [new Sample(Start, 0), new Sample(Start.AddSeconds(2), 100)])
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Narrow).Add(static p => p.YAxis, ChartAxisTarget.Secondary)));

        var svg = cut.Find("svg");
        Assert.Null(svg.GetAttribute("data-value-scale"));
        Assert.Equal("100", svg.GetAttribute("data-secondary-value-scale"));
        Assert.InRange(-Matrix(cut.Find(".mussel-plot[data-axis='secondary']"))[3], 100, 1000);
    }

    private static ComponentParameterCollectionBuilder<LineSeries<Sample>> Line(ComponentParameterCollectionBuilder<LineSeries<Sample>> series, IReadOnlyList<Sample> items) =>
        series
            .Add(static p => p.Items, items)
            .Add(static p => p.X, static x => x.Time)
            .Add(static p => p.Y, static x => x.Value);

    private static List<double> Frame(IRenderedComponent<MusselChartView> cut, params double[] fractions)
    {
        var labels = cut.FindAll(".mussel-axis:not([data-axis]) text[text-anchor='end']").Select(static x => Number(x, "y")).ToList();
        var (bottom, top) = (labels.Max(), labels.Min());
        return [.. fractions.Select(x => bottom + (x * (top - bottom)))];
    }

    private static Sample[] StackItems(double factor) =>
        [new(Start, 0, 0.001 * factor), new(Start.AddSeconds(1), 0.002 * factor, 0.001 * factor), new(Start.AddSeconds(2), 0.001 * factor, 0.001 * factor)];

    private IRenderedComponent<MusselChartView> RenderRange(IReadOnlyList<Sample> items, double minimum, double maximum, ChartScaleDistribution distribution) =>
        Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<NumericAxis>(axis => axis.Add(static p => p.Minimum, minimum).Add(static p => p.Maximum, maximum).Add(static p => p.ScaleDistribution, distribution))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, items)));

    private IRenderedComponent<MusselChartView> RenderStackedBars(double factor)
    {
        var items = StackItems(factor);
        return Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<BarSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value).Add(static p => p.StackGroup, "total"))
            .AddChildContent<BarSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Other).Add(static p => p.StackGroup, "total")));
    }

    private IRenderedComponent<MusselChartView> RenderStackedAreas(double factor)
    {
        var items = StackItems(factor);
        return Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<AreaSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value).Add(static p => p.StackGroup, "total").Add(static p => p.Interpolation, ChartLineInterpolation.Smooth))
            .AddChildContent<AreaSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Other).Add(static p => p.StackGroup, "total")));
    }

    private static List<(double Top, double Bottom)> BarPixels(IRenderedComponent<MusselChartView> cut)
    {
        var matrix = Matrix(cut.Find(".mussel-plot"));
        return [.. cut.FindAll(".mussel-bars rect").Select(x => (Math.Round(Apply(matrix, 0, Number(x, "y") + Number(x, "height")).Y, 3), Math.Round(Apply(matrix, 0, Number(x, "y")).Y, 3)))];
    }

    private static List<double> PathPixels(IRenderedComponent<MusselChartView> cut, string selector)
    {
        var matrix = Matrix(cut.Find(".mussel-plot"));
        return [.. cut.FindAll(selector).SelectMany(static x => Points(x.GetAttribute("d")!.Replace("C", " ", StringComparison.Ordinal).Replace("L", " ", StringComparison.Ordinal).Replace("Z", string.Empty, StringComparison.Ordinal))).Select(x => Math.Round(Apply(matrix, x.X, x.Y).Y, 3))];
    }

    private static List<double> Pixels(IRenderedComponent<MusselChartView> cut, params double[] values)
    {
        var labels = cut.FindAll(".mussel-axis:not([data-axis]) text[text-anchor='end']")
            .Select(static x => (Value: Double.Parse(x.TextContent, CultureInfo.InvariantCulture), Y: Number(x, "y")))
            .OrderBy(static x => x.Value)
            .ToList();
        var (low, high) = (labels[0], labels[^1]);
        return [.. values.Select(x => Math.Round(low.Y + ((x - low.Value) / (high.Value - low.Value) * (high.Y - low.Y)), 3))];
    }

    private static List<double> Round(IEnumerable<double> values) => [.. values.Select(static x => Math.Round(x, 3))];

    private static IEnumerable<(double X, double Y)> Points(string path) =>
        path.Split(['M', ' ', 'h'], StringSplitOptions.RemoveEmptyEntries)
            .Where(static x => x.Contains(',', StringComparison.Ordinal))
            .Select(static x => x.Split(','))
            .Select(static x => (Double.Parse(x[0], CultureInfo.InvariantCulture), Double.Parse(x[1], CultureInfo.InvariantCulture)));

    private static double[] Matrix(IElement element) =>
        [.. element.GetAttribute("transform")!["matrix(".Length..^1].Split(' ').Select(static x => Double.Parse(x, CultureInfo.InvariantCulture))];

    private static (double X, double Y) Apply(double[] m, double x, double y) => ((m[0] * x) + (m[2] * y) + m[4], (m[1] * x) + (m[3] * y) + m[5]);

    private static double Single(double[] m, double x, double y) => ((float)m[1] * (float)x) + ((float)m[3] * (float)y) + (float)m[5];

    private static double Number(IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);
}
