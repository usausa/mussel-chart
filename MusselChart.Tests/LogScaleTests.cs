namespace MusselChart;

using MusselChart.Internal;

public sealed class LogScaleTests
{
    [Theory]
    [InlineData(100, 2)]
    [InlineData(0.001, -3)]
    [InlineData(0, LogScale.Floor)]
    [InlineData(-5, LogScale.Floor)]
    [InlineData(Double.NegativeInfinity, LogScale.Floor)]
    public void ValuesAboveZeroTakeTheirLogAndTheRestFallToTheFloor(double value, double expected) =>
        Assert.Equal(expected, LogScale.Coordinate(value), 12);

    [Fact]
    public void AMissingValueStaysAGap() => Assert.True(Double.IsNaN(LogScale.Coordinate(Double.NaN)));

    [Fact]
    public void TheRangeWidensToPowersOfTheBase()
    {
        Assert.Equal(new AxisScale(-3, 1, 1), ChartRange.ResolveLog(Math.Log10(0.002), Math.Log10(8), Options(), 1));

        var step = Math.Log10(2);
        var binary = ChartRange.ResolveLog(Math.Log10(3), Math.Log10(100), Options(), step);
        Assert.Equal(1, binary.Minimum / step, 9);
        Assert.Equal(7, binary.Maximum / step, 9);
    }

    [Fact]
    public void WithoutPositiveValuesTheRangeIsOneToAHundred() =>
        Assert.Equal(new AxisScale(0, 2, 1), ChartRange.ResolveLog(Double.PositiveInfinity, Double.NegativeInfinity, Options(), 1));

    [Fact]
    public void EndsAtOrBelowZeroAreIgnored() =>
        Assert.Equal(new AxisScale(-1, 1, 1), ChartRange.ResolveLog(Math.Log10(0.5), Math.Log10(5), new ChartRangeOptions(0, -1, -10, 0, true, true), 1));

    [Fact]
    public void PositiveEndsAreKept()
    {
        var fixedEnds = ChartRange.ResolveLog(Math.Log10(3), Math.Log10(30), Options(0.5, 200), 1);
        Assert.Equal(Math.Log10(0.5), fixedEnds.Minimum, 12);
        Assert.Equal(Math.Log10(200), fixedEnds.Maximum, 12);

        Assert.Equal(new AxisScale(-2, 4, 1), ChartRange.ResolveLog(Math.Log10(3), Math.Log10(30), new ChartRangeOptions(null, null, 0.05, 2000, false, true), 1));
        Assert.Equal(new AxisScale(-1, 0, 1), ChartRange.ResolveLog(2, 2, Options(maximum: 1), 1));
    }

    [Fact]
    public void OneValueSpansItsDecadeOrAStepOnEachSide()
    {
        Assert.Equal(new AxisScale(0, 1, 1), ChartRange.ResolveLog(Math.Log10(5), Math.Log10(5), Options(), 1));
        Assert.Equal(new AxisScale(0, 2, 1), ChartRange.ResolveLog(1, 1, Options(), 1));

        var plain = ChartRange.ResolveLog(Math.Log10(5), Math.Log10(5), Options() with { Nice = false }, 1);
        Assert.Equal(Math.Log10(0.5), plain.Minimum, 12);
        Assert.Equal(Math.Log10(50), plain.Maximum, 12);
    }

    [Fact]
    public void LabelsThinFromOneTwoThreeFiveSevenToOneTwoFiveToEveryOtherPower()
    {
        var scale = new AxisScale(0, 2, 1);

        Assert.Equal([1, 2, 3, 5, 7, 10, 20, 30, 50, 70, 100], Ticks(scale, 10, 600, 40).Values);
        Assert.Equal([1, 2, 5, 10, 20, 50, 100], Ticks(scale, 10, 300, 40).Values);
        Assert.Equal([1, 10, 100], Ticks(scale, 10, 120, 40).Values);
        Assert.Equal([1, 100], Ticks(scale, 10, 60, 40).Values);
    }

    [Fact]
    public void TicksSitAtTheLogOfTheirValues()
    {
        var (ticks, values, _) = Ticks(new AxisScale(-2, 0, 1), 10, 300, 40);

        Assert.Equal([0.01, 0.02, 0.05, 0.1, 0.2, 0.5, 1], values);
        Assert.Equal(values.Select(static x => Math.Log10(x)), ticks, static (x, y) => Math.Abs(x - y) < 1e-12);
    }

    [Fact]
    public void AMaximumLabelCountLimitsTheLabels() =>
        Assert.Equal([0.01, 1, 100], Ticks(new AxisScale(-3, 3, 1), 10, 1000, 40, 4).Values);

