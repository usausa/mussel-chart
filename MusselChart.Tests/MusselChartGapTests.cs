namespace MusselChart;

using System.Collections.ObjectModel;

using MusselChart.Internal;

public sealed class MusselChartGapTests : BunitContext
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public MusselChartGapTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    public static TheoryData<int, ChartLineInterpolation, ChartDownsampling> Cases()
    {
        var cases = new TheoryData<int, ChartLineInterpolation, ChartDownsampling>();
        for (var seed = 0; seed < 5; seed++)
        {
            foreach (var interpolation in Enum.GetValues<ChartLineInterpolation>())
            {
                cases.Add(seed, interpolation, ChartDownsampling.None);
                cases.Add(seed, interpolation, ChartDownsampling.Auto);
            }
        }

        return cases;
    }

    [Fact]
    public void ALineBreaksAtNullsUnlessItConnectsThem()
    {
        double[] values = [1, 2, Double.NaN, Double.NaN, 5, 6, Double.NaN];

        Assert.Equal([[0, 1], [4, 5]], Runs(RenderLine(Every(1, values)), ".mussel-stroke path"));
        Assert.Equal([[0, 1, 4, 5]], Runs(RenderLine(Every(1, values), static series => series.Add(static p => p.ConnectNulls, true)), ".mussel-stroke path"));
    }

    [Fact]
    public void ALineBreaksWhereItsPointsAreFartherApartThanTheMaximum()
    {
        Sample[] items = [new(0, 1), new(10, 2), new(21, 3), new(22, 4), new(32, 5)];

        var cut = RenderLine(items, static series => series.Add(static p => p.MaxGap, TimeSpan.FromSeconds(10)));

        Assert.Equal([[0, 10], [21, 22, 32]], Runs(cut, ".mussel-stroke path"));
    }

    [Fact]
    public void NullsAreConnectedOnlyWithinTheMaximumGap()
    {
        Sample[] items = [new(0, 1), new(5, Double.NaN), new(10, 2), new(15, Double.NaN), new(21, 3), new(22, 4)];

        var cut = RenderLine(items, static series => series
            .Add(static p => p.ConnectNulls, true)
            .Add(static p => p.MaxGap, TimeSpan.FromSeconds(10)));

        Assert.Equal([[0, 10], [21, 22]], Runs(cut, ".mussel-stroke path"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void AMaximumThatIsNotPositiveDoesNothing(int seconds)
    {
        var cut = RenderLine(Every(1, [1, 2, 3]), series => series.Add(static p => p.MaxGap, TimeSpan.FromSeconds(seconds)));

        Assert.Equal([[0, 1, 2]], Runs(cut, ".mussel-stroke path"));
    }

    [Fact]
    public void TheMaximumGapIsForAxesOfTime()
    {
        var cut = Render<MusselChartView>(static parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<NumericXAxis>()
            .AddChildContent<LineSeries<Sample>>(static series => series
                .Add(static p => p.Items, Every(100, [1, 2, 3]))
                .Add(static p => p.X, static x => Start.AddSeconds(x.Second))
                .Add(static p => p.XValue, static x => x.Second)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.MaxGap, TimeSpan.FromSeconds(1))));

        Assert.Single(cut.FindAll(".mussel-stroke path"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void NullsAreConnectedOverCategoriesAndNumbers(bool category)
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .AddChildContent<LineSeries<Sample>>(series =>
            {
                series
                    .Add(static p => p.Items, Every(1, [1, Double.NaN, 3]))
                    .Add(static p => p.Y, static x => x.Value)
                    .Add(static p => p.ConnectNulls, true);
                if (category)
                {
                    series.Add(static p => p.Category, static x => x.Second.ToString(CultureInfo.InvariantCulture));
                }
                else
                {
                    series.Add(static p => p.XValue, static x => x.Second);
                }
            }));

        Assert.Equal(2, Runs(cut, ".mussel-stroke path").Single().Count);
    }

    [Fact]
    public void TheFillOfAnAreaIsConnectedLikeItsLine()
    {
        double[] values = [1, 2, Double.NaN, 5, 6];
        var broken = RenderArea(Every(1, values), static _ => { });
        var connected = RenderArea(Every(1, values), static series => series.Add(static p => p.ConnectNulls, true));

        Assert.Equal(2, broken.FindAll(".mussel-fill path").Count);
        Assert.StartsWith(connected.Find(".mussel-stroke path").GetAttribute("d"), connected.Find(".mussel-fill path").GetAttribute("d"), StringComparison.Ordinal);
    }

    [Fact]
    public void OnlyPointsLeftAloneAreMarked()
    {
        var items = Every(1, Enumerable.Range(0, 400).Select(static i => i is 100 or 102 or 200 or 202 ? Double.NaN : i).ToArray());
        items[^1] = items[^1] with { Second = 420 };

        Assert.Equal([101d, 201d], Marks(RenderLine(items)));
        Assert.Empty(Marks(RenderLine(items, static series => series.Add(static p => p.ConnectNulls, true))));
        Assert.Equal([101d, 201d, 420d], Marks(RenderLine(items, static series => series.Add(static p => p.MaxGap, TimeSpan.FromSeconds(10)))));
        Assert.Equal([420d], Marks(RenderLine(items, static series => series.Add(static p => p.ConnectNulls, true).Add(static p => p.MaxGap, TimeSpan.FromSeconds(10)))));
    }

    [Fact]
    public void APointAloneWithoutNullsIsMarkedWhenTheGapCutsIt()
    {
        var items = Every(1, Enumerable.Range(0, 400).Select(static i => (double)i).ToArray());
        items[^1] = items[^1] with { Second = 420 };

        Assert.Empty(Marks(RenderLine(items)));
        Assert.Equal([420d], Marks(RenderLine(items, static series => series.Add(static p => p.MaxGap, TimeSpan.FromSeconds(10)))));
    }

    [Theory]
    [InlineData(60, 30, 7_777)]
    [InlineData(5, 3, 7_777)]
    [InlineData(5, 3, 7_790)]
    public void ADenseLineIsCutWhereItsPointsAreFarApart(int gap, int maximum, int index)
    {
        var items = Enumerable.Range(0, 20_000).Select(i => new Sample(i + (i >= index ? gap : 0), i)).ToArray();

        var cut = RenderLine(items, series => series.Add(static p => p.MaxGap, TimeSpan.FromSeconds(maximum)));

        var runs = Runs(cut, ".mussel-stroke path");
        Assert.True(runs.Sum(static x => x.Count) < 10_000);
        Assert.Equal(2, runs.Count);
        Assert.Equal((index - 1d, (double)index + gap), (runs[0][^1], runs[1][0]));
    }

    [Fact]
    public void ADenseStackKeepsThePointsOverTheNullsItConnects()
    {
        var items = Enumerable.Range(0, 20_000).Select(static i => new Sample(i, i is >= 15_555 and <= 15_558 ? Double.NaN : 10 + Math.Sin(i)) { Other = 10 + Math.Cos(i), Third = 1 }).ToArray();

        var cut = RenderStack(items, [(true, null), (false, null)], ChartLineInterpolation.Linear, ChartDownsampling.Auto);

        var upper = cut.FindAll(".mussel-series")[1].QuerySelectorAll(".mussel-stroke path").SelectMany(static x => x.GetAttribute("d")!.TrimStart('M').Split(' ')).ToArray();
        Assert.True(upper.Length < 10_000);
        Assert.All((int[])[15_555, 15_556, 15_557, 15_558], second => Assert.Contains(upper, x => x.StartsWith($"{second},", StringComparison.Ordinal)));
    }

    [Fact]
    public void AStackFollowsTheCurveThatConnectsNullsBelowIt()
    {
        double[] values = [10, 30, Double.NaN, 20, 60, 50];
        var items = values.Select(static (x, i) => new Sample(i, x) { Other = Double.IsNaN(x) ? x : 5, Third = 1 }).ToArray();

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Downsampling, ChartDownsampling.None)
            .AddChildContent<AreaSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, static x => Start.AddSeconds(x.Second))
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.StackGroup, "total")
                .Add(static p => p.Interpolation, ChartLineInterpolation.Smooth)
                .Add(static p => p.ConnectNulls, true))
            .AddChildContent<AreaSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, static x => Start.AddSeconds(x.Second))
                .Add(static p => p.Y, static x => x.Other)
                .Add(static p => p.StackGroup, "total")
                .Add(static p => p.ConnectNulls, true)));

        var series = cut.FindAll(".mussel-series");
        var curves = series[0].QuerySelector(".mussel-stroke path")!.GetAttribute("d")!.Split(" C")[1..];
        var fill = series[1].QuerySelector(".mussel-fill path")!.GetAttribute("d")!;
        Assert.Equal(4, curves.Length);
        foreach (var curve in curves)
        {
            var controls = curve.Split(' ');
            Assert.Contains($" C{controls[1]} {controls[0]} ", fill, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ALineStaysConnectedWhenItsLastValueIsReplacedAfterNulls()
    {
        var items = new ObservableCollection<Sample>(Every(1, [1, 2, Double.NaN, 4]));
        var cut = RenderLine(items, static series => series.Add(static p => p.ConnectNulls, true), static chart => chart.Add(static p => p.Downsampling, ChartDownsampling.None));

        items[^1] = new Sample(3, 5);
        cut.Render();

        Assert.Equal([[0, 1, 3]], Runs(cut, ".mussel-stroke path"));
    }

    [Fact]
    public void AConnectionThatLeavesTheRangeAtTheEndOfAPathIsDrawn()
    {
        var values = Enumerable.Range(0, 100).Select(static i => i is >= 32 and <= 60 ? Double.NaN : i).ToArray();

        var cut = RenderLine(
            Every(1, values),
            static series => series.Add(static p => p.ConnectNulls, true),
            static chart => chart.Add(static p => p.Downsampling, ChartDownsampling.None),
            static axis => axis.Add(static p => p.Minimum, Start.AddSeconds(5)).Add(static p => p.Maximum, Start.AddSeconds(50)));

        Assert.Contains(61d, Assert.Single(Runs(cut, ".mussel-stroke path")));
    }

    [Fact]
    public void ADenseLineConnectsNullsWithoutKeepingEachOfThem()
    {
        var items = Enumerable.Range(0, 20_000).Select(static i => new Sample(i, (i % 3) == 1 ? Double.NaN : Math.Sin(i))).ToArray();

        var cut = RenderLine(items, static series => series.Add(static p => p.ConnectNulls, true));

        Assert.InRange(Runs(cut, ".mussel-stroke path").Single().Count, 1_000, 8 * 640);
    }

    [Theory]
    [InlineData(ChartDownsampling.None)]
    [InlineData(ChartDownsampling.Auto)]
    public void AConnectionThatCrossesAFixedRangeIsDrawn(ChartDownsampling downsampling)
    {
        var values = Enumerable.Range(0, 400).Select(static i => i is (>= 100 and <= 200) or (>= 300 and <= 350) ? Double.NaN : i).ToArray();

        var cut = RenderLine(
            Every(1, values),
            static series => series.Add(static p => p.ConnectNulls, true),
            chart => chart.Add(static p => p.Downsampling, downsampling),
            static axis => axis.Add(static p => p.Minimum, Start.AddSeconds(150)).Add(static p => p.Maximum, Start.AddSeconds(320)));

        var run = Assert.Single(Runs(cut, ".mussel-stroke path"));
        Assert.Contains(99d, run);
        Assert.Contains(351d, run);
    }

    [Fact]
    public async Task TappingAConnectionPicksTheNearerPoint()
    {
        object? picked = null;
        var items = Every(1, [10, 10, Double.NaN, Double.NaN, Double.NaN, 10, 10]);
        var cut = RenderArea(items, static series => series.Add(static p => p.ConnectNulls, true), chart => chart.Add(static p => p.SelectionMode, ChartSelectionMode.Item).Add(static p => p.SelectedItemChanged, x => picked = x));
        var (left, right, middle) = Plot(cut);

        await cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnTapAsync(left + ((right - left) * 0.4), middle));
        Assert.Same(items[1], picked);

        await cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnTapAsync(left + ((right - left) * 0.6), middle));
        Assert.Same(items[5], picked);
    }

    [Fact]
    public async Task TappingALineBetweenItsPointsPicksTheNearerOne()
    {
        object? picked = null;
        var items = Every(1, [10, 10, Double.NaN, Double.NaN, Double.NaN, 10, 10]);
        var cut = RenderLine(items, static series => series.Add(static p => p.ConnectNulls, true), chart => chart.Add(static p => p.SelectionMode, ChartSelectionMode.Item).Add(static p => p.SelectedItemChanged, x => picked = x));
        var (left, right, middle) = Plot(cut);

        await cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnTapAsync(left + ((right - left) * 0.6), middle, 0));

        Assert.Same(items[5], picked);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task TappingWhereALineIsCutPicksNothing(bool nulls, bool gap)
    {
        object? picked = null;
        var items = nulls ? Every(1, [10, 10, Double.NaN, Double.NaN, Double.NaN, 10, 10]) : [new Sample(0, 10), new Sample(1, 10), new Sample(5, 10), new Sample(6, 10)];
        var cut = RenderArea(
            items,
            series => series.Add(static p => p.MaxGap, gap ? TimeSpan.FromSeconds(2) : null),
            chart => chart.Add(static p => p.SelectionMode, ChartSelectionMode.Item).Add(static p => p.SelectedItemChanged, x => picked = x));
        var (left, right, middle) = Plot(cut);

        await cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnTapAsync(left + ((right - left) * 0.5), middle));

        Assert.Null(picked);
    }

    [Fact]
    public void ChangingTheOptionsDrawsTheLineAgain()
    {
        var items = Every(1, [1, 2, Double.NaN, 5, 6]);
        var cut = RenderLine(items);
        var line = cut.FindComponent<LineSeries<Sample>>();

        line.Render(static parameters => parameters.Add(static p => p.ConnectNulls, true));
        Assert.Equal([[0, 1, 3, 4]], Runs(cut, ".mussel-stroke path"));

        line.Render(static parameters => parameters.Add(static p => p.MaxGap, TimeSpan.FromSeconds(1)));
        Assert.Equal([[0, 1], [3, 4]], Runs(cut, ".mussel-stroke path"));
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void AppendedPointsDrawTheSameLinesAsTheWholeData(int seed, ChartLineInterpolation interpolation, ChartDownsampling downsampling)
    {
        var random = new Sequence(seed);
        var items = Scattered(random, 600);
        (bool Connect, int? Gap)[] options = [(random.Next(3) > 0, random.Next(2) == 0 ? null : 12), (random.Next(2) == 0, random.Next(2) == 0 ? null : 12), (random.Next(2) == 0, null)];
        var buffer = new ChartRingBuffer<Sample>(4_000);
        var pushed = 250;
        foreach (var item in items.Take(pushed))
        {
            buffer.Push(item);
        }

        var cut = RenderStack(buffer, options, interpolation, downsampling);
        while (pushed < items.Length)
        {
            var size = random.Next(8) == 0 ? random.Next(1, 120) : random.Next(1, 12);
            foreach (var item in items.Skip(pushed).Take(size))
            {
                buffer.Push(item);
            }

            pushed += size;
            cut.Render();
        }

        var whole = RenderStack(items, options, interpolation, downsampling);
        foreach (var selector in (string[])[".mussel-stroke path", ".mussel-fill path", ".mussel-point-markers path"])
        {
            Assert.Equal(Paths(whole, selector), Paths(cut, selector));
        }
    }

    private static Sample[] Every(int step, double[] values) => Enumerable.Range(0, values.Length).Select(i => new Sample(i * step, values[i])).ToArray();

    private static Sample[] Scattered(Sequence random, int count)
    {
        var items = new Sample[count];
        var second = 0;
        var remaining = 0;
        for (var i = 0; i < count; i++)
        {
            second += random.Next(40) == 0 ? random.Next(5, 40) : 1;
            if ((remaining == 0) && (random.Next(12) == 0))
            {
                remaining = random.Next(1, 15);
            }

            var empty = (remaining > 0) && (i > 1);
            remaining = Math.Max(remaining - 1, 0);
            items[i] = i switch
            {
                0 => new Sample(second, 0) { Other = 0, Third = 0 },
                1 => new Sample(second, 100) { Other = 100, Third = 100 },
                _ => new Sample(second, empty ? Double.NaN : random.NextDouble() * 100) { Other = random.Next(6) == 0 ? Double.NaN : random.NextDouble() * 100, Third = random.Next(9) == 0 ? Double.NaN : random.NextDouble() * 100 }
            };
        }

        return items;
    }

    private static string[] Paths(IRenderedComponent<MusselChartView> cut, string selector) =>
        cut.FindAll(selector).Select(static x => x.GetAttribute("d") ?? string.Empty).ToArray();

    private static (double Left, double Right, double Middle) Plot(IRenderedComponent<MusselChartView> cut)
    {
        var clip = cut.Find("clipPath rect");
        double Read(string name) => Double.Parse(clip.GetAttribute(name)!, CultureInfo.InvariantCulture);
        return (Read("x"), Read("x") + Read("width"), Read("y") + (Read("height") / 2));
    }

    private static double[] Marks(IRenderedComponent<MusselChartView> cut) =>
        cut.FindAll(".mussel-point-markers path")
            .SelectMany(static x => x.GetAttribute("d")!.Split('M', StringSplitOptions.RemoveEmptyEntries))
            .Select(static x => Double.Parse(x.Split(',')[0], CultureInfo.InvariantCulture))
            .ToArray();

    private static List<List<double>> Runs(IRenderedComponent<MusselChartView> cut, string selector)
    {
        var runs = new List<List<double>>();
        foreach (var path in cut.FindAll(selector))
        {
            var points = path.GetAttribute("d")!.TrimStart('M').Split(' ').Select(static x => Double.Parse(x.Split(',')[0], CultureInfo.InvariantCulture)).ToList();
            if ((runs.Count > 0) && runs[^1][^1].Equals(points[0]))
            {
                runs[^1].AddRange(points.Skip(1));
            }
            else
            {
                runs.Add(points);
            }
        }

        return runs;
    }

    private IRenderedComponent<MusselChartView> RenderLine(IReadOnlyList<Sample> items, Action<ComponentParameterCollectionBuilder<LineSeries<Sample>>>? series = null, Action<ComponentParameterCollectionBuilder<MusselChartView>>? chart = null, Action<ComponentParameterCollectionBuilder<DateTimeAxis>>? axis = null) =>
        Render<MusselChartView>(parameters =>
        {
            parameters.Add(static p => p.TimeZone, TimeZoneInfo.Utc);
            chart?.Invoke(parameters);
            parameters.AddChildContent<DateTimeAxis>(builder => axis?.Invoke(builder));
            parameters.AddChildContent<LineSeries<Sample>>(builder =>
            {
                builder
                    .Add(static p => p.Items, items)
                    .Add(static p => p.X, static x => Start.AddSeconds(x.Second))
                    .Add(static p => p.Y, static x => x.Value);
                series?.Invoke(builder);
            });
        });

    private IRenderedComponent<MusselChartView> RenderArea(IReadOnlyList<Sample> items, Action<ComponentParameterCollectionBuilder<AreaSeries<Sample>>> series, Action<ComponentParameterCollectionBuilder<MusselChartView>>? chart = null) =>
        Render<MusselChartView>(parameters =>
        {
            parameters.Add(static p => p.TimeZone, TimeZoneInfo.Utc);
            chart?.Invoke(parameters);
            parameters.AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.Minimum, 0).Add(static p => p.Maximum, 12));
            parameters.AddChildContent<AreaSeries<Sample>>(builder =>
            {
                builder
                    .Add(static p => p.Items, items)
                    .Add(static p => p.X, static x => Start.AddSeconds(x.Second))
                    .Add(static p => p.Y, static x => x.Value);
                series(builder);
            });
        });

    private IRenderedComponent<MusselChartView> RenderStack(IReadOnlyList<Sample> items, (bool Connect, int? Gap)[] options, ChartLineInterpolation interpolation, ChartDownsampling downsampling) =>
        Render<MusselChartView>(parameters =>
        {
            parameters.Add(static p => p.TimeZone, TimeZoneInfo.Utc);
            parameters.Add(static p => p.Downsampling, downsampling);
            parameters.AddChildContent<DateTimeAxis>(static axis => axis.Add(static p => p.WindowSize, TimeSpan.FromHours(3)));
            var values = (Func<Sample, double>[])[static x => x.Value, static x => x.Other, static x => x.Third, static x => x.Value];
            for (var i = 0; i < values.Length; i++)
            {
                var (connect, gap) = options[i % options.Length];
                var stack = i < 3 ? "total" : null;
                var value = values[i];
                parameters.AddChildContent<AreaSeries<Sample>>(builder => builder
                    .Add(static p => p.Items, items)
                    .Add(static p => p.X, static x => Start.AddSeconds(x.Second))
                    .Add(static p => p.Y, value)
                    .Add(static p => p.StackGroup, stack)
                    .Add(static p => p.Interpolation, interpolation)
                    .Add(static p => p.ConnectNulls, connect)
                    .Add(static p => p.MaxGap, gap is { } seconds ? TimeSpan.FromSeconds(seconds) : null));
            }
        });

    private sealed class Sequence(int seed)
    {
        private uint state = ((uint)seed * 2_654_435_761) + 12_345;

        public int Next(int maximum) => (int)(NextDouble() * maximum);

        public int Next(int minimum, int maximum) => minimum + Next(maximum - minimum);

        public double NextDouble()
        {
            state = (state * 1_664_525) + 1_013_904_223;
            return state / 4_294_967_296d;
        }
    }

    private sealed record Sample(int Second, double Value)
    {
        public double Other { get; init; }

        public double Third { get; init; }
    }
}
