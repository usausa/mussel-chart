namespace MusselChart;

using AngleSharp.Dom;

public sealed class MusselChartPositionScaleTests : BunitContext
{
    private const double MostWritten = 1.6e7;

    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

    public MusselChartPositionScaleTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void AYearOfDaysIsWrittenInSmallNumbersOnAPlotOfAModestScale()
    {
        var cut = RenderLine(Samples(366, Day));

        var matrix = Matrix(cut);
        var grid = cut.Find(".mussel-grid line");
        var points = cut.FindAll(".mussel-stroke path").SelectMany(static x => Points(x.GetAttribute("d")!)).ToList();
        Assert.Equal("0.01", PositionScale(cut));
        Assert.InRange(matrix[0], 0.001, 1000);
        Assert.All(points, static x => Assert.InRange(x.X, 0, 1e6));
        Assert.Equal(Number(grid, "x1"), Apply(matrix, points[0]).X, 0.02);
        Assert.Equal(Number(grid, "x2"), Apply(matrix, points[^1]).X, 0.02);
    }

    [Theory]
    [InlineData(ChartOrientation.Vertical)]
    [InlineData(ChartOrientation.Horizontal)]
    public void BarsOfDaysTakeThePixelsOfTheSameBarsOfSeconds(ChartOrientation orientation)
    {
        var days = RenderBars(Samples(20, Day), orientation);
        var seconds = RenderBars(Samples(20, Second), orientation);

        Assert.NotNull(PositionScale(days));
        Assert.Null(PositionScale(seconds));
        AssertSamePixels(seconds, days);
    }

    [Theory]
    [InlineData(ChartMarkerShape.Circle, ChartDownsampling.Auto)]
    [InlineData(ChartMarkerShape.Diamond, ChartDownsampling.Auto)]
    [InlineData(ChartMarkerShape.Circle, ChartDownsampling.None)]
    public void ALineOfDaysTakesThePixelsOfTheSameLineOfSeconds(ChartMarkerShape shape, ChartDownsampling downsampling)
    {
        var days = RenderLine(Samples(20, Day), shape, downsampling);
        var seconds = RenderLine(Samples(20, Second), shape, downsampling);

        Assert.NotNull(PositionScale(days));
        AssertSamePixels(seconds, days);
        Assert.Equal(1 / Matrix(days)[0], InverseX(days), 1e-6 / Matrix(days)[0]);
    }

    [Theory]
    [InlineData(ChartDownsampling.Auto)]
    [InlineData(ChartDownsampling.None)]
    public void StackedSmoothAreasOfDaysTakeThePixelsOfTheSameAreasOfSeconds(ChartDownsampling downsampling)
    {
        var days = RenderAreas(Samples(20, Day), Day * 25, downsampling);
        var seconds = RenderAreas(Samples(20, Second), Second * 25, downsampling);

        Assert.NotNull(PositionScale(days));
        AssertSamePixels(seconds, days);
    }

    [Theory]
    [InlineData(ChartDownsampling.Auto)]
    [InlineData(ChartDownsampling.None)]
    public void AreasThatLoseTheirOldestPointsTakeThePixelsOfTheSameAreasOfSeconds(ChartDownsampling downsampling)
    {
        var hours = RenderLiveAreas(TimeSpan.FromHours(2), downsampling);
        var seconds = RenderLiveAreas(Second, downsampling);

        Assert.Equal("0.1", PositionScale(hours));
        AssertSamePixels(seconds, hours);
    }

    [Fact]
    public void MarkersOfDaysPassThroughThePlotToTheirPixels()
    {
        var cut = Render<MusselChartView>(static parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(static series => Line(series, Samples(20, Day)))
            .AddChildContent<ScatterSeries<Sample>>(static series => series
                .Add(static p => p.Items, Samples(20, Day))
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)));