    [Fact]
    public void FaintLinesFillTheOtherMultiplesOfTallDecades()
    {
        var (_, values, minor) = Ticks(new AxisScale(0, 1, 1), 10, 80, 40);
        Assert.Equal([1, 10], values);
        Assert.Equal(Enumerable.Range(2, 8).Select(static x => Math.Log10(x)), minor);

        var (_, labeled, between) = Ticks(new AxisScale(0, 1, 1), 10, 300, 40);
        Assert.Equal([1, 2, 3, 5, 7, 10], labeled);
        Assert.Equal([Math.Log10(4), Math.Log10(6), Math.Log10(8), Math.Log10(9)], between);

        Assert.Empty(Ticks(new AxisScale(0, 2, 1), 10, 70, 40).Minor);
    }

    [Fact]
    public void ABinaryAxisLabelsThePowersOfTwoWithoutFaintLines()
    {
        var step = Math.Log10(2);
        var (ticks, values, minor) = Ticks(new AxisScale(0, 3 * step, step), 2, 300, 40);

        Assert.Equal([1, 2, 4, 8], values);
        Assert.Equal([0, step, 2 * step, 3 * step], ticks, static (x, y) => Math.Abs(x - y) < 1e-12);
        Assert.Empty(minor);
    }

    [Fact]
    public void ANarrowRangeWithoutTwoPowersFallsBackToLinearTicks()
    {
        List<double> ticks = [];
        List<double> values = [];
        List<double> minor = [];

        var interval = LogScale.Ticks(new AxisScale(Math.Log10(2.1), Math.Log10(2.9), 1), 10, 200, 40, null, ticks, values, minor);

        Assert.Equal(0.2, interval, 12);
        Assert.Equal([2.2, 2.4, 2.6, 2.8], values, static (x, y) => Math.Abs(x - y) < 1e-12);
        Assert.Equal(values.Select(static x => Math.Log10(x)), ticks, static (x, y) => Math.Abs(x - y) < 1e-12);
        Assert.Equal(0, LogScale.Ticks(new AxisScale(0, 2, 1), 10, 200, 40, null, ticks, values, minor));
    }

    [Theory]
    [InlineData(60, null, new[] { 10d }, 0)]
    [InlineData(80, null, new[] { 10d }, 0)]
    [InlineData(600, 1, new[] { 10d }, 0)]
    [InlineData(600, 2, new[] { 10d }, 0)]
    [InlineData(120, null, new[] { 10d, 20d, 30d }, 10)]
    public void ANarrowRangeTakesLinearTicksOnlyWhenTheyAreMoreThanItsPowers(double length, int? count, double[] expected, double interval)
    {
        List<double> ticks = [];
        List<double> values = [];
        List<double> minor = [];

        Assert.Equal(interval, LogScale.Ticks(new AxisScale(Math.Log10(3.2), Math.Log10(31), 1), 10, length, 40, count, ticks, values, minor), 12);
        Assert.Equal(expected, values, static (x, y) => Math.Abs(x - y) < 1e-12);
        Assert.Equal(values.Select(static x => Math.Log10(x)), ticks, static (x, y) => Math.Abs(x - y) < 1e-12);
    }

    [Fact]
    public void LinearTicksThatMissTheRangeTakeAFinerInterval()
    {
        List<double> ticks = [];
        List<double> values = [];
        List<double> minor = [];

        Assert.Equal(0.5, LogScale.Ticks(new AxisScale(Math.Log10(2.1), Math.Log10(2.9), 1), 10, 40, 40, null, ticks, values, minor), 12);
        Assert.Equal([2.5], values, static (x, y) => Math.Abs(x - y) < 1e-12);
        Assert.Equal(Math.Log10(2.5), Assert.Single(ticks), 12);
    }

    [Theory]
    [InlineData(0.02, 10, 0.01)]
    [InlineData(1000, 10, 1000)]
    [InlineData(50000, 10, 10000)]
    [InlineData(0.125, 2, 0.001)]
    [InlineData(0.015625, 2, 0.0001)]
    [InlineData(1024, 2, 10)]
    public void ALabelIsWrittenWithTheDigitsOfItsOwnDecade(double value, int logBase, double expected) =>
        Assert.Equal(expected, LogScale.LabelStep(value, logBase));

    private static ChartRangeOptions Options(double? minimum = null, double? maximum = null) => new(minimum, maximum, null, null, false, true);

    private static (List<double> Ticks, List<double> Values, List<double> Minor) Ticks(AxisScale scale, int logBase, double length, double spacing, int? count = null)
    {
        List<double> ticks = [];
        List<double> values = [];
        List<double> minor = [];
        LogScale.Ticks(scale, logBase, length, spacing, count, ticks, values, minor);
        return (ticks, values, minor);
    }
}
