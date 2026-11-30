namespace MusselChart;

using MusselChart.Internal;

public sealed class ChartRangeTests
{
    private static readonly AxisScale Primary = new(15, 35, 5);

    [Fact]
    public void AnAlignedRangeGrowsToANiceStepThatMeetsTheTicksOfTheValueAxis()
    {
        Assert.Equal(new AxisScale(40, 120, 20), ChartRange.ResolveAligned(45, 85, Options(), Primary));
    }

    [Fact]
    public void AnAlignedRangeWithBothEndsSplitsThemIntoTheStepsOfTheValueAxis()
    {
        Assert.Equal(new AxisScale(0, 100, 25), ChartRange.ResolveAligned(45, 85, Options(0, 100), Primary));
    }

    [Fact]
    public void AnAlignedRangeWithOneEndGrowsFromItByANiceStep()
    {
        Assert.Equal(new AxisScale(0, 100, 25), ChartRange.ResolveAligned(45, 85, Options(0), Primary));
        Assert.Equal(new AxisScale(20, 100, 20), ChartRange.ResolveAligned(30, 85, Options(maximum: 100), Primary));
    }

    [Fact]
    public void AnAlignedRangeWithoutNiceRangeSplitsTheValues()
    {
        Assert.Equal(new AxisScale(45, 85, 10), ChartRange.ResolveAligned(45, 85, Options() with { Nice = false }, Primary));
    }

    [Fact]
    public void AlignedTicksSitAtTheHeightsOfTheTicksOfTheValueAxis()
    {
        var ticks = new List<double>();

        TickGenerator.Aligned(Primary, [15, 20, 25, 30, 35], new AxisScale(0, 100, 25), ticks);
        Assert.Equal([0, 25, 50, 75, 100], ticks);

        TickGenerator.Aligned(new AxisScale(0, 0.3, 0.1), [0, 0.1, 0.2, 0.3], new AxisScale(0, 9, 3), ticks);
        Assert.Equal([0, 3, 6, 9], ticks);
    }

    private static ChartRangeOptions Options(double? minimum = null, double? maximum = null) => new(minimum, maximum, null, null, false, true);
}
