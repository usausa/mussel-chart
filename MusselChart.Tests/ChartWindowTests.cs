namespace MusselChart;

using System.Globalization;

using AngleSharp.Dom;

public sealed class ChartWindowTests : BunitContext
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public ChartWindowTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(0, 100)]
    [InlineData(10_000, 10_100)]
    [InlineData(19_900, 20_000)]
    public void OnlyTheChunksAroundTheWindowAreDrawn(int from, int to)
    {
        var cut = RenderLine(Dense(20_000), Window(from, to), ChartDownsampling.None);

        var xs = Xs(cut.FindAll(".mussel-stroke path"));
        Assert.InRange(xs.Min(), Math.Max(from - 70, 0), Math.Max(from - 1, 0));
        Assert.InRange(xs.Max(), Math.Min(to + 1, 19_999), to + 70);
    }

    [Fact]
    public void TheDrawnChunksFollowTheWindow()
    {
        var cut = RenderLine(Dense(20_000), Window(10_000, 10_100), ChartDownsampling.None);
        var axis = cut.FindComponent<DateTimeAxis>();

        axis.Render(Window(15_000, 15_100));
        var moved = Xs(cut.FindAll(".mussel-stroke path"));
        axis.Render(Unbounded);
        var whole = Xs(cut.FindAll(".mussel-stroke path"));

        Assert.InRange(moved.Min(), 14_930, 14_999);
        Assert.InRange(moved.Max(), 15_101, 15_170);
        Assert.Equal(0, whole.Min());
        Assert.Equal(19_999, whole.Max());
    }

    [Fact]
    public void AreasAndMarkersAreDrawnOnlyAroundTheWindow()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Downsampling, ChartDownsampling.None)
            .AddChildContent(Window(10_000, 10_100))
            .AddChildContent<AreaSeries<Sample>>(series => series
                .Add(static p => p.Items, Dense(20_000))
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.ShowMarkers, ChartVisibilityMode.Always)));

        var lines = cut.FindAll(".mussel-stroke path");
        Assert.InRange(lines.Count, 4, 8);
        Assert.Equal(lines.Count, cut.FindAll(".mussel-fill path").Count);
        Assert.Equal(lines.Count, cut.FindAll(".mussel-point-caps path").Count);
    }

    [Fact]
    public void OnlyTheBarsAroundTheWindowAreDrawn()
    {
        var items = Enumerable.Range(0, 1_000).Select(static i => new Sample(Start.AddSeconds(i), (i % 10) + 1)).ToArray();

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent(Window(500, 520))
            .AddChildContent<BarSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)));

        var xs = cut.FindAll(".mussel-bars rect").Select(static x => Double.Parse(x.GetAttribute("x")!, CultureInfo.InvariantCulture)).ToList();
        Assert.Contains(499d, xs);
        Assert.Contains(521d, xs);
        Assert.InRange(xs.Min(), 490, 499);
        Assert.InRange(xs.Max(), 521, 530);
    }

    [Fact]
    public void OnlyTheBubblesAroundTheWindowAreDrawnLargerFirst()
    {
        var items = Enumerable.Range(0, 100).Select(static i => new PointItem(i, 5, (i * 37) % 100)).ToArray();

        var cut = Render<MusselChartView>(parameters => parameters
            .AddChildContent<NumericXAxis>(static axis => axis.Add(static p => p.Minimum, 40).Add(static p => p.Maximum, 60))
            .AddChildContent<BubbleSeries<PointItem>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.XValue, static x => x.X)
                .Add(static p => p.Y, static x => x.Y)
                .Add(static p => p.Size, static x => x.Size)));

        var markers = cut.FindAll(".mussel-markers circle");
        var xs = markers.Select(static x => Double.Parse(x.GetAttribute("data-x")!, CultureInfo.InvariantCulture)).ToList();
        var radii = markers.Select(static x => Double.Parse(x.GetAttribute("r")!, CultureInfo.InvariantCulture)).ToList();
        Assert.InRange(xs.Min(), 35, 40);
        Assert.InRange(xs.Max(), 60, 65);
        Assert.Equal(radii.OrderByDescending(static x => x), radii);
        Assert.True(radii[0] > radii[^1]);
    }

    [Fact]
    public void LegendValuesComeFromThePointsInTheWindow()
    {
        var items = Dense(20_000);

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.LegendVisible, true)
            .Add(static p => p.LegendMode, ChartLegendMode.Table)
            .Add(static p => p.LegendValues, ChartLegendValues.Last | ChartLegendValues.Min | ChartLegendValues.Max | ChartLegendValues.Mean)
            .AddChildContent(Window(5_000, 6_000))
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.Title, "Value")
                .Add(static p => p.ValueFormat, "{0:N2}")));

        var shown = items.Skip(5_000).Take(1_001).Select(static x => x.Value).ToArray();
        string[] expected = [Format(shown[^1]), Format(shown.Min()), Format(shown.Max()), Format(shown.Average())];
        Assert.Equal(expected, cut.FindAll(".mussel-legend-table tbody td").Skip(1).Select(static x => x.TextContent.Trim()));
    }

    [Fact]
    public void ZoomingBackDrawsTheSameLineAsBefore()
    {
        var cut = RenderLine(Dense(20_000), null, ChartDownsampling.Auto);
        var whole = Paths(cut);
        var axis = cut.FindComponent<DateTimeAxis>();

        axis.Render(Window(5_000, 6_000));
        var zoomed = Paths(cut);
        axis.Render(Unbounded);

        Assert.NotEqual(whole, zoomed);
        Assert.Equal(whole, Paths(cut));
    }

    [Fact]
    public void ZoomingBackDrawsTheSameStackAsBefore()
    {
        var items = Dense(20_000).Select(static x => x with { Other = Math.Abs(x.Value) / 2 }).ToArray();
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<DateTimeAxis>()
            .AddChildContent<AreaSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => Math.Abs(x.Value))
                .Add(static p => p.StackGroup, "total"))
            .AddChildContent<AreaSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Other)
                .Add(static p => p.StackGroup, "total")));
        var whole = Paths(cut);
        var axis = cut.FindComponent<DateTimeAxis>();

        axis.Render(Window(5_000, 6_000));
        axis.Render(Unbounded);

        Assert.Equal(whole, Paths(cut));
    }

    [Fact]
    public void ZoomingBackAfterNewPointsDrawsTheNewLine()
    {
        var items = Dense(20_000);
        var buffer = new ChartRingBuffer<Sample>(30_000);
        foreach (var item in items.Take(16_000))
        {
            buffer.Push(item);
        }

        var cut = RenderLine(buffer, null, ChartDownsampling.Auto);
        var axis = cut.FindComponent<DateTimeAxis>();
        axis.Render(Window(5_000, 6_000));
        foreach (var item in items.Skip(16_000))
        {
            buffer.Push(item);
        }

        cut.Render();
        axis.Render(Unbounded);

        Assert.Equal(Paths(RenderLine(items, null, ChartDownsampling.Auto)), Paths(cut));
    }

    [Fact]
    public void ALineStreamedAfterZoomingBackKeepsItsLastBucketOpen()
    {
        var items = Dense(20_000);
        var buffer = new ChartRingBuffer<Sample>(30_000);
        foreach (var item in items.Take(16_001))
        {
            buffer.Push(item);
        }

        var cut = RenderLine(buffer, null, ChartDownsampling.Auto);
        var axis = cut.FindComponent<DateTimeAxis>();
        axis.Render(Window(5_000, 6_000));
        axis.Render(Unbounded);
        foreach (var item in items.Skip(16_001).Take(3))
        {
            buffer.Push(item);
        }

        cut.Render();

        Assert.Equal(Paths(RenderLine(items.Take(16_004).ToArray(), null, ChartDownsampling.Auto)), Paths(cut));
    }

    [Fact]
    public void ZoomingThroughManyWindowsDrawsEachAsAFreshChart()
    {
        var items = Dense(20_000);
        var cut = RenderLine(items, null, ChartDownsampling.Auto);
        var axis = cut.FindComponent<DateTimeAxis>();
        (int From, int To)[] windows = [(0, 20_000), (1_000, 9_000), (2_000, 4_000), (3_000, 3_500), (12_000, 19_000), (0, 20_000), (1_000, 9_000), (3_000, 3_500)];

        foreach (var (from, to) in windows)
        {
            axis.Render(Window(from, to));

            Assert.Equal(Paths(RenderLine(items, Window(from, to), ChartDownsampling.Auto)), Paths(cut));
        }
    }

    [Fact]
    public async Task ResizingBackDrawsTheSameLineAsBefore()
    {
        var cut = RenderLine(Dense(20_000), null, ChartDownsampling.Auto);
        var before = Paths(cut);

        await cut.InvokeAsync(() => cut.Instance.OnResize(2_560));
        var wide = Paths(cut);
        await cut.InvokeAsync(() => cut.Instance.OnResize(640));

        Assert.NotEqual(before, wide);
        Assert.Equal(before, Paths(cut));
    }

    [Fact]
    public async Task DroppingPointsWhileZoomingBackDrawsAsDroppingThemBefore()
    {
        var items = Dense(20_100);
        var together = new ChartRingBuffer<Sample>(20_000);
        var apart = new ChartRingBuffer<Sample>(20_000);
        foreach (var item in items.Take(20_000))
        {
            together.Push(item);
            apart.Push(item);
        }

        var one = RenderLine(together, null, ChartDownsampling.Auto);
        var oneAxis = one.FindComponent<DateTimeAxis>();
        oneAxis.Render(Window(5_000, 6_000));
        await one.InvokeAsync(() =>
        {
            foreach (var item in items.Skip(20_000))
            {
                together.Push(item);
            }

            oneAxis.Render(Unbounded);
        });

        var two = RenderLine(apart, null, ChartDownsampling.Auto);
        var twoAxis = two.FindComponent<DateTimeAxis>();
        twoAxis.Render(Window(5_000, 6_000));
        await two.InvokeAsync(() =>
        {
            foreach (var item in items.Skip(20_000))
            {
                apart.Push(item);
            }
        });

        two.Render();
        twoAxis.Render(Unbounded);

        Assert.Equal(Paths(two), Paths(one));
    }

    private static Action<ComponentParameterCollectionBuilder<DateTimeAxis>> Window(int from, int to) =>
        axis => axis.Add(static p => p.Minimum, Start.AddSeconds(from)).Add(static p => p.Maximum, Start.AddSeconds(to));

    private static void Unbounded(ComponentParameterCollectionBuilder<DateTimeAxis> axis) =>
        axis.Add(static p => p.Minimum, null).Add(static p => p.Maximum, null);

    private static Sample[] Dense(int count) =>
        Enumerable.Range(0, count)
            .Select(static i => new Sample(Start.AddSeconds(i), (Math.Sin(i / 50d) * 10) + (((i * 7_919) % 101) / 10d)))
            .ToArray();

    private static string Format(double value) => value.ToString("N2", CultureInfo.CurrentCulture);

    private static string[] Paths(IRenderedComponent<MusselChartView> cut) =>
        cut.FindAll(".mussel-fill path, .mussel-stroke path").Select(static x => x.GetAttribute("d") ?? string.Empty).ToArray();

    private static List<double> Xs(IEnumerable<IElement> paths)
    {
        var xs = new List<double>();
        foreach (var path in paths)
        {
            foreach (var text in (path.GetAttribute("d") ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                xs.Add(Double.Parse(text.TrimStart('M').Split(',')[0], CultureInfo.InvariantCulture));
            }
        }

        return xs;
    }

    private IRenderedComponent<MusselChartView> RenderLine(IReadOnlyList<Sample> items, Action<ComponentParameterCollectionBuilder<DateTimeAxis>>? axis, ChartDownsampling downsampling) =>
        Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Downsampling, downsampling)
            .AddChildContent<DateTimeAxis>(builder => axis?.Invoke(builder))
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)));
}
