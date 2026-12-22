namespace MusselChart.Internal;

using System.Globalization;

internal readonly record struct StatDelta(string? Text, int Direction, StatDeltaTone Tone)
{
    private const string PercentFormat = "P1";

    public bool IsVisible => Text is not null;

    public static StatDelta Create(double value, double? previous, double? delta, ChartDeltaMode mode, string? format, bool increaseIsGood, CultureInfo culture)
    {
        if (!Double.IsFinite(value) || ((delta ?? Compute(value, previous, mode)) is not { } amount) || !Double.IsFinite(amount))
        {
            return default;
        }

        var formatted = !String.IsNullOrEmpty(format);
        var direction = formatted ? Math.Sign(amount) : GetDisplayedSign(amount, mode);
        var tone = direction == 0 ? StatDeltaTone.Neutral : (direction > 0) == increaseIsGood ? StatDeltaTone.Good : StatDeltaTone.Bad;
        var text = formatted ? ChartFormat.Value(amount, format, null, culture) : FormatDefault(amount, direction, mode, culture);
        return new StatDelta(text, direction, tone);
    }

    private static double? Compute(double value, double? previous, ChartDeltaMode mode)
    {
        if ((previous is not { } baseline) || !Double.IsFinite(baseline))
        {
            return null;
        }

        if (mode == ChartDeltaMode.Absolute)
        {
            return value - baseline;
        }

        return baseline != 0 ? (value - baseline) / Math.Abs(baseline) : null;
    }

    private static int GetDisplayedSign(double amount, ChartDeltaMode mode) =>
        (mode == ChartDeltaMode.Percent) && (Math.Round(Math.Abs(amount) * 100, 1, MidpointRounding.AwayFromZero) == 0) ? 0 : Math.Sign(amount);

    private static string FormatDefault(double amount, int direction, ChartDeltaMode mode, CultureInfo culture)
    {
        var magnitude = Math.Abs(amount);
        var text = mode == ChartDeltaMode.Percent ? magnitude.ToString(PercentFormat, culture) : CompactNumberFormat.Format(magnitude, culture);
        return direction switch
        {
            > 0 => String.Concat(culture.NumberFormat.PositiveSign, text),
            < 0 => String.Concat(culture.NumberFormat.NegativeSign, text),
            _ => text
        };
    }
}
