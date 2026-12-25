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
    public void ARangeWithoutNiceEndsAndOneDivisionKeepsATickInside()
    {
        var scale = ChartRange.Resolve(0.6, 0.9, Options() with { Nice = false }, 1);
        var ticks = new List<double>();
        TickGenerator.Numeric(scale, ticks);

        Assert.Equal(new AxisScale(0.6, 0.9, 0.25), scale);
        Assert.Equal([0.75], ticks);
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

    [Fact]
    public void AlignedTicksOnAnIrregularStepAcrossZeroMeetZeroExactly()
    {
        var primary = new AxisScale(0, 90, 10);
        var secondary = ChartRange.ResolveAligned(-1, 2, Options(-1, 2), primary);
        var ticks = new List<double>();

        TickGenerator.Aligned(primary, [0, 10, 20, 30, 40, 50, 60, 70, 80, 90], secondary, ticks);

        Assert.Equal(1.0 / 3, secondary.Interval, 15);
        Assert.Equal(0, ticks[3]);
        Assert.DoesNotContain(ticks, CompactNumberFormat.NeedsExponent);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData(0.3, null)]
    [InlineData(null, 0.3)]
    public void ASpanBelowThePrecisionOfTheValuesIsASingleValue(double? minimum, double? maximum)
    {
        var options = Options(minimum, maximum);

        Assert.Equal(ChartRange.Resolve(0.3, 0.3, options, 5), ChartRange.Resolve(0.3, 0.1 + 0.2, options, 5));
        Assert.Equal(ChartRange.ResolveAligned(0.3, 0.3, options, Primary), ChartRange.ResolveAligned(0.3, 0.1 + 0.2, options, Primary));
    }

    [Fact]
    public void ASpanTooSmallForAStepIsASingleValue()
    {
        var scale = ChartRange.Resolve(1e-299, 1.00000001e-299, Options(), 5);

        Assert.True(scale.Maximum - scale.Minimum > 1e-300);
    }

    [Fact]
    public void ASpanAboveThePrecisionOfTheValuesIsKept()
    {
        var scale = ChartRange.Resolve(1, 1 + 1e-11, Options() with { Nice = false }, 5);

        Assert.Equal((1, 1 + 1e-11), (scale.Minimum, scale.Maximum));
    }

    [Fact]
    public void AGivenEndNextToTheLastValueKeepsTheOtherEndAway()
    {
        Assert.Equal(ChartRange.Resolve(0.1, 0.3, Options(0.3), 5), ChartRange.Resolve(0.1, 0.1 + 0.2, Options(0.3), 5));
        Assert.Equal(ChartRange.Resolve(0.1 + 0.2, 1, Options(maximum: 0.1 + 0.2), 5), ChartRange.Resolve(0.3, 1, Options(maximum: 0.1 + 0.2), 5));
    }

    [Fact]
    public void TwoGivenEndsAreKeptHoweverNearTheyAre()
    {
        var scale = ChartRange.Resolve(0, 1, Options(0.3, 0.1 + 0.2), 5);

        Assert.Equal((0.3, 0.1 + 0.2), (scale.Minimum, scale.Maximum));
    }

    [Theory]
    [InlineData(1e-310, 0)]
    [InlineData(1.7e308, 1e300)]
    public void EndsThatTheStepsCannotReachAreLimited(double value, double limited)
    {
        Assert.Equal(ChartRange.Resolve(-limited, limited, Options(), 5), ChartRange.Resolve(-value, value, Options(), 5));
        Assert.Equal(ChartRange.Resolve(0, 0, Options(-limited), 5), ChartRange.Resolve(0, 0, Options(-value), 5));
        Assert.Equal(ChartRange.Resolve(0, 0, Options(maximum: limited), 5), ChartRange.Resolve(0, 0, Options(maximum: value), 5));
        Assert.Equal(ChartRange.Resolve(0, 0, Options() with { SoftMinimum = -limited, SoftMaximum = limited }, 5), ChartRange.Resolve(0, 0, Options() with { SoftMinimum = -value, SoftMaximum = value }, 5));
    }

    [Fact]
    public void AnEndOfTheLogarithmicAxisIsNotLimited()
    {
        var scale = ChartRange.ResolveLog(-320, 305, Options(1e-310, 1e305), 1);

        Assert.Equal(-310, scale.Minimum, 6);
        Assert.Equal(305, scale.Maximum, 6);
    }

    private static ChartRangeOptions Options(double? minimum = null, double? maximum = null) => new(minimum, maximum, null, null, false, true);
}
