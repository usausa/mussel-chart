namespace MusselChart;

using MusselChart.Internal;

public sealed class StatDeltaTests
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("en-US");

    [Fact]
    public void APercentIsComputedFromThePreviousValue()
    {
        var delta = Create(108.2, 100);

        Assert.Equal(new StatDelta("+8.2%", 1, StatDeltaTone.Good), delta);
    }

    [Fact]
    public void ADecreaseIsGoodWhenAnIncreaseIsNot()
    {
        Assert.Equal(new StatDelta("-10.0%", -1, StatDeltaTone.Good), Create(90, 100, increaseIsGood: false));
        Assert.Equal(new StatDelta("+10.0%", 1, StatDeltaTone.Bad), Create(110, 100, increaseIsGood: false));
    }

    [Fact]
    public void APercentUsesTheSizeOfANegativeBase()
    {
        Assert.Equal(new StatDelta("+50.0%", 1, StatDeltaTone.Good), Create(-50, -100));
    }

    [Theory]
    [InlineData(10, 0d, ChartDeltaMode.Percent)]
    [InlineData(10, null, ChartDeltaMode.Percent)]
    [InlineData(10, null, ChartDeltaMode.Absolute)]
    [InlineData(10, Double.NaN, ChartDeltaMode.Percent)]
    [InlineData(10, Double.PositiveInfinity, ChartDeltaMode.Absolute)]
    [InlineData(Double.NaN, 10d, ChartDeltaMode.Percent)]
    [InlineData(Double.MaxValue, -Double.MaxValue, ChartDeltaMode.Absolute)]
    public void ThereIsNoDeltaWithoutAComparableBase(double value, double? previous, ChartDeltaMode mode)
    {
        Assert.False(Create(value, previous, mode: mode).IsVisible);
    }

    [Fact]
    public void AnAbsoluteDeltaIsACompactNumber()
    {
        Assert.Equal("+1,200", Create(1500, 300, mode: ChartDeltaMode.Absolute).Text);
        Assert.Equal("+12.3K", Create(12345, 0, mode: ChartDeltaMode.Absolute).Text);
        Assert.Equal("-0.5", Create(1, 1.5, mode: ChartDeltaMode.Absolute).Text);
    }

    [Fact]
    public void AChangeThatRoundsToZeroIsNeutral()
    {
        Assert.Equal(new StatDelta("0.0%", 0, StatDeltaTone.Neutral), Create(100.04, 100));
        Assert.Equal(new StatDelta("0", 0, StatDeltaTone.Neutral), Create(10, 10, mode: ChartDeltaMode.Absolute));
    }

    [Fact]
    public void ASmallAbsoluteChangeKeepsItsSign()
    {
        Assert.Equal(new StatDelta("+0.001", 1, StatDeltaTone.Good), Create(10.001, 10, mode: ChartDeltaMode.Absolute));
    }

    [Fact]
    public void AGivenDeltaWinsOverThePreviousValue()
    {
        Assert.Equal(new StatDelta("+5.0%", 1, StatDeltaTone.Good), Create(10, 100, delta: 0.05));
        Assert.Equal(new StatDelta("-3", -1, StatDeltaTone.Bad), Create(10, 100, delta: -3, mode: ChartDeltaMode.Absolute));
        Assert.False(Create(10, 100, delta: Double.NaN).IsVisible);
    }

    [Theory]
    [InlineData("+0.00%;-0.00%", "+0.04%")]
    [InlineData("{0:P2} up", "0.04% up")]
    public void AFormatIsUsedAsGivenWithTheSignOfTheNumber(string format, string expected)
    {
        Assert.Equal(new StatDelta(expected, 1, StatDeltaTone.Good), Create(100.04, 100, format: format));
    }

    [Fact]
    public void TheDefaultFormatWritesTheSignsOfTheCulture()
    {
        var culture = CultureInfo.GetCultureInfo("sv-SE");

        Assert.Equal(culture.NumberFormat.NegativeSign + 0.1.ToString("P1", culture), StatDelta.Create(90, 100, null, ChartDeltaMode.Percent, null, true, culture).Text);
    }

    private static StatDelta Create(double value, double? previous, double? delta = null, ChartDeltaMode mode = ChartDeltaMode.Percent, string? format = null, bool increaseIsGood = true) =>
        StatDelta.Create(value, previous, delta, mode, format, increaseIsGood, Culture);
}
