namespace MusselChart.Internal;

internal static class LogScale
{
    public const double Floor = -400;

    public const double MinorDecadeLength = 36;

    private const double Tolerance = 1e-9;

    private const int MaxExponents = 4096;

    private const int BinaryLabelDigits = 3;

    private static readonly double BinaryStep = Math.Log10(2);

    private static readonly int[] Ones = [1];

    private static readonly int[] OneTwoFive = [1, 2, 5];

    private static readonly int[] OneToSeven = [1, 2, 3, 5, 7];

    public static double Coordinate(double value) => value switch
    {
        > 0 => Math.Log10(value),
        Double.NaN => Double.NaN,
        _ => Floor
    };

    public static void Include(double value, bool log, ref double minimum, ref double maximum)
    {
        if (log)
        {
            if (!(value > 0))
            {
                return;
            }

            value = Math.Log10(value);
        }

        minimum = Math.Min(minimum, value);
        maximum = Math.Max(maximum, value);
    }

    public static double Step(int logBase) => logBase == 2 ? BinaryStep : 1;

    public static double LabelStep(double value, int logBase)
    {
        var exponent = (int)Math.Floor(Math.Log10(value) + Tolerance);
        return Scale(1, logBase == 2 ? exponent - BinaryLabelDigits + 1 : exponent);
    }

    public static double Ticks(in AxisScale scale, int logBase, double length, double spacing, int? maxLabelCount, List<double> ticks, List<double> values, List<double> minor)
    {
        ticks.Clear();
        values.Clear();
        minor.Clear();
        var span = scale.Maximum - scale.Minimum;
        if (!(span > 0) || !(length > 0))
        {
            return 0;
        }

        var binary = logBase == 2;
        var step = Step(logBase);
        var decade = length / span;
        var first = (int)Math.Floor((scale.Minimum / step) + Tolerance);
        var last = (int)Math.Ceiling((scale.Maximum / step) - Tolerance);
        if (last - first > MaxExponents)
        {
            return 0;
        }

        var (multiples, every) = Choose(scale, binary, first, last, decade * step, spacing, maxLabelCount);
        Collect(scale, binary, first, last, multiples, every, ticks, values);
        var interval = (ticks.Count < 2) && (span < step) ? Linear(scale, length, spacing, maxLabelCount, ticks, values) : 0;
        if (binary || (decade < MinorDecadeLength))
        {
            return interval;
        }

        for (var exponent = first; exponent <= last; exponent++)
        {
            for (var multiple = 1; multiple <= 9; multiple++)
            {
                var coordinate = exponent + Math.Log10(multiple);
                if ((coordinate >= scale.Minimum - Tolerance) && (coordinate <= scale.Maximum + Tolerance) && !Contains(ticks, coordinate))
                {
                    minor.Add(coordinate);
                }
            }
        }

        return interval;
    }

    private static (int[] Multiples, int Every) Choose(in AxisScale scale, bool binary, int first, int last, double unit, double spacing, int? maxLabelCount)
    {
        if (!binary)
        {
            if (Fits(scale, binary, first, last, OneToSeven, 1, unit * Math.Log10(7d / 5), spacing, maxLabelCount))
            {
                return (OneToSeven, 1);
            }

            if (Fits(scale, binary, first, last, OneTwoFive, 1, unit * Math.Log10(2), spacing, maxLabelCount))
            {
                return (OneTwoFive, 1);
            }
        }

        var every = 1;
        while ((every <= last - first) && !Fits(scale, binary, first, last, Ones, every, unit * every, spacing, maxLabelCount))
        {
            every++;
        }

        return (Ones, every);
    }

    private static bool Fits(in AxisScale scale, bool binary, int first, int last, int[] multiples, int every, double gap, double spacing, int? maxLabelCount)
    {
        if (maxLabelCount is not { } limit)
        {
            return gap >= spacing;
        }

        var count = 0;
        for (var exponent = first; exponent <= last; exponent++)
        {
            if (Modulo(exponent, every) != 0)
            {
                continue;
            }

            foreach (var multiple in multiples)
            {
                var coordinate = Place(exponent, multiple, binary);
                count += (coordinate >= scale.Minimum - Tolerance) && (coordinate <= scale.Maximum + Tolerance) ? 1 : 0;
            }
        }

        return count <= Math.Max(limit, 1);
    }

    private static void Collect(in AxisScale scale, bool binary, int first, int last, int[] multiples, int every, List<double> ticks, List<double> values)
    {
        for (var exponent = first; exponent <= last; exponent++)
        {
            if (Modulo(exponent, every) != 0)
            {
                continue;
            }

            foreach (var multiple in multiples)
            {
                var coordinate = Place(exponent, multiple, binary);
                if ((coordinate >= scale.Minimum - Tolerance) && (coordinate <= scale.Maximum + Tolerance) && (ticks.Count < TickGenerator.MaxTickCount))
                {
                    ticks.Add(coordinate);
                    values.Add(binary ? Math.ScaleB(1d, exponent) : Scale(multiple, exponent));
                }
            }
        }
    }

    private static double Linear(in AxisScale scale, double length, double spacing, int? maxLabelCount, List<double> ticks, List<double> values)
    {
        var found = ticks.Count;
        var logTick = found > 0 ? ticks[0] : 0;
        var logValue = found > 0 ? values[0] : 0;
        ticks.Clear();
        values.Clear();
        var low = Math.Pow(10, scale.Minimum);
        var high = Math.Pow(10, scale.Maximum);
        var interval = NiceScale.Create(low, high, TickGenerator.GetMaxDivisions(length, spacing, maxLabelCount), false, false).Interval;
        TickGenerator.Numeric(new AxisScale(low, high, interval), values);

        if ((found > 0) && (values.Count <= found))
        {
            values.Clear();
            values.Add(logValue);
            ticks.Add(logTick);
            return 0;
        }

        foreach (var value in values)
        {
            ticks.Add(Math.Log10(value));
        }

        return interval;
    }

    private static double Place(int exponent, int multiple, bool binary) => binary ? exponent * BinaryStep : exponent + Math.Log10(multiple);

    private static double Scale(int multiple, int exponent) => exponent >= 0 ? multiple * Math.Pow(10, exponent) : multiple / Math.Pow(10, -exponent);

    private static int Modulo(int value, int divisor) => ((value % divisor) + divisor) % divisor;

    private static bool Contains(List<double> ticks, double coordinate)
    {
        foreach (var tick in ticks)
        {
            if (Math.Abs(tick - coordinate) <= Tolerance)
            {
                return true;
            }
        }

        return false;
    }
}
