namespace MusselChart;

using MusselChart.Internal;

public sealed class CompactNumberFormatTests
{
    [Theory]
    [InlineData(0, "0")]
    [InlineData(0.004, "0.004")]
    [InlineData(1234.567, "1,234.57")]
    [InlineData(2.675, "2.68")]
    [InlineData(1.005, "1.01")]
    [InlineData(-2.675, "-2.68")]
    [InlineData(12350, "12.4K")]
    [InlineData(-12350, "-12.4K")]
    [InlineData(9999.999, "10,000")]
    [InlineData(12345, "12.3K")]
    [InlineData(99995, "100K")]
    [InlineData(999499, "999K")]
    [InlineData(999999, "1M")]
    [InlineData(-999999, "-1M")]
    [InlineData(1234567, "1.23M")]
    [InlineData(999999999, "1B")]
    [InlineData(1e15, "1,000T")]
    [InlineData(1e33, "1,000,000,000,000,000,000,000T")]
    [InlineData(1e34, "10,000,000,000,000,000,000,000T")]
    public void CompactNumbersCarryIntoTheNextUnit(double value, string expected) =>
        Assert.Equal(expected, CompactNumberFormat.Format(value, CultureInfo.GetCultureInfo("en-US")));

    [Theory]
    [InlineData(0.003, "0.003")]
    [InlineData(0.0123, "0.0123")]
    [InlineData(0.456, "0.456")]
    [InlineData(0.12345, "0.123")]
    [InlineData(-0.0123, "-0.0123")]
    [InlineData(0.0004565, "0.000457")]
    [InlineData(0.9996, "1")]
    [InlineData(0.000001, "0.000001")]
    [InlineData(0.0000012345, "0.00000123")]
    [InlineData(1.23e-7, "1.23e-7")]
    [InlineData(-1.235e-7, "-1.24e-7")]
    [InlineData(1e-7, "1e-7")]
    [InlineData(9.996e-7, "1e-6")]
    [InlineData(5e-324, "5e-324")]
    public void NumbersBelowOneKeepThreeSignificantDigitsAndTinyOnesTakeAnExponent(double value, string expected) =>
        Assert.Equal(expected, CompactNumberFormat.Format(value, CultureInfo.GetCultureInfo("en-US")));

    [Fact]
    public void TheMantissaTakesTheDecimalSeparatorOfTheCulture()
    {
        var culture = CultureInfo.GetCultureInfo("de-DE");

        Assert.Equal("0,0123", CompactNumberFormat.Format(0.0123, culture));
        Assert.Equal("1,23e-7", CompactNumberFormat.Format(1.23e-7, culture));
    }

    [Theory]
    [InlineData(1234567880, 20, "1.23456788B")]
    [InlineData(1234567900, 20, "1.2345679B")]
    [InlineData(20.002, 0.002, "20.002")]
    [InlineData(20.01, 0.002, "20.01")]
    [InlineData(0.002, 0.002, "0.002")]
    [InlineData(999500, 500, "999.5K")]
    [InlineData(102500000, 2500000, "102.5M")]
    [InlineData(-1500000, 500000, "-1.5M")]
    [InlineData(20.003666666666667, 0.0026666666666666666, "20.004")]
    [InlineData(0.36666666666666664, 0.26666666666666666, "0.37")]
    public void AxisNumbersKeepTheDecimalsOfTheirInterval(double value, double step, string expected) =>
        Assert.Equal(expected, CompactNumberFormat.Format(value, step, CultureInfo.GetCultureInfo("en-US")));

    [Theory]
    [InlineData(1e-18, 1e-18, "1e-18")]
    [InlineData(1e-16, 1e-16, "1e-16")]
    [InlineData(-5e-16, 1e-16, "-5e-16")]
    [InlineData(2e-7, 2e-7, "2e-7")]
    [InlineData(1.23456e-7, 1.23456e-7, "1.23e-7")]
    [InlineData(1.002e-7, 2e-10, "1.002e-7")]
    [InlineData(9.9996e-7, 1e-10, "1e-6")]
    [InlineData(0, 1e-16, "0")]
    [InlineData(0.000001, 5e-7, "0.000001")]
    public void AxisNumbersBelowAMillionthTakeAnExponentWithTheDecimalsOfTheirInterval(double value, double step, string expected) =>
        Assert.Equal(expected, CompactNumberFormat.Format(value, step, CultureInfo.GetCultureInfo("en-US")));

    [Theory]
    [InlineData(0, 20)]
    [InlineData(20, 20)]
    [InlineData(-25, 25)]
    [InlineData(0.2, 0.2)]
    [InlineData(0.75, 0.25)]
    [InlineData(2000, 2000)]
    [InlineData(10000, 2000)]
    [InlineData(12500, 2500)]
    [InlineData(500000, 500000)]
    [InlineData(1500000, 500000)]
    [InlineData(2e9, 5e8)]
    [InlineData(1e15, 2e14)]
    [InlineData(66.666666666666671, 33.333333333333336)]
    public void AxisNumbersOfAnOrdinaryIntervalAreWrittenAsBefore(double value, double step)
    {
        var culture = CultureInfo.GetCultureInfo("en-US");

        Assert.Equal(CompactNumberFormat.Format(value, culture), CompactNumberFormat.Format(value, step, culture));
    }
}