        var matrix = Matrix(cut);
        var markers = cut.Find(".mussel-markers");
        var offset = Numbers(markers.GetAttribute("transform")!);
        Assert.NotNull(PositionScale(cut));
        Assert.All(markers.QuerySelectorAll("circle"), marker =>
        {
            var (x, y) = Apply(matrix, (Number(marker, "data-x"), Number(marker, "data-y")));
            Assert.Equal(Number(marker, "cx") + offset[0], x, 0.01);
            Assert.Equal(Number(marker, "cy") + offset[1], y, 0.01);
        });
    }

    [Fact]
    public void TimesKeepTheirMillisecondsWhenTheyAreWrittenSmaller()
    {
        var cut = RenderLine([new Sample(Start.AddMilliseconds(250), 1), new Sample(Start.AddDays(100).AddMilliseconds(123), 2), new Sample(Start.AddDays(365).AddMilliseconds(999), 3)]);

        Assert.Equal("0.01", PositionScale(cut));
        Assert.StartsWith("M0.0025,", cut.Find(".mussel-stroke path").GetAttribute("d"), StringComparison.Ordinal);
        Assert.Contains(" 86400.00123,", cut.Find(".mussel-stroke path").GetAttribute("d"), StringComparison.Ordinal);
        Assert.Contains(" 315360.00999,", cut.Find(".mussel-stroke path").GetAttribute("d"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1e-4)]
    [InlineData(1e8)]
    public void ANumberAxisOfAnyWidthTakesThePixelsOfTheSamePointsOneApart(double step)
    {
        var scaled = RenderNumbers(step);
        var plain = RenderNumbers(1);

        Assert.NotNull(PositionScale(scaled));
        Assert.Null(PositionScale(plain));
        Assert.InRange(Matrix(scaled)[0], 0.001, 1000);
        AssertSamePixels(plain, scaled);
    }

    [Fact]
    public void ACategoryAxisAfterAYearOfDaysCountsItsPlaces()
    {
        var cut = RenderLine(Samples(366, Day));

        cut.Render(static parameters => parameters.AddChildContent<LineSeries<CategoryItem>>(static series => series
            .Add(static p => p.Items, [new CategoryItem("A", 1), new CategoryItem("B", 2), new CategoryItem("C", 3)])
            .Add(static p => p.Category, static x => x.Name)
            .Add(static p => p.Y, static x => x.Value)));

        Assert.Null(PositionScale(cut));
        Assert.Equal([0, 1, 2], Points(cut.Find(".mussel-stroke path").GetAttribute("d")!).Select(static x => x.X));
    }

    [Fact]
    public void ATimeWindowBesideItsDataIsWrittenInSeconds()
    {
        var cut = RenderWindow(Samples(100, Day), Start.AddDays(97), Start.AddDays(99));

        Assert.Null(PositionScale(cut));
        Assert.Equal(TimeSpan.FromDays(99).TotalSeconds, Points(cut.FindAll(".mussel-stroke path")[^1].GetAttribute("d")!).Last().X);
    }

    [Fact]
    public void ATimeWindowFarFromTheFirstPointIsWrittenWithinTheNumbersOfTheBrowsers()
    {
        var cut = RenderWindow(Samples(400, Day), Start.AddDays(397), Start.AddDays(399));

        var last = Points(cut.FindAll(".mussel-stroke path")[^1].GetAttribute("d")!).Last();
        Assert.Equal("0.1", PositionScale(cut));
        Assert.InRange(last.X, 0, MostWritten);
        Assert.Equal(Number(cut.Find(".mussel-grid line"), "x2"), Apply(Matrix(cut), last).X, 0.02);
    }

    [Fact]
    public void AnnotationsOfDaysTakeThePixelsOfTheSameAnnotationsOfSeconds()
    {
        var days = RenderAnnotations(Day);
        var seconds = RenderAnnotations(Second);

        Assert.NotNull(PositionScale(days));
        var expected = AnnotationPixels(seconds);
        Assert.Equal(4, expected.Count);
        Assert.All(expected.Zip(AnnotationPixels(days)), static x => Assert.Equal(x.First, x.Second, 0.02));
        Assert.Equal(1, LabelInverse(days) * Matrix(days)[0], 1e-6);
    }

    [Theory]
    [InlineData(0, 365)]
    [InlineData(297, 299)]
    public void ABandWithoutAnEndReachesPastThePlotInNumbersOfTheBrowsers(int first, int last)
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Annotations, [new ChartReferenceBand { Axis = ChartAnnotationAxis.X, StartTime = DateTime.MinValue, EndTime = DateTime.MaxValue }])
            .AddChildContent<DateTimeAxis>(axis => axis.Add(static p => p.Minimum, Start.AddDays(first)).Add(static p => p.Maximum, Start.AddDays(last)))
            .AddChildContent<LineSeries<Sample>>(static series => Line(series, Samples(366, Day))));

        var numbers = BandEnds(cut);
        var matrix = Numbers(cut.Find(".mussel-annotations").GetAttribute("transform")!);
        var grid = cut.Find(".mussel-grid line");
        Assert.All(numbers, static x => Assert.InRange(Math.Abs(x), 0, 2 * MostWritten));
        Assert.True((numbers.Min() * matrix[0]) + matrix[4] < Number(grid, "x1"));
        Assert.True((numbers.Max() * matrix[0]) + matrix[4] > Number(grid, "x2"));
    }

    [Fact]
    public void ALiveChartOfDaysLeavesItsWrittenChunksAlone()
    {
        var buffer = new ChartRingBuffer<Sample>(1000);
        foreach (var item in Samples(300, Day))
        {
            buffer.Push(item);
        }

        var cut = RenderLine(buffer);
        var before = cut.Find(".mussel-stroke path").GetAttribute("d");

        buffer.Push(new Sample(Start.AddDays(300), 1));
        cut.Render();

        Assert.Equal("0.01", PositionScale(cut));
        Assert.Equal(before, cut.Find(".mussel-stroke path").GetAttribute("d"));
        Assert.Equal(259200, Points(cut.FindAll(".mussel-stroke path")[^1].GetAttribute("d")!).Last().X);
    }

    [Fact]
    public async Task ALiveWindowOfDaysDrawsItsLineToTheLeftEdge()
    {
        var buffer = new ChartRingBuffer<Sample>(1000);
        foreach (var item in Samples(800, Day))
        {
            buffer.Push(item);
        }

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<DateTimeAxis>(static axis => axis.Add(static p => p.WindowSize, TimeSpan.FromDays(200)))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, buffer).Add(static p => p.Interpolation, ChartLineInterpolation.Smooth)));

        for (var i = 800; i < 900; i++)
        {
            buffer.Push(new Sample(Start.AddDays(i), 1 + (i % 5)));
            await cut.InvokeAsync(() => cut.Render());
        }

        var matrix = Matrix(cut);
        var paths = cut.FindAll(".mussel-stroke path");
        var points = paths.SelectMany(static x => Points(x.GetAttribute("d")!)).ToList();
        Assert.Equal("0.01", PositionScale(cut));
        Assert.True(Apply(matrix, points[0]).X <= Number(cut.Find(".mussel-grid line"), "x1"));
        Assert.True(Apply(matrix, Points(paths[1].GetAttribute("d")!).First()).X >= Number(cut.Find(".mussel-grid line"), "x1"));
    }

    [Fact]
    public void ATimeWindowWithoutPointsCountsFromItsStart()
    {
        var cut = Render<MusselChartView>(static parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Annotations, [new ChartReferenceLine { Axis = ChartAnnotationAxis.X, Time = Start.AddSeconds(40) }])
            .AddChildContent<DateTimeAxis>(static axis => axis.Add(static p => p.Minimum, Start).Add(static p => p.Maximum, Start.AddSeconds(60)))
            .AddChildContent<LineSeries<Sample>>(static series => Line(series, [])));

        Assert.Null(PositionScale(cut));
        Assert.Equal("40", cut.Find(".mussel-annotation-line").GetAttribute("x1"));
    }

    private static Sample[] Samples(int count, TimeSpan step) => [.. Enumerable.Range(0, count).Select(x => new Sample(Start + (step * x), 1 + ((x * 7) % 5), 1 + (x % 3)))];

    private static ComponentParameterCollectionBuilder<LineSeries<Sample>> Line(ComponentParameterCollectionBuilder<LineSeries<Sample>> series, IReadOnlyList<Sample> items) =>
        series
            .Add(static p => p.Items, items)
            .Add(static p => p.X, static x => x.Time)
            .Add(static p => p.Y, static x => x.Value);

    private IRenderedComponent<MusselChartView> RenderLine(IReadOnlyList<Sample> items, ChartMarkerShape shape = ChartMarkerShape.Circle, ChartDownsampling downsampling = ChartDownsampling.Auto) =>
        Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Downsampling, downsampling)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, items).Add(static p => p.ShowMarkers, ChartVisibilityMode.Always).Add(static p => p.MarkerShape, shape)));

    private IRenderedComponent<MusselChartView> RenderWindow(IReadOnlyList<Sample> items, DateTime minimum, DateTime maximum) =>
        Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<DateTimeAxis>(axis => axis.Add(static p => p.Minimum, minimum).Add(static p => p.Maximum, maximum))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, items)));

    private IRenderedComponent<MusselChartView> RenderBars(IReadOnlyList<Sample> items, ChartOrientation orientation) =>
        Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Orientation, orientation)
            .AddChildContent<DateTimeAxis>(static axis => axis.Add(static p => p.LabelsVisible, false))
            .AddChildContent<BarSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value))
            .AddChildContent<BarSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Other)));

    private IRenderedComponent<MusselChartView> RenderLiveAreas(TimeSpan step, ChartDownsampling downsampling)
    {
        var items = Samples(52, step);
        var buffer = new ChartRingBuffer<Sample>(40);
        foreach (var item in items.Take(40))
        {
            buffer.Push(item);
        }

        var cut = RenderAreas(buffer, step * 45, downsampling);
        foreach (var item in items.Skip(40))
        {
            buffer.Push(item);
            cut.Render();
        }

        return cut;
    }

    private IRenderedComponent<MusselChartView> RenderAreas(IReadOnlyList<Sample> items, TimeSpan window, ChartDownsampling downsampling) =>
        Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Downsampling, downsampling)
            .AddChildContent<DateTimeAxis>(axis => axis.Add(static p => p.WindowSize, window))
            .AddChildContent<AreaSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value).Add(static p => p.StackGroup, "total").Add(static p => p.Interpolation, ChartLineInterpolation.Smooth))
            .AddChildContent<AreaSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Other).Add(static p => p.StackGroup, "total")));

    private IRenderedComponent<MusselChartView> RenderNumbers(double step)
    {
        PointItem[] items = [.. Enumerable.Range(0, 11).Select(x => new PointItem(x * step, 1 + ((x * 7) % 5)))];
        return Render<MusselChartView>(parameters => parameters
            .AddChildContent<NumericXAxis>(static axis => axis.Add(static p => p.LabelsVisible, false))
            .AddChildContent<LineSeries<PointItem>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.XValue, static x => x.X)
                .Add(static p => p.Y, static x => x.Y)
                .Add(static p => p.Interpolation, ChartLineInterpolation.Smooth)));
    }

    private IRenderedComponent<MusselChartView> RenderAnnotations(TimeSpan step)
    {
        ChartAnnotation[] annotations =
        [
            new ChartReferenceLine { Axis = ChartAnnotationAxis.X, Time = Start + (step * 5), Label = "Release" },
            new ChartReferenceBand { Axis = ChartAnnotationAxis.X, StartTime = Start + (step * 8), EndTime = Start + (step * 12) },
            new ChartReferenceLine { Axis = ChartAnnotationAxis.X, Time = Start + (step * 19) }
        ];
        return Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Annotations, annotations)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Samples(20, step))));
    }

    private static void AssertSamePixels(IRenderedComponent<MusselChartView> expected, IRenderedComponent<MusselChartView> actual)
    {
        var pixels = Pixels(expected);
        Assert.NotEmpty(pixels);
        Assert.Equal(pixels.Count, Pixels(actual).Count);
        Assert.All(pixels.Zip(Pixels(actual)), static x =>
        {
            Assert.Equal(x.First.X, x.Second.X, 0.02);
            Assert.Equal(x.First.Y, x.Second.Y, 0.02);
        });
    }

    private static List<(double X, double Y)> Pixels(IRenderedComponent<MusselChartView> cut)
    {
        var matrix = Matrix(cut);
        var result = new List<(double X, double Y)>();
        foreach (var bar in cut.FindAll(".mussel-bars rect"))
        {
            var (x, y) = (Number(bar, "x") + Numbers(bar.ParentElement!.GetAttribute("transform")!)[0], Number(bar, "y"));
            result.Add(Apply(matrix, (x, y)));
            result.Add(Apply(matrix, (x + Number(bar, "width"), y + Number(bar, "height"))));
        }

        foreach (var path in cut.FindAll(".mussel-stroke path, .mussel-fill path, .mussel-point-caps path"))
        {
            result.AddRange(Points(path.GetAttribute("d")!).Select(x => Apply(matrix, x)));
        }

        foreach (var shape in cut.FindAll(".mussel-point-shapes path"))
        {
            var place = shape.GetAttribute("style")!["translate:".Length..].Split(' ').Select(static x => Double.Parse(x[..^2], CultureInfo.InvariantCulture)).ToArray();
            result.Add(Apply(matrix, (place[0], place[1])));
        }

        return result;
    }

    private static List<double> AnnotationPixels(IRenderedComponent<MusselChartView> cut)
    {
        var matrix = Numbers(cut.Find(".mussel-annotations").GetAttribute("transform")!);
        return [.. BandEnds(cut).Concat(cut.FindAll(".mussel-annotation-line").Select(static x => Number(x, "x1"))).Select(x => (x * matrix[0]) + matrix[4])];
    }

    private static double LabelInverse(IRenderedComponent<MusselChartView> cut) =>
        cut.FindAll(".mussel-annotations")
            .Select(static x => x.GetAttribute("style"))
            .Where(static x => x is not null)
            .Select(static x => Double.Parse(x!.Split(':')[1], CultureInfo.InvariantCulture))
            .Single();

    private static double[] BandEnds(IRenderedComponent<MusselChartView> cut)
    {
        var path = cut.Find(".mussel-annotation-band").GetAttribute("d")!;
        return [Double.Parse(path[1..path.IndexOf(',', StringComparison.Ordinal)], CultureInfo.InvariantCulture), Double.Parse(path.Split('H')[1].Split('V')[0], CultureInfo.InvariantCulture)];
    }

    private static string? PositionScale(IRenderedComponent<MusselChartView> cut) => cut.Find("svg.mussel-chart-svg").GetAttribute("data-position-scale");

    private static double InverseX(IRenderedComponent<MusselChartView> cut) =>
        cut.Find(".mussel-plot").GetAttribute("style") is { } style
            ? Double.Parse(style.Split(';').Single(static x => x.StartsWith("--mussel-inverse-x:", StringComparison.Ordinal)).Split(':')[1], CultureInfo.InvariantCulture)
            : 1 / Matrix(cut)[0];

    private static IEnumerable<(double X, double Y)> Points(string path) =>
        path.Split(['M', 'L', 'C', 'Z', ' ', 'h'], StringSplitOptions.RemoveEmptyEntries)
            .Where(static x => x.Contains(',', StringComparison.Ordinal))
            .Select(static x => x.Split(','))
            .Select(static x => (Double.Parse(x[0], CultureInfo.InvariantCulture), Double.Parse(x[1], CultureInfo.InvariantCulture)));

    private static double[] Matrix(IRenderedComponent<MusselChartView> cut) => Numbers(cut.Find(".mussel-plot").GetAttribute("transform")!);

    private static double[] Numbers(string transform) =>
        [.. transform[(transform.IndexOf('(', StringComparison.Ordinal) + 1)..^1].Split(' ').Select(static x => Double.Parse(x, CultureInfo.InvariantCulture))];

    private static (double X, double Y) Apply(double[] m, (double X, double Y) point) => ((m[0] * point.X) + (m[2] * point.Y) + m[4], (m[1] * point.X) + (m[3] * point.Y) + m[5]);

    private static double Number(IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);
}
