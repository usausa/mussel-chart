namespace MusselChart;

using AngleSharp.Dom;

public sealed class MusselChartPlotScaleTests : BunitContext
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly Sample[] Narrow = [new(Start, 0.001), new(Start.AddSeconds(1), 0.005), new(Start.AddSeconds(2), 0.003)];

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

        foreach (var (second, value) in new[] { (6, 0d), (7, 50d), (8, 100d) })
        {
            buffer.Push(new Sample(Start.AddSeconds(second), value));
        }

        cut.Render();

        Assert.Null(cut.Find("svg").GetAttribute("data-value-scale"));
        Assert.InRange(-Matrix(cut.Find(".mussel-plot"))[3], 1, 1000);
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
    public void StackedBarsOfANarrowSeriesTakeThePixelsOfTheSameBarsAThousandTimesTaller()
    {
        var narrow = RenderStackedBars(1);
        var wide = RenderStackedBars(1000);

        Assert.Equal("100", narrow.Find("svg").GetAttribute("data-value-scale"));
        Assert.Equal(BarPixels(wide), BarPixels(narrow));
    }

    [Fact]
    public void AStackedSmoothAreaOfANarrowSeriesTakesThePixelsOfTheSameAreaAThousandTimesTaller()
    {
        var narrow = RenderStackedAreas(1);
        var wide = RenderStackedAreas(1000);

        Assert.Equal("100", narrow.Find("svg").GetAttribute("data-value-scale"));
        Assert.Equal(PathPixels(wide, ".mussel-fill path"), PathPixels(narrow, ".mussel-fill path"));
        Assert.Equal(PathPixels(wide, ".mussel-stroke path"), PathPixels(narrow, ".mussel-stroke path"));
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

    private static Sample[] StackItems(double factor) =>
        [new(Start, 0, 0.001 * factor), new(Start.AddSeconds(1), 0.002 * factor, 0.001 * factor), new(Start.AddSeconds(2), 0.001 * factor, 0.001 * factor)];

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

    private static double Number(IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);
}
