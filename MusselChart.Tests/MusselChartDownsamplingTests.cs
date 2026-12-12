namespace MusselChart;

using System.Globalization;

using AngleSharp.Dom;

public sealed class MusselChartDownsamplingTests : BunitContext
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public MusselChartDownsamplingTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void ADenseLineKeepsFewPointsAndItsPeaks()
    {
        var cut = RenderLine(Dense(20_000, 12_345));

        var points = Points(cut, ".mussel-stroke path");
        Assert.InRange(points.Count, 1_000, 8 * 640);
        Assert.Contains(points, static x => x.X.Equals(12_345));
        Assert.Contains(points, static x => x.X.Equals(1));
        Assert.Equal(0, points[0].X);
        Assert.Equal(19_999, points[^1].X);
    }

    [Fact]
    public void EachBucketOfTimeKeepsItsFirstLowestHighestAndLastPoints()
    {
        var items = Dense(20_000, 12_345);

        var cut = RenderLine(items);

        var kept = Points(cut, ".mussel-stroke path").Select(static x => (int)x.X).ToHashSet();
        Assert.True(Reference(items, 28).SetEquals(kept));
    }

    [Fact]
    public void NoneDrawsEveryPoint()
    {
        var cut = RenderLine(Dense(5_000, 100), chart: static parameters => parameters.Add(static p => p.Downsampling, ChartDownsampling.None));

        Assert.Equal(5_000, Points(cut, ".mussel-stroke path").Count);
    }

    [Fact]
    public void TurningDownsamplingOffDrawsEveryPoint()
    {
        var buffer = new ChartRingBuffer<Sample>(10_000);
        foreach (var item in Dense(5_000, 100))
        {
            buffer.Push(item);
        }

        var cut = RenderLine(buffer);
        var before = Points(cut, ".mussel-stroke path").Count;
        cut.Render(static parameters => parameters.Add(static p => p.Downsampling, ChartDownsampling.None));

        Assert.True(before < 5_000);
        Assert.Equal(5_000, Points(cut, ".mussel-stroke path").Count);
    }

    [Fact]
    public void ALineWithAFewPointsAPixelKeepsEveryPoint()
    {
        var cut = RenderLine(Dense(1_500, 100));

        Assert.Equal(1_500, Points(cut, ".mussel-stroke path").Count);
    }

    [Fact]
    public void AGapInADenseLineIsKept()
    {
        var items = Dense(20_000, 100);
        items[10_000] = items[10_000] with { Value = Double.NaN };

        var cut = RenderLine(items);

        var paths = cut.FindAll(".mussel-stroke path").Select(static x => Points([x]).Select(static p => p.X).ToArray()).ToArray();
        Assert.DoesNotContain(paths, static x => x.Any(static v => v < 10_000) && x.Any(static v => v > 10_000));
        Assert.Contains(paths, static x => x.Contains(9_999));
        Assert.Contains(paths, static x => x.Contains(10_001));
    }

    [Fact]
    public async Task AfterTheStepChangesEveryBucketUsesTheNewStep()
    {
        var items = Dense(20_000, 12_345);
        var buffer = new ChartRingBuffer<Sample>(30_000);
        foreach (var item in items.Take(2_000))
        {
            buffer.Push(item);
        }

        var cut = RenderLine(buffer);
        await cut.InvokeAsync(() =>
        {
            foreach (var item in items.Skip(2_000))
            {
                buffer.Push(item);
            }
        });

        cut.Render();

        var kept = Points(cut, ".mussel-stroke path").Select(static x => (int)x.X).ToHashSet();
        Assert.Contains(Enumerable.Range(16, 24), shift => Reference(items, shift).SetEquals(kept));
    }

    [Fact]
    public async Task TheStepStaysUntilItIsNarrowerThanFourTenthsOfAPixel()
    {
        var cut = RenderLine(Dense(20_000, 100));
        await cut.InvokeAsync(() => cut.Instance.OnResize(1_000));
        var wide = Points(cut, ".mussel-stroke path").Select(static x => x.X).ToArray();

        await cut.InvokeAsync(() => cut.Instance.OnResize(720));
        var kept = Points(cut, ".mussel-stroke path").Select(static x => x.X).ToArray();
        await cut.InvokeAsync(() => cut.Instance.OnResize(600));

        Assert.Equal(wide, kept);
        Assert.True(Points(cut, ".mussel-stroke path").Count < wide.Length);
    }

    [Fact]
    public void AppendingDrawsTheSameLineAsDrawingTheWholeData()
    {
        var items = Dense(6_000, 3_000);
        var buffer = new ChartRingBuffer<Sample>(10_000);
        foreach (var item in items.Take(4_000))
        {
            buffer.Push(item);
        }

        var cut = RenderLine(buffer, axis: Window);
        var pushed = 4_000;
        foreach (var size in (int[])[1, 1, 3, 7, 1, 40, 2, 300, 1, 600, 45, 999])
        {
            foreach (var item in items.Skip(pushed).Take(size))
            {
                buffer.Push(item);
            }

            pushed += size;
            cut.Render();
        }

        var whole = RenderLine(items, axis: Window);
        Assert.Equal(Paths(whole, ".mussel-stroke path"), Paths(cut, ".mussel-stroke path"));
    }

    [Fact]
    public void AppendingAPointThatGoesBackDrawsEveryPoint()
    {
        var buffer = new ChartRingBuffer<Sample>(10_000);
        foreach (var item in Dense(5_000, 100))
        {
            buffer.Push(item);
        }

        var cut = RenderLine(buffer);
        var before = Points(cut, ".mussel-stroke path").Count;
        buffer.Push(new Sample(Start.AddSeconds(100.5), 1));
        cut.Render();

        Assert.True(before < 5_000);
        Assert.Equal(5_001, Points(cut, ".mussel-stroke path").Count);
    }

    [Fact]
    public void AppendingAfterAFixedRangeLeavesTheLineAsItIs()
    {
        var items = Dense(20_000, 100);
        var buffer = new ChartRingBuffer<Sample>(30_000);
        foreach (var item in items.Take(16_000))
        {
            buffer.Push(item);
        }

        var cut = RenderLine(buffer, axis: static axis => axis
            .Add(static p => p.Minimum, Start.AddSeconds(5_000))
            .Add(static p => p.Maximum, Start.AddSeconds(15_000)));
        var before = Paths(cut, ".mussel-stroke path");
        foreach (var item in items.Skip(16_000).Take(10))
        {
            buffer.Push(item);
        }

        cut.Render();

        Assert.Equal(before, Paths(cut, ".mussel-stroke path"));
    }

    [Fact]
    public void ALineEndingInAGapStaysConnectedAfterRenderingAgain()
    {
        var items = Dense(6_000, 3_000);
        items[^1] = items[^1] with { Value = Double.NaN };
        var buffer = new ChartRingBuffer<Sample>(10_000);
        foreach (var item in items)
        {
            buffer.Push(item);
        }

        var cut = RenderLine(buffer, axis: Window);
        cut.Render();

        var paths = cut.FindAll(".mussel-stroke path").Select(static x => Points([x])).ToArray();
        Assert.True(paths.Length > 1);
        for (var i = 1; i < paths.Length; i++)
        {
            Assert.Equal(paths[i - 1][^1], paths[i][0]);
        }
    }

    [Fact]
    public void AnAppendedGapDrawsTheSameLineAsDrawingTheWholeData()
    {
        var items = Dense(6_000, 3_000);
        items[^1] = items[^1] with { Value = Double.NaN };
        var buffer = new ChartRingBuffer<Sample>(10_000);
        foreach (var item in items.Take(5_000))
        {
            buffer.Push(item);
        }

        var cut = RenderLine(buffer, axis: Window);
        foreach (var item in items.Skip(5_000))
        {
            buffer.Push(item);
        }

        cut.Render();

        var whole = RenderLine(items, axis: Window);
        Assert.Equal(Paths(whole, ".mussel-stroke path"), Paths(cut, ".mussel-stroke path"));
    }

    [Fact]
    public void AppendingOnlyChangesTheEndOfTheLine()
    {
        var items = Dense(6_000, 3_000);
        var buffer = new ChartRingBuffer<Sample>(10_000);
        foreach (var item in items.Take(5_000))
        {
            buffer.Push(item);
        }

        var cut = RenderLine(buffer, axis: Window);
        foreach (var item in items.Skip(5_000).Take(50))
        {
            var before = Paths(cut, ".mussel-stroke path");
            buffer.Push(item);
            cut.Render();

            var after = Paths(cut, ".mussel-stroke path");
            Assert.Equal(before[..^2], after[..(before.Length - 2)]);
        }
    }

    [Fact]
    public void StackedAreasKeepTheSameTimesInEverySeries()
    {
        var items = Dense(20_000, 5_000).Select(static (x, i) => x with { Other = ((i * 7_919) % 211) / 7d }).ToArray();

        var cut = RenderStack(items, items);

        var series = cut.FindAll(".mussel-series");
        var lower = Points(series[0].QuerySelectorAll(".mussel-stroke path")).Select(static x => x.X).ToArray();
        var upper = Points(series[1].QuerySelectorAll(".mussel-stroke path")).Select(static x => x.X).ToArray();
        Assert.True(lower.Length < 10_000);
        Assert.Equal(lower, upper);
    }

    [Fact]
    public void StackedAreasKeepTheSameTimesWhereBothHavePoints()
    {
        var items = Dense(20_000, 5_000).Select(static (x, i) => x with { Other = ((i * 7_919) % 211) / 7d }).ToArray();

        var cut = RenderStack(items, items.Skip(5_000).ToArray());

        var series = cut.FindAll(".mussel-series");
        var lower = Points(series[0].QuerySelectorAll(".mussel-stroke path")).Select(static x => x.X).Where(static x => x >= 5_000).ToArray();
        var upper = Points(series[1].QuerySelectorAll(".mussel-stroke path")).Select(static x => x.X).ToArray();
        Assert.True(upper.Length < 10_000);
        Assert.Equal(lower, upper);
    }

    [Fact]
    public void AStackWithASeriesThatCannotBeDownsampledDrawsEveryPoint()
    {
        var items = Dense(5_000, 100).Select(static (x, i) => x with { Other = ((i * 7_919) % 211) / 7d }).ToArray();
        var back = items.ToArray();
        (back[10], back[11]) = (back[11], back[10]);

        var cut = RenderStack(items, back);

        Assert.Equal(5_000, Points(cut.FindAll(".mussel-series")[0].QuerySelectorAll(".mussel-stroke path")).Count);
    }

    [Fact]
    public void MarkersAreDrawnOnTheKeptPoints()
    {
        var cut = RenderLine(Dense(20_000, 100), series: static series => series
            .Add(static p => p.ShowMarkers, ChartVisibilityMode.Always)
            .Add(static p => p.MarkerShape, ChartMarkerShape.Diamond));

        Assert.Equal(Points(cut, ".mussel-stroke path").Count, cut.FindAll(".mussel-point-shapes path").Count);
    }

    [Fact]
    public void PointsOutsideAFixedRangeAreNotDrawnExceptTheNearestOnes()
    {
        var cut = RenderLine(Dense(20_000, 100), axis: static axis => axis
            .Add(static p => p.Minimum, Start.AddSeconds(10_000))
            .Add(static p => p.Maximum, Start.AddSeconds(10_100)));

        var points = Points(cut, ".mussel-stroke path");
        Assert.Equal(103, points.Count);
        Assert.Equal(9_999, points[0].X);
        Assert.Equal(10_101, points[^1].X);
    }

    [Fact]
    public void MovingAFixedRangeDrawsTheSameLineAsRenderingIt()
    {
        var items = Dense(20_000, 100);
        var buffer = new ChartRingBuffer<Sample>(30_000);
        foreach (var item in items)
        {
            buffer.Push(item);
        }

        var cut = RenderLine(buffer, axis: static axis => axis
            .Add(static p => p.Minimum, Start.AddSeconds(5_000))
            .Add(static p => p.Maximum, Start.AddSeconds(15_000)));
        cut.FindComponent<DateTimeAxis>().Render(static axis => axis
            .Add(static p => p.Minimum, Start.AddSeconds(6_000))
            .Add(static p => p.Maximum, Start.AddSeconds(16_000)));

        var fresh = RenderLine(items, axis: static axis => axis
            .Add(static p => p.Minimum, Start.AddSeconds(6_000))
            .Add(static p => p.Maximum, Start.AddSeconds(16_000)));
        Assert.Equal(Paths(fresh, ".mussel-stroke path"), Paths(cut, ".mussel-stroke path"));
    }

    [Fact]
    public void DataThatGoesBackInTimeIsNotDownsampled()
    {
        var items = Dense(5_000, 100);
        (items[10], items[11]) = (items[11], items[10]);

        var cut = RenderLine(items);

        Assert.Equal(5_000, Points(cut, ".mussel-stroke path").Count);
    }

    [Fact]
    public void ANumericXThatIncreasesIsDownsampled()
    {
        var cut = RenderNumeric(Dense(20_000, 100));

        Assert.InRange(Points(cut, ".mussel-stroke path").Count, 1_000, 8 * 640);
    }

    [Fact]
    public void ANumericXThatGoesBackIsNotDownsampled()
    {
        var items = Dense(5_000, 100);
        (items[10], items[11]) = (items[11], items[10]);

        var cut = RenderNumeric(items);

        Assert.Equal(5_000, Points(cut, ".mussel-stroke path").Count);
    }

    [Fact]
    public void LegendValuesComeFromEveryPoint()
    {
        var items = Dense(20_000, 100);

        var cut = RenderLine(items, chart: static parameters => parameters
            .Add(static p => p.LegendMode, ChartLegendMode.Table)
            .Add(static p => p.LegendValues, ChartLegendValues.Mean)
            .Add(static p => p.LegendVisible, true));

        Assert.Equal(items.Average(static x => x.Value).ToString("N2", CultureInfo.CurrentCulture), cut.FindAll(".mussel-legend-table tbody td")[1].TextContent.Trim());
    }

    [Fact]
    public async Task WideningKeepsMorePoints()
    {
        var cut = RenderLine(Dense(20_000, 100));
        var narrow = Points(cut, ".mussel-stroke path").Count;

        await cut.InvokeAsync(() => cut.Instance.OnResize(1_600));

        Assert.True(Points(cut, ".mussel-stroke path").Count > narrow);
    }

    private static void Window(ComponentParameterCollectionBuilder<DateTimeAxis> axis) =>
        axis.Add(static p => p.WindowSize, TimeSpan.FromHours(3));

    private static Sample[] Dense(int count, int spike) =>
        Enumerable.Range(0, count)
            .Select(i => new Sample(Start.AddSeconds(i), i == spike ? 100 : i == 1 ? -100 : (Math.Sin(i / 50d) * 10) + (((i * 7_919) % 101) / 10d)))
            .ToArray();

    private static HashSet<int> Reference(Sample[] items, int shift)
    {
        var kept = new HashSet<int>();
        foreach (var bucket in Enumerable.Range(0, items.Length).GroupBy(i => items[i].Time.Ticks >> shift))
        {
            var indexes = bucket.ToArray();
            kept.Add(indexes[0]);
            kept.Add(indexes.MinBy(i => items[i].Value));
            kept.Add(indexes.MaxBy(i => items[i].Value));
            kept.Add(indexes[^1]);
        }

        return kept;
    }

    private IRenderedComponent<MusselChartView> RenderLine(IReadOnlyList<Sample> items, Action<ComponentParameterCollectionBuilder<MusselChartView>>? chart = null, Action<ComponentParameterCollectionBuilder<DateTimeAxis>>? axis = null, Action<ComponentParameterCollectionBuilder<LineSeries<Sample>>>? series = null) =>
        Render<MusselChartView>(parameters =>
        {
            parameters.Add(static p => p.TimeZone, TimeZoneInfo.Utc);
            chart?.Invoke(parameters);
            parameters.AddChildContent<DateTimeAxis>(builder => axis?.Invoke(builder));
            parameters.AddChildContent<LineSeries<Sample>>(builder =>
            {
                builder
                    .Add(static p => p.Items, items)
                    .Add(static p => p.X, static x => x.Time)
                    .Add(static p => p.Y, static x => x.Value)
                    .Add(static p => p.Title, "Value")
                    .Add(static p => p.ValueFormat, "{0:N2}");
                series?.Invoke(builder);
            });
        });

    private IRenderedComponent<MusselChartView> RenderStack(IReadOnlyList<Sample> lower, IReadOnlyList<Sample> upper) =>
        Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<AreaSeries<Sample>>(series => series
                .Add(static p => p.Items, lower)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.StackGroup, "total"))
            .AddChildContent<AreaSeries<Sample>>(series => series
                .Add(static p => p.Items, upper)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Other)
                .Add(static p => p.StackGroup, "total")));

    private IRenderedComponent<MusselChartView> RenderNumeric(IReadOnlyList<Sample> items) =>
        Render<MusselChartView>(parameters => parameters
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.XValue, static x => (x.Time - Start).TotalSeconds)
                .Add(static p => p.Y, static x => x.Value)));

    private static string[] Paths(IRenderedComponent<MusselChartView> cut, string selector) =>
        cut.FindAll(selector).Select(static x => x.GetAttribute("d") ?? string.Empty).ToArray();

    private static List<(double X, double Y)> Points(IRenderedComponent<MusselChartView> cut, string selector) =>
        Points(cut.FindAll(selector));

    private static List<(double X, double Y)> Points(IEnumerable<IElement> paths)
    {
        var points = new List<(double X, double Y)>();
        foreach (var path in paths)
        {
            foreach (var text in (path.GetAttribute("d") ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var pair = text.TrimStart('M').Split(',');
                var point = (Double.Parse(pair[0], CultureInfo.InvariantCulture), Double.Parse(pair[1], CultureInfo.InvariantCulture));
                if ((points.Count == 0) || !points[^1].Equals(point))
                {
                    points.Add(point);
                }
            }
        }

        return points;
    }
}
