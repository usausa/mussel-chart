namespace MusselChart.Internal;

internal readonly record struct ChartRangeOptions(double? Minimum, double? Maximum, double? SoftMinimum, double? SoftMaximum, bool IncludeZero, bool Nice);

internal static class ChartRange
{
    private const int MaxIterations = 64;

    private const double LogMinimum = 0;

    private const double LogMaximum = 2;

    private const double Limit = 1e300;

    private const double Epsilon = 1e-300;

    private const double MinimumSpan = 1e-290;

    private const double RelativeSpan = 1e-12;

    public static AxisScale Resolve(double minimum, double maximum, in ChartRangeOptions options, int divisions)
    {
        var (low, high, fixedMinimum, fixedMaximum) = GetBounds(minimum, maximum, options);
        return NiceScale.Create(low, high, divisions, options.Nice && (fixedMinimum is null), options.Nice && (fixedMaximum is null));
    }

    public static AxisScale ResolveAligned(double minimum, double maximum, in ChartRangeOptions options, in AxisScale primary)
    {
        var (low, high, fixedMinimum, fixedMaximum) = GetBounds(minimum, maximum, options);
        var steps = SnapIndex((primary.Maximum - primary.Minimum) / primary.Interval);
        if (!Double.IsFinite(steps) || (steps <= 0))
        {
            return new AxisScale(low, high, high - low);
        }

        if (((fixedMinimum is not null) && (fixedMaximum is not null)) || !options.Nice)
        {
            return new AxisScale(low, high, (high - low) / steps);
        }

        if (fixedMinimum is not null)
        {
            var step = NiceScale.Step((high - low) / steps);
            return new AxisScale(low, low + (step * steps), step);
        }

        if (fixedMaximum is not null)
        {
            var step = NiceScale.Step((high - low) / steps);
            return new AxisScale(high - (step * steps), high, step);
        }

        var offset = SnapIndex((NiceScale.Ceiling(primary.Minimum, primary.Interval) - primary.Minimum) / primary.Interval);
        var interval = NiceScale.Step((high - low) / steps);
        for (var i = 0; i < MaxIterations; i++)
        {
            var index = Math.Floor((low / interval) + offset + NiceScale.Tolerance);
            var end = NiceScale.Multiple(index - offset + steps, interval);
            if (end >= high - (interval * NiceScale.Tolerance))
            {
                return new AxisScale(NiceScale.Multiple(index - offset, interval), end, interval);
            }

            interval = NiceScale.NextStep(interval);
        }

        return new AxisScale(low, high, (high - low) / steps);
    }

    public static AxisScale ResolveLog(double minimum, double maximum, in ChartRangeOptions options, double step)
    {
        if (!Double.IsFinite(minimum) || !Double.IsFinite(maximum))
        {
            minimum = LogMinimum;
            maximum = LogMaximum;
        }

        if (Positive(options.SoftMinimum) is { } softMinimum)
        {
            minimum = Math.Min(minimum, Math.Log10(softMinimum));
        }

        if (Positive(options.SoftMaximum) is { } softMaximum)
        {
            maximum = Math.Max(maximum, Math.Log10(softMaximum));
        }

        var (fixedMinimum, fixedMaximum) = FixedEnds(Positive(options.Minimum), Positive(options.Maximum));
        var low = fixedMinimum is { } start ? Math.Log10(start) : options.Nice ? NiceScale.Floor(minimum, step) : minimum;
        var high = fixedMaximum is { } end ? Math.Log10(end) : options.Nice ? NiceScale.Ceiling(maximum, step) : maximum;
        if (high <= low)
        {
            if (fixedMaximum is not null)
            {
                low = high - step;
            }
            else if (fixedMinimum is not null)
            {
                high = low + step;
            }
            else
            {
                low -= step;
                high += step;
            }
        }

        return new AxisScale(low, high, step);
    }

    public static (double? Minimum, double? Maximum) FixedEnds(double? minimum, double? maximum)
    {
        var low = Finite(minimum);
        var high = Finite(maximum);
        return (low is { } start) && (high is { } end) && !(end > start) ? (null, null) : (low, high);
    }

    public static bool HasSpan(double minimum, double maximum) =>
        (maximum - minimum) > Math.Max(MinimumSpan, Math.Max(Math.Abs(minimum), Math.Abs(maximum)) * RelativeSpan);

    public static double Above(double end) => end + 1 > end ? end + 1 : end + GetGap(end);

    public static double Below(double end) => end - 1 < end ? end - 1 : end - GetGap(end);

    public static (double Minimum, double Maximum) Pad(double minimum, double maximum, double padding, double length)
    {
        if ((padding <= 0) || !(length > padding * 2) || !Double.IsFinite(minimum) || !Double.IsFinite(maximum))
        {
            return (minimum, maximum);
        }

        var extra = (maximum - minimum) / (1 - (padding * 2 / length)) * padding / length;
        return (minimum - extra, maximum + extra);
    }

    private static (double Low, double High, double? FixedMinimum, double? FixedMaximum) GetBounds(double minimum, double maximum, in ChartRangeOptions options)
    {
        if (!Double.IsFinite(minimum) || !Double.IsFinite(maximum))
        {
            minimum = 0;
            maximum = 1;
        }

        minimum = Clamp(minimum);
        maximum = Clamp(maximum);
        if (options.IncludeZero)
        {
            minimum = Math.Min(minimum, 0);
            maximum = Math.Max(maximum, 0);
        }

        if (Limited(options.SoftMinimum) is { } softMinimum)
        {
            minimum = Math.Min(minimum, softMinimum);
        }

        if (Limited(options.SoftMaximum) is { } softMaximum)
        {
            maximum = Math.Max(maximum, softMaximum);
        }

        if (!HasSpan(minimum, maximum))
        {
            var delta = Math.Abs(maximum) > 0 ? Math.Abs(maximum) * 0.1 : 1;
            minimum -= options.IncludeZero ? 0 : delta;
            maximum += delta;
        }

        var (fixedMinimum, fixedMaximum) = FixedEnds(Limited(options.Minimum), Limited(options.Maximum));
        minimum = fixedMinimum ?? minimum;
        maximum = fixedMaximum ?? maximum;
        if (((fixedMinimum is null) != (fixedMaximum is null)) && !HasSpan(minimum, maximum))
        {
            if (fixedMaximum is null)
            {
                maximum = Above(minimum);
            }
            else
            {
                minimum = Below(maximum);
            }
        }

        return (minimum, maximum, fixedMinimum, fixedMaximum);
    }

    private static double Clamp(double value) => Math.Abs(value) < Epsilon ? 0 : Math.Clamp(value, -Limit, Limit);

    private static double? Limited(double? value) => Finite(value) is { } number ? Clamp(number) : null;

    private static double? Finite(double? value) => (value is { } number) && Double.IsFinite(number) ? number : null;

    private static double? Positive(double? value) => (value is { } number) && Double.IsFinite(number) && (number > 0) ? number : null;

    private static double SnapIndex(double value)
    {
        var index = Math.Round(value);
        return Math.Abs(value - index) <= NiceScale.Tolerance ? index : value;
    }

    private static double GetGap(double end)
    {
        var magnitude = Math.Abs(end);
        return Math.Min(magnitude * 0.1, Double.MaxValue - magnitude);
    }
}
