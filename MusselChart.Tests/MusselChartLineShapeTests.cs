namespace MusselChart;

using MusselChart.Internal;

public sealed class MusselChartLineShapeTests : BunitContext
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly Sample[] Peak = [new(Start, 0, 1), new(Start.AddSeconds(1), 2, 1), new(Start.AddSeconds(2), 1, 1)];

    public MusselChartLineShapeTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void ASmoothLineTurnsFlatAtAPeakAndTakesTheSlopeOfItsEnds()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Peak, static x => x.Value, ChartLineInterpolation.Smooth)));

        Assert.Equal("M0,0 C0.333,0.666666667 0.667,2 1,2 C1.333,2 1.667,1.33333333 2,1", cut.Find(".mussel-stroke path").GetAttribute("d"));
    }

    [Fact]
    public void TheTangentWeighsTheSlopesByTheWidthOfTheirIntervals()
    {
        Assert.Equal(9 / 10.5, MonotoneCurve.Tangent(1, 2, 0, 0, 3, 3), 12);
        Assert.Equal(0, MonotoneCurve.Tangent(1, 2, 0, 0, 2, 1));
        Assert.Equal(0, MonotoneCurve.Tangent(1, 2, 0, 2, 2, 3));
        Assert.Equal(2, MonotoneCurve.Tangent(1, 2, 0, 0, Double.NaN, 0));
        Assert.Equal(0.5, MonotoneCurve.Tangent(1, 2, Double.NaN, 0, 3, 3));
        Assert.Equal(0, MonotoneCurve.Tangent(1, 2, Double.NaN, 0, Double.NaN, 0));
        Assert.Equal(2, MonotoneCurve.Tangent(1, 2, 0, 0, 1, 5));
    }

    [Fact]
    public void ASmoothLineGoesStraightWhereXDoesNotIncrease()
    {
        Sample[] items = [new(Start, 0), new(Start, 1, 1), new(Start, 2, 1), new(Start, 3, 2)];

        var cut = Render<MusselChartView>(parameters => parameters
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.XValue, static x => x.Other)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.Interpolation, ChartLineInterpolation.Smooth)));

        Assert.Equal("M0,0 C0.333333333,0.333333333 0.666666667,0.666666667 1,1 L1,2 C1.33333333,2.33333333 1.66666667,2.66666667 2,3", cut.Find(".mussel-stroke path").GetAttribute("d"));
    }

    [Fact]
    public void AGapCutsASmoothLine()
    {
        Sample[] items = [new(Start, 0), new(Start.AddSeconds(1), 2), new(Start.AddSeconds(2), Double.NaN), new(Start.AddSeconds(3), 1), new(Start.AddSeconds(4), 3)];

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, items, static x => x.Value, ChartLineInterpolation.Smooth)));

        Assert.Equal(["M0,0 C0.333,0.666666667 0.667,1.33333333 1,2", "M3,1 C3.333,1.66666667 3.667,2.33333333 4,3"], cut.FindAll(".mussel-stroke path").Select(static x => x.GetAttribute("d")));
    }

    [Fact]
    public void TheChunkBeforeChangesOnceWhenASmoothLineStartsTheNext()
    {
        var buffer = new ChartRingBuffer<Sample>(100);
        for (var i = 0; i < 32; i++)
        {
            buffer.Push(new Sample(Start.AddSeconds(i), Math.Sqrt(i) * 10));
        }

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, buffer, static x => x.Value, ChartLineInterpolation.Smooth)));
        var open = cut.Find(".mussel-stroke path").GetAttribute("d");

        buffer.Push(new Sample(Start.AddSeconds(32), Math.Sqrt(32) * 10));
        cut.Render();
        var lines = cut.FindAll(".mussel-stroke path").Select(static x => x.GetAttribute("d")!).ToList();
        Assert.Equal(2, lines.Count);
        Assert.NotEqual(open, lines[0]);
        var end = Pairs(lines[0]);
        var start = Pairs(lines[1]);
        Assert.Equal(end[^1], start[0]);
        Assert.Equal(Slope(end[^2], end[^1]), Slope(start[0], start[1]), 6);

        buffer.Push(new Sample(Start.AddSeconds(33), Math.Sqrt(33) * 10));
        cut.Render();
        var next = cut.FindAll(".mussel-stroke path").Select(static x => x.GetAttribute("d")!).ToList();
        Assert.Equal(lines[0], next[0]);
        Assert.NotEqual(lines[1], next[1]);
    }

    [Fact]
    public void TheBottomOfAStackedAreaFollowsTheShapeOfTheSeriesBelow()
    {
        var cut = RenderStack(Peak, ChartLineInterpolation.Smooth, ChartLineInterpolation.Linear);

        Assert.Equal("M0,0 C0.333,0.666666667 0.667,2 1,2 C1.333,2 1.667,1.33333333 2,1", cut.FindAll(".mussel-stroke path")[0].GetAttribute("d"));
        Assert.Equal("M0,1 1,3 2,2 L2,1 C1.667,1.33333333 1.333,2 1,2 C0.667,2 0.333,0.666666667 0,0Z", cut.FindAll(".mussel-fill path")[1].GetAttribute("d"));
    }

    [Fact]
    public void TheBottomOfAStackedAreaTakesTheCornersOfASteppedSeriesBelow()
    {
        var cut = RenderStack(Peak, ChartLineInterpolation.StepAfter, ChartLineInterpolation.Linear);

        Assert.Equal("M0,1 1,3 2,2 L2,1 2,2 1,2 1,0 0,0Z", cut.FindAll(".mussel-fill path")[1].GetAttribute("d"));
    }

    [Fact]
    public void ASegmentWhereTheSeriesBelowChangesTakesTheShapeOfItsOwnSeries()
    {
        Sample[] items = [new(Start, 0, 1), new(Start.AddSeconds(1), Double.NaN, 1), new(Start.AddSeconds(2), 1, 1)];

        var cut = RenderStack(items, ChartLineInterpolation.Smooth, ChartLineInterpolation.Linear);

        Assert.Equal("M0,1 1,1 2,2 L2,1 1,0 0,0Z", cut.FindAll(".mussel-fill path")[^1].GetAttribute("d"));
    }

    [Fact]
    public void TheBottomOfAStackedAreaFollowsTheLastSegmentOfASmoothSeriesAsItGrows()
    {
        var buffer = new ChartRingBuffer<Sample>(10);
        buffer.Push(Peak[0]);
        buffer.Push(Peak[1]);
        var cut = RenderStack(buffer, ChartLineInterpolation.Smooth, ChartLineInterpolation.Linear);

        buffer.Push(Peak[2]);
        cut.Render();

        var whole = RenderStack(Peak, ChartLineInterpolation.Smooth, ChartLineInterpolation.Linear);
        Assert.Equal(whole.FindAll(".mussel-fill path")[1].GetAttribute("d"), cut.FindAll(".mussel-fill path")[1].GetAttribute("d"));
    }

    [Fact]
    public void AnAreaThatIsNotStackedDropsFromItsEndsToTheBase()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.Minimum, -1))
            .AddChildContent<AreaSeries<Sample>>(series => series
                .Add(static p => p.Items, Peak)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.Interpolation, ChartLineInterpolation.Smooth)));

        Assert.Equal("M0,0 C0.333,0.666666667 0.667,2 1,2 C1.333,2 1.667,1.33333333 2,1 L2,0 0,0Z", cut.Find(".mussel-fill path").GetAttribute("d"));
    }

    private IRenderedComponent<MusselChartView> RenderStack(IReadOnlyList<Sample> items, ChartLineInterpolation lower, ChartLineInterpolation upper) =>
        Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<AreaSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.StackGroup, "total")
                .Add(static p => p.Interpolation, lower))
            .AddChildContent<AreaSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Other)
                .Add(static p => p.StackGroup, "total")
                .Add(static p => p.Interpolation, upper)));

    private static ComponentParameterCollectionBuilder<LineSeries<Sample>> Line(ComponentParameterCollectionBuilder<LineSeries<Sample>> series, IReadOnlyList<Sample> items, Func<Sample, double> y, ChartLineInterpolation interpolation) =>
        series
            .Add(static p => p.Items, items)
            .Add(static p => p.X, static x => x.Time)
            .Add(static p => p.Y, y)
            .Add(static p => p.Interpolation, interpolation);

    private static (double X, double Y)[] Pairs(string path) =>
        path.Split(' ')
            .Select(static x => x.TrimStart('M', 'L', 'C').TrimEnd('Z').Split(','))
            .Select(static x => (Double.Parse(x[0], CultureInfo.InvariantCulture), Double.Parse(x[1], CultureInfo.InvariantCulture)))
            .ToArray();

    private static double Slope((double X, double Y) from, (double X, double Y) to) => (to.Y - from.Y) / (to.X - from.X);
}
