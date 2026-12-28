namespace MusselChart;

using AngleSharp.Dom;

public sealed class MusselChartPositionOriginTests : BunitContext
{
    private const double MostPixels = 1.1e6;

    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly DateTime Near = Start.AddDays(400);

    private static readonly DateTime From = Near.AddMinutes(5);

    private static readonly DateTime Until = Near.AddMinutes(10);

    private static readonly Sample[] Recent = [.. Enumerable.Range(0, 91).Select(static x => Item(Near.AddSeconds(x * 10), x))];

    private static readonly Sample[] Long = [.. Enumerable.Range(0, 400).Select(static x => Item(Start.AddDays(x), x)), .. Recent];

    public MusselChartPositionOriginTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(DrawnKind.Line, ChartDownsampling.Auto, ChartOrientation.Vertical)]
    [InlineData(DrawnKind.Line, ChartDownsampling.None, ChartOrientation.Vertical)]
    [InlineData(DrawnKind.Diamonds, ChartDownsampling.Auto, ChartOrientation.Vertical)]
    [InlineData(DrawnKind.Diamonds, ChartDownsampling.None, ChartOrientation.Vertical)]
    [InlineData(DrawnKind.Areas, ChartDownsampling.Auto, ChartOrientation.Vertical)]
    [InlineData(DrawnKind.Areas, ChartDownsampling.None, ChartOrientation.Vertical)]
    [InlineData(DrawnKind.Bars, ChartDownsampling.Auto, ChartOrientation.Vertical)]
    [InlineData(DrawnKind.Bars, ChartDownsampling.Auto, ChartOrientation.Horizontal)]
    [InlineData(DrawnKind.Scatter, ChartDownsampling.Auto, ChartOrientation.Vertical)]
    public void ZoomingFarFromTheFirstPointCountsFromTheWindow(DrawnKind kind, ChartDownsampling downsampling, ChartOrientation orientation)
    {
        var expected = RenderTimes(kind, Recent, From, Until, downsampling, orientation);
        var cut = RenderTimes(kind, Long, Start, Until, downsampling, orientation);
        Assert.Equal(Unix(Start), BaseOf(cut));

        Show(cut, From, Until);

        Assert.Equal(Unix(Near), BaseOf(expected));
        Assert.Equal(Unix(From), BaseOf(cut));
        AssertSamePixels(expected, cut);
        AssertWrittenNearTheWindow(cut);
    }

    [Theory]
    [InlineData(DrawnKind.Line, ChartDownsampling.Auto)]
    [InlineData(DrawnKind.Line, ChartDownsampling.None)]
    [InlineData(DrawnKind.Areas, ChartDownsampling.None)]
    [InlineData(DrawnKind.Bars, ChartDownsampling.Auto)]
    [InlineData(DrawnKind.Scatter, ChartDownsampling.Auto)]
    public void AChartDrawnFarFromTheFirstPointCountsFromTheWindow(DrawnKind kind, ChartDownsampling downsampling)
    {
        var expected = RenderTimes(kind, Recent, From, Until, downsampling);
        var cut = RenderTimes(kind, Long, From, Until, downsampling);

        Assert.Equal(Unix(From), BaseOf(cut));
        AssertSamePixels(expected, cut);
        AssertWrittenNearTheWindow(cut);
    }

    [Theory]
    [InlineData(DrawnKind.Line, ChartDownsampling.Auto)]
    [InlineData(DrawnKind.Line, ChartDownsampling.None)]
    [InlineData(DrawnKind.Areas, ChartDownsampling.Auto)]
    [InlineData(DrawnKind.Bars, ChartDownsampling.Auto)]
    [InlineData(DrawnKind.Scatter, ChartDownsampling.Auto)]
    public void ZoomingBackKeepsTheOriginAndDrawsTheWholeLine(DrawnKind kind, ChartDownsampling downsampling)
    {
        var expected = RenderTimes(kind, Long, Start, Until, downsampling);
        var cut = RenderTimes(kind, Long, Start, Until, downsampling);

        Show(cut, From, Until);
        Show(cut, Start, Until);

        Assert.Equal(Unix(From), BaseOf(cut));
        AssertSamePixels(expected, cut);
    }

    [Theory]
    [InlineData(DrawnKind.Line, ChartDownsampling.Auto, ChartOrientation.Vertical)]
    [InlineData(DrawnKind.Line, ChartDownsampling.None, ChartOrientation.Vertical)]
    [InlineData(DrawnKind.Diamonds, ChartDownsampling.Auto, ChartOrientation.Vertical)]
    [InlineData(DrawnKind.Diamonds, ChartDownsampling.None, ChartOrientation.Vertical)]
    [InlineData(DrawnKind.Areas, ChartDownsampling.Auto, ChartOrientation.Vertical)]
    [InlineData(DrawnKind.Areas, ChartDownsampling.None, ChartOrientation.Vertical)]
    [InlineData(DrawnKind.Bars, ChartDownsampling.Auto, ChartOrientation.Vertical)]
    [InlineData(DrawnKind.Bars, ChartDownsampling.Auto, ChartOrientation.Horizontal)]
    [InlineData(DrawnKind.Scatter, ChartDownsampling.Auto, ChartOrientation.Vertical)]
    public void AWindowOfTheSameWidthThatMovesFarCountsFromItsNewPlace(DrawnKind kind, ChartDownsampling downsampling, ChartOrientation orientation)
    {
        var expected = RenderTimes(kind, Recent, From, Until, downsampling, orientation);
        var cut = RenderTimes(kind, Long, Start, Start.AddMinutes(5), downsampling, orientation);
        Assert.Equal(Unix(Start), BaseOf(cut));

        Show(cut, From, Until);

        Assert.Equal(Unix(From), BaseOf(cut));
        AssertSamePixels(expected, cut);
        AssertWrittenNearTheWindow(cut);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AWindowSeenBeforeTheOriginMovedIsDrawnFromTheNewOrigin(bool wider)
    {
        var first = Recent.Select(static x => x with { Time = Start + (x.Time - Near) }).ToArray();
        var expected = RenderTimes(DrawnKind.Line, first, Start.AddMinutes(1), Start.AddMinutes(6));
        var cut = RenderTimes(DrawnKind.Line, [.. first, .. Long.Skip(1)], Start.AddMinutes(1), Start.AddMinutes(6));
        if (wider)
        {
            Show(cut, Start.AddMinutes(1), Start.AddMinutes(12));
        }

        Show(cut, From, Until);
        Show(cut, Start.AddMinutes(1), Start.AddMinutes(6));

        Assert.Equal(Unix(Start.AddMinutes(1)), BaseOf(cut));
        AssertSamePixels(expected, cut);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(93 * 7)]
    public void PointsBesideAShortWindowAreWrittenWithinTheNumbersOfTheBrowsers(int day)
    {
        Sample[] items = [.. Enumerable.Range(0, 100).Select(static x => Item(Start.AddDays(x * 7), x))];

        var cut = RenderTimes(DrawnKind.Line, items, Start.AddDays(day).AddMinutes(-2), Start.AddDays(day).AddMinutes(2), ChartDownsampling.None);

        Assert.All(Written(cut), static x => Assert.InRange(Math.Abs(x.Point.X), 0, 1.6e7));
    }

    [Fact]
    public void TheOriginOfAWindowOfSecondsIsAWholeSecond()
    {
        var cut = RenderTimes(DrawnKind.Line, Long, From.AddMilliseconds(500), Until);

        Assert.Equal(Unix(From), BaseOf(cut));
    }

    [Theory]
    [InlineData(ChartDownsampling.Auto)]
    [InlineData(ChartDownsampling.None)]
    public void ZoomingBackToADayDrawsItFromTheNewOrigin(ChartDownsampling downsampling)
    {
        var expected = RenderTimes(DrawnKind.Line, Long, Until.AddDays(-2), Until, downsampling);
        var cut = RenderTimes(DrawnKind.Line, Long, Until.AddDays(-2), Until, downsampling);
        Assert.Equal(Unix(Start), BaseOf(cut));

        Show(cut, From, Until);
        Show(cut, Until.AddDays(-2), Until);

        Assert.Equal(Unix(From), BaseOf(cut));
        AssertSamePixels(expected, cut);
    }

    [Fact]
    public void AZoomWithinAMillionPixelsKeepsTheFirstPointAsTheOrigin()
    {
        var cut = RenderTimes(DrawnKind.Line, Long, Start, Until);

        Show(cut, Until.AddDays(-1), Until);

        Assert.Equal(Unix(Start), BaseOf(cut));
    }

    [Fact]
    public void AWindowThatMovesFarFromItsOriginCountsFromItsNewPlace()
    {
        var cut = RenderTimes(DrawnKind.Line, Long, From, Until);

        Show(cut, From.AddMinutes(1), Until.AddMinutes(1));
        Assert.Equal(Unix(From), BaseOf(cut));

        Show(cut, Start, Start.AddMinutes(5));
        Assert.Equal(Unix(Start), BaseOf(cut));
    }

    [Fact]
    public void TheOriginStaysWhenTheSeriesIsReadAgain()
    {
        var expected = RenderTimes(DrawnKind.Line, Recent, From, Until);
        var cut = RenderTimes(DrawnKind.Line, Long, From, Until);

        SetItems(cut, [.. Long.Skip(1)]);

        Assert.Equal(Unix(From), BaseOf(cut));
        AssertSamePixels(expected, cut);
        AssertWrittenNearTheWindow(cut);
    }

    [Theory]
    [InlineData(ChartDownsampling.Auto)]
    [InlineData(ChartDownsampling.None)]
    public void PointsThatArriveAfterTheZoomJoinTheLine(ChartDownsampling downsampling)
    {
        var buffer = Buffer(Long.Take(480));
        var near = Buffer(Recent.Take(80));
        var expected = RenderTimes(DrawnKind.Line, near, From, Until.AddMinutes(5), downsampling);
        var cut = RenderTimes(DrawnKind.Line, buffer, Start, Until, downsampling);
        Show(cut, From, Until.AddMinutes(5));

        foreach (var item in Recent.Skip(80))
        {
            buffer.Push(item);
            near.Push(item);
        }

        cut.Render();
        expected.Render();

        Assert.Equal(Unix(From), BaseOf(cut));
        AssertSamePixels(expected, cut);
    }

    [Theory]
    [InlineData(ChartDownsampling.Auto)]
    [InlineData(ChartDownsampling.None)]
    public void AWindowOfMillisecondsCountsFromTheFractionOfItsSecond(ChartDownsampling downsampling)
    {
        var from = Near.AddMilliseconds(600);
        Sample[] near = [.. Enumerable.Range(0, 21).Select(x => Item(from.AddTicks((x - 5) * 500), x))];
        Sample[] items = [Item(Start, 1), Item(Start.AddDays(1), 2), .. near];
        var expected = RenderTimes(DrawnKind.Line, near, from, from.AddTicks(5000), downsampling);
        var cut = RenderTimes(DrawnKind.Line, items, from, from.AddTicks(5000), downsampling);

        Assert.Equal(Unix(Near) + 0.6, BaseOf(cut), 1e-6);
        AssertSamePixels(expected, cut);
        AssertWrittenNearTheWindow(cut);
    }

    [Fact]
    public void TheLineAndTheBarsStayAtTheSamePlacesWhileTheWindowMovesFarAndBack()
    {
        Sample[] items = [.. Enumerable.Range(0, 800).Select(static x => Item(Start.AddSeconds(x < 400 ? 0 : 50_000).AddTicks((x % 400) * 25_000L), x))];
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Downsampling, ChartDownsampling.None)
            .AddChildContent<DateTimeAxis>(static axis => axis.Add(static p => p.Minimum, Start).Add(static p => p.Maximum, Start.AddSeconds(1)))
            .AddChildContent<LineSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value).Add(static p => p.ShowMarkers, ChartVisibilityMode.Always))
            .AddChildContent<BarSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value)));

        foreach (var second in new[] { 50_000, 0, 50_000, 0 })
        {
            cut.FindComponent<DateTimeAxis>().Render(parameters => parameters.Add(static p => p.Minimum, Start.AddSeconds(second)).Add(static p => p.Maximum, Start.AddSeconds(second + 1)));

            var bars = cut.FindAll(".mussel-bars rect").Select(static x => Number(x, "x")).ToHashSet();
            var line = Points(String.Join(' ', cut.FindAll(".mussel-stroke path").Select(static x => x.GetAttribute("d")))).Select(static x => x.X).ToHashSet();
            Assert.True(bars.Count >= 400, $"{bars.Count}");
            Assert.Subset(line, bars);
        }
    }

    [Fact]
    public void PointsPushedOutOfTheBufferKeepTheirPlacesInTheLineWhenTheOriginMoves()
    {
        static Sample At(int index) => Item(Start.AddSeconds(index < 10 ? index : 50_000).AddMilliseconds(index < 10 ? 0 : index * 10), index);
        var buffer = new ChartRingBuffer<Sample>(64);
        foreach (var index in Enumerable.Range(0, 60))
        {
            buffer.Push(At(index));
        }

        var cut = RenderTimes(DrawnKind.Line, buffer, Start.AddSeconds(20), Start.AddSeconds(50_001), ChartDownsampling.None);
        foreach (var index in Enumerable.Range(60, 10))
        {
            buffer.Push(At(index));
        }

        cut.Render();
        Show(cut, Start.AddSeconds(50_000), Start.AddSeconds(50_001));

        var places = Points(String.Join(' ', cut.FindAll(".mussel-stroke path").Select(static x => x.GetAttribute("d")))).Select(static x => x.X).ToList();
        Assert.Equal(places.Order(), places);
        Assert.True(places.Distinct().Count() == 70, $"{places.Distinct().Count()}");
    }

    [Fact]
    public void AnnotationsFollowTheOriginOfTheWindow()
    {
        ChartAnnotation[] annotations =
        [
            new ChartReferenceLine { Axis = ChartAnnotationAxis.X, Time = From.AddMinutes(1), Label = "Release" },
            new ChartReferenceBand { Axis = ChartAnnotationAxis.X, StartTime = From.AddMinutes(2), EndTime = From.AddMinutes(3) }
        ];
        var cut = RenderTimes(DrawnKind.Line, Long, Start, Until);

        cut.Render(parameters => parameters.Add(static p => p.Annotations, annotations));
        Show(cut, From, Until);

        var grid = cut.Find(".mussel-grid line");
        var (left, right) = (Number(grid, "x1"), Number(grid, "x2"));
        var matrix = Numbers(cut.Find(".mussel-annotations").GetAttribute("transform")!);
        var path = cut.Find(".mussel-annotation-band").GetAttribute("d")!;
        double[] places =
        [
            Number(cut.Find(".mussel-annotation-line"), "x1"),
            Double.Parse(path[1..path.IndexOf(',', StringComparison.Ordinal)], CultureInfo.InvariantCulture),
            Double.Parse(path.Split('H')[1].Split('V')[0], CultureInfo.InvariantCulture)
        ];
        Assert.Equal([1, 2, 3], places.Select(x => Math.Round(((x * matrix[0]) + matrix[4] - left) / (right - left) * 5, 3)));
        Assert.All(places, x => Assert.InRange(Math.Abs(x * matrix[0]), 0, 1000));
    }

    [Theory]
    [InlineData(ChartDownsampling.Auto)]
    [InlineData(ChartDownsampling.None)]
    public void ANumberAxisFarFromTheFirstPointCountsFromItsMinimum(ChartDownsampling downsampling)
    {
        PointItem[] near = [.. Enumerable.Range(0, 21).Select(static x => new PointItem(5e7 + (x * 10), 1 + (x % 5)))];
        PointItem[] items = [new(0, 1), new(1e7, 2), .. near];
        var expected = RenderNumbers(near, 5e7 + 50, 5e7 + 150, downsampling);
        var cut = RenderNumbers(items, 0, 6e7, downsampling);
        Assert.Equal(0, BaseOf(cut));

        cut.FindComponent<NumericXAxis>().Render(static parameters => parameters.Add(static p => p.Minimum, 5e7 + 50).Add(static p => p.Maximum, 5e7 + 150));

        Assert.Equal(5e7 + 50, BaseOf(cut));
        AssertSamePixels(expected, cut);
        AssertWrittenNearTheWindow(cut);
    }

    [Fact]
    public void AnotherKindOfAxisForgetsTheOrigin()
    {
        var cut = RenderTimes(DrawnKind.Line, Long, From, Until);

        cut.Render(static parameters => parameters.AddChildContent<LineSeries<PointItem>>(static series => series
            .Add(static p => p.Items, [new PointItem(3e7, 1), new PointItem(4e7, 2), new PointItem(5e7, 3)])
            .Add(static p => p.XValue, static x => x.X)
            .Add(static p => p.Y, static x => x.Y)));

        Assert.Equal(3e7, BaseOf(cut));
        Assert.Equal(0, Points(cut.Find(".mussel-stroke path").GetAttribute("d")!).First().X);
    }

    [Fact]
    public void AChartWithoutPointsForgetsTheOrigin()
    {
        var cut = RenderTimes(DrawnKind.Line, Long, From, Until);

        SetItems(cut, []);
        Show(cut, Start.AddDays(1), Until);
        SetItems(cut, Long);

        Assert.Equal(Unix(Start), BaseOf(cut));
    }

    [Fact]
    public void AWindowOfYearsWithoutPointsCountsFromItsStart()
    {
        var cut = RenderTimes(DrawnKind.Line, [], Start, Start.AddYears(20));

        Assert.Equal(Unix(Start), BaseOf(cut));
    }

    private static Sample Item(DateTime time, int index) => new(time, 1 + (index % 9), 1 + (index % 3));

    private static ChartRingBuffer<Sample> Buffer(IEnumerable<Sample> items)
    {
        var buffer = new ChartRingBuffer<Sample>(1000);
        foreach (var item in items)
        {
            buffer.Push(item);
        }

        return buffer;
    }

    private static double Unix(DateTime time) => (time - DateTime.UnixEpoch).TotalSeconds;

    private IRenderedComponent<MusselChartView> RenderTimes(DrawnKind kind, IReadOnlyList<Sample> items, DateTime minimum, DateTime maximum, ChartDownsampling downsampling = ChartDownsampling.Auto, ChartOrientation orientation = ChartOrientation.Vertical) =>
        Render<MusselChartView>(parameters => Times(parameters, kind, items, minimum, maximum, downsampling, orientation));

    private static void Show(IRenderedComponent<MusselChartView> cut, DateTime minimum, DateTime maximum) =>
        cut.FindComponent<DateTimeAxis>().Render(parameters => parameters.Add(static p => p.Minimum, minimum).Add(static p => p.Maximum, maximum));

    private static void SetItems(IRenderedComponent<MusselChartView> cut, IReadOnlyList<Sample> items) =>
        cut.FindComponent<LineSeries<Sample>>().Render(parameters => parameters.Add(static p => p.Items, items));

    private static void Times(ComponentParameterCollectionBuilder<MusselChartView> parameters, DrawnKind kind, IReadOnlyList<Sample> items, DateTime minimum, DateTime maximum, ChartDownsampling downsampling, ChartOrientation orientation)
    {
        parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Downsampling, downsampling)
            .Add(static p => p.Orientation, orientation)
            .AddChildContent<DateTimeAxis>(axis => axis.Add(static p => p.Minimum, minimum).Add(static p => p.Maximum, maximum).Add(static p => p.LabelsVisible, false))
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.Minimum, 0).Add(static p => p.Maximum, 20));
        switch (kind)
        {
            case DrawnKind.Line:
            case DrawnKind.Diamonds:
                parameters.AddChildContent<LineSeries<Sample>>(series => series
                    .Add(static p => p.Items, items)
                    .Add(static p => p.X, static x => x.Time)
                    .Add(static p => p.Y, static x => x.Value)
                    .Add(static p => p.ShowMarkers, ChartVisibilityMode.Always)
                    .Add(static p => p.MarkerShape, kind == DrawnKind.Line ? ChartMarkerShape.Circle : ChartMarkerShape.Diamond));
                break;
            case DrawnKind.Areas:
                parameters
                    .AddChildContent<AreaSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value).Add(static p => p.StackGroup, "total").Add(static p => p.Interpolation, ChartLineInterpolation.Smooth))
                    .AddChildContent<AreaSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Other).Add(static p => p.StackGroup, "total"));
                break;
            case DrawnKind.Bars:
                parameters.AddChildContent<BarSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value));
                break;
            default:
                parameters.AddChildContent<ScatterSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value));
                break;
        }
    }

    private IRenderedComponent<MusselChartView> RenderNumbers(PointItem[] items, double minimum, double maximum, ChartDownsampling downsampling) =>
        Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Downsampling, downsampling)
            .AddChildContent<NumericXAxis>(axis => axis.Add(static p => p.Minimum, minimum).Add(static p => p.Maximum, maximum).Add(static p => p.LabelsVisible, false))
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.Minimum, 0).Add(static p => p.Maximum, 10))
            .AddChildContent<LineSeries<PointItem>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.XValue, static x => x.X)
                .Add(static p => p.Y, static x => x.Y)));

    private static void AssertSamePixels(IRenderedComponent<MusselChartView> expected, IRenderedComponent<MusselChartView> actual)
    {
        var pixels = InsidePixels(expected);
        var drawn = InsidePixels(actual);
        Assert.True(pixels.Count >= 2);
        Assert.All(pixels, x => Assert.Contains(drawn, y => IsNear(x, y)));
        Assert.All(drawn, x => Assert.Contains(pixels, y => IsNear(x, y)));
    }

    private static bool IsNear((string Part, double X, double Y) one, (string Part, double X, double Y) other) =>
        String.Equals(one.Part, other.Part, StringComparison.Ordinal) && (Math.Abs(one.X - other.X) < 0.05) && (Math.Abs(one.Y - other.Y) < 0.05);

    private static void AssertWrittenNearTheWindow(IRenderedComponent<MusselChartView> cut)
    {
        var matrix = Matrix(cut);
        var horizontal = matrix[0] == 0;
        Assert.InRange(Math.Abs(horizontal ? matrix[5] : matrix[4]), 0, MostPixels);
        Assert.All(WrittenInside(cut), x => Assert.InRange(Math.Abs(x.Point.X * (horizontal ? matrix[1] : matrix[0])), 0, 1000));
    }

    private static List<(string Part, double X, double Y)> InsidePixels(IRenderedComponent<MusselChartView> cut)
    {
        var matrix = Matrix(cut);
        return [.. WrittenInside(cut).Select(x => (x.Part, Apply(matrix, x.Point).X, Apply(matrix, x.Point).Y)).Distinct()];
    }

    private static List<(string Part, (double X, double Y) Point)> WrittenInside(IRenderedComponent<MusselChartView> cut)
    {
        var matrix = Matrix(cut);
        var clip = cut.Find("clipPath rect");
        var (left, top) = (Number(clip, "x"), Number(clip, "y"));
        var (right, bottom) = (left + Number(clip, "width"), top + Number(clip, "height"));
        return [.. Written(cut).Where(x => Apply(matrix, x.Point) is var (px, py) && (px > left - 1) && (px < right + 1) && (py > top - 1) && (py < bottom + 1))];
    }

    private static List<(string Part, (double X, double Y) Point)> Written(IRenderedComponent<MusselChartView> cut)
    {
        var result = new List<(string Part, (double X, double Y) Point)>();
        foreach (var bar in cut.FindAll(".mussel-bars rect"))
        {
            var (x, y) = (Number(bar, "x") + Numbers(bar.ParentElement!.GetAttribute("transform")!)[0], Number(bar, "y"));
            result.Add(("bar", (x, y)));
            result.Add(("bar", (x + Number(bar, "width"), y + Number(bar, "height"))));
        }

        foreach (var path in cut.FindAll(".mussel-stroke path, .mussel-fill path, .mussel-point-caps path"))
        {
            result.AddRange(Points(path.GetAttribute("d")!).Select(x => (path.ParentElement!.ClassName!, x)));
        }

        foreach (var shape in cut.FindAll(".mussel-point-shapes path"))
        {
            var place = shape.GetAttribute("style")!["translate:".Length..].Split(' ').Select(static x => Double.Parse(x[..^2], CultureInfo.InvariantCulture)).ToArray();
            result.Add(("shape", (place[0], place[1])));
        }

        result.AddRange(cut.FindAll(".mussel-markers circle").Select(static x => ("marker", (Number(x, "data-x"), Number(x, "data-y")))));
        return result;
    }

    private static double BaseOf(IRenderedComponent<MusselChartView> cut) => Number(cut.Find("svg.mussel-chart-svg"), "data-base");

    private static IEnumerable<(double X, double Y)> Points(string path) =>
        path.Split(['M', 'L', 'C', 'Z', ' ', 'h'], StringSplitOptions.RemoveEmptyEntries)
            .Where(static x => x.Contains(',', StringComparison.Ordinal))
            .Select(static x => x.Split(','))
            .Select(static x => (Double.Parse(x[0], CultureInfo.InvariantCulture), Double.Parse(x[1], CultureInfo.InvariantCulture)));

    private static double[] Matrix(IRenderedComponent<MusselChartView> cut) => cut.FindAll(".mussel-plot") is [var plot, ..] ? Numbers(plot.GetAttribute("transform")!) : [];

    private static double[] Numbers(string transform) =>
        [.. transform[(transform.IndexOf('(', StringComparison.Ordinal) + 1)..^1].Split(' ').Select(static x => Double.Parse(x, CultureInfo.InvariantCulture))];

    private static (double X, double Y) Apply(double[] m, (double X, double Y) point) => ((m[0] * point.X) + (m[2] * point.Y) + m[4], (m[1] * point.X) + (m[3] * point.Y) + m[5]);

    private static double Number(IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);

    public enum DrawnKind
    {
        Line,
        Diamonds,
        Areas,
        Bars,
        Scatter
    }
}
