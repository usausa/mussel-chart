namespace MusselChart.Internal;

using System.Globalization;

internal enum ChartSeriesKind
{
    Line,
    Area,
    Bar,
    RangeBar,
    RangeArea,
    Scatter,
    Bubble
}

internal enum ChartXKind
{
    Time,
    Number,
    Category
}

internal readonly record struct ChartPointData(long Ticks, double Number, string? Category, double Value, double Low, double Size)
{
    public double ColorValue => Low;
}

internal readonly record struct SeriesSelectors(Delegate? X, Delegate? XValue, Delegate? Category)
{
    public Delegate? Y { get; init; }

    public Delegate? Low { get; init; }

    public Delegate? High { get; init; }

    public Delegate? Size { get; init; }

    public Delegate? ColorValue { get; init; }
}

internal sealed record SeriesOptions(
    string? Title,
    string? Color,
    bool IsVisible,
    bool LegendVisible,
    string? ValueFormat,
    Func<double, string>? ValueFormatter,
    object? Source,
    ChartXKind XKind,
    double Thickness,
    double Opacity,
    string? Stack,
    bool Live)
{
    public ChartMarkerShape Shape { get; init; }

    public double MinSize { get; init; }

    public double MaxSize { get; init; }

    public bool SizeIncludesZero { get; init; }

    public IReadOnlyList<ChartThreshold>? Thresholds { get; init; }

    public ChartColorBy ColorBy { get; init; }

    public bool ConnectNulls { get; init; }

    public TimeSpan? MaxGap { get; init; }

    public SeriesSelectors Selectors { get; init; }

    public ChartAxisTarget YAxis { get; init; }

    public ChartLineInterpolation Interpolation { get; init; }

    public ChartVisibilityMode ShowMarkers { get; init; }

    public double MarkerSize { get; init; }

    public ChartFillMode? FillMode { get; init; }

    public IReadOnlyList<double>? DashPattern { get; init; }

    public bool Tracked { get; init; }
}

internal static class ChartTime
{
    private const long OffsetStep = TimeSpan.TicksPerDay * 7;

    private const long MaxOffsetSteps = 4096;

    public static long ToUtcTicks(DateTime value, TimeZoneInfo zone) => value.Kind switch
    {
        DateTimeKind.Utc => value.Ticks,
        DateTimeKind.Local => value.ToUniversalTime().Ticks,
        _ => Math.Clamp(value.Ticks - zone.GetUtcOffset(value).Ticks, 0, DateTime.MaxValue.Ticks)
    };

    public static (long? Start, long? End) FixedEnds(DateTime? minimum, DateTime? maximum, TimeZoneInfo zone)
    {
        long? start = minimum is { } low ? ToUtcTicks(low, zone) : null;
        long? end = maximum is { } high ? ToUtcTicks(high, zone) : null;
        return (start is { } first) && (end is { } last) && (last <= first) ? (null, null) : (start, end);
    }

    public static long ToZoneTicks(long utcTicks, TimeZoneInfo zone) =>
        utcTicks + OffsetOf(utcTicks, zone);

    public static long OffsetOf(long utcTicks, TimeZoneInfo zone) => zone.GetUtcOffset(new DateTime(Math.Clamp(utcTicks, 0, DateTime.MaxValue.Ticks), DateTimeKind.Utc)).Ticks;

    public static bool StartsDay(long utcTicks, TimeZoneInfo zone)
    {
        var offset = OffsetOf(utcTicks, zone);
        var before = OffsetOf(utcTicks - TimeSpan.TicksPerSecond, zone);
        var ticks = utcTicks + offset;
        return before != offset ? (utcTicks - 1 + before) / TimeSpan.TicksPerDay < ticks / TimeSpan.TicksPerDay : (ticks % TimeSpan.TicksPerDay) == 0;
    }

    public static void FindOffsetChanges(long start, long end, TimeZoneInfo zone, List<long> changes)
    {
        changes.Clear();
        if (end <= start)
        {
            return;
        }

        var step = Math.Max(OffsetStep, ((end - start) / MaxOffsetSteps) + 1);
        var (low, offset) = (start, OffsetOf(start, zone));
        while (low < end)
        {
            var high = end - low > step ? low + step : end;
            var next = OffsetOf(high, zone);
            if (next != offset)
            {
                changes.Add(FindOffsetChange(low, high, offset, zone));
            }

            (low, offset) = (high, next);
        }
    }

    private static long FindOffsetChange(long low, long high, long offset, TimeZoneInfo zone)
    {
        while (high - low > 1)
        {
            var middle = low + ((high - low) / 2);
            if (OffsetOf(middle, zone) == offset)
            {
                low = middle;
            }
            else
            {
                high = middle;
            }
        }

        return (high + (TimeSpan.TicksPerSecond / 2)) / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond;
    }
}

internal static class ChartFormat
{
    private static readonly string?[] WholePixels = new string?[4096];

    public static string Value(double value, string? format, Func<double, string>? formatter, CultureInfo culture)
    {
        if (formatter is not null)
        {
            return formatter(value);
        }

        if (String.IsNullOrEmpty(format))
        {
            return CompactNumberFormat.Format(value, culture);
        }

        return format.Contains('{', StringComparison.Ordinal) ? String.Format(culture, format, value) : value.ToString(format, culture);
    }

    public static double DashTotal(string? dash)
    {
        var text = dash.AsSpan();
        var total = 0d;
        var count = 0;
        foreach (var range in text.Split(' '))
        {
            if (Double.TryParse(text[range], CultureInfo.InvariantCulture, out var value))
            {
                total += value;
                count++;
            }
        }

        return count % 2 == 0 ? total : total * 2;
    }

    public static string? Dash(IEnumerable<double> pattern, double unit)
    {
        var builder = ChartStringBuilder.Rent();
        var total = 0d;
        foreach (var item in pattern)
        {
            var value = Double.IsFinite(item) && (item > 0) ? item * unit : 0;
            total += value;
            if (builder.Length > 0)
            {
                builder.Append(' ');
            }

            builder.Append(Pixel(value));
        }

        if (!(total > 0))
        {
            ChartStringBuilder.Return(builder);
            return null;
        }

        return ChartStringBuilder.ToStringAndReturn(builder);
    }

    public static string AxisValue(double value, double step, bool exponent, string? format, Func<double, string>? formatter, CultureInfo culture) =>
        (formatter is null) && String.IsNullOrEmpty(format) ? CompactNumberFormat.Format(value, step, exponent, culture) : Value(value, format, formatter, culture);

    public static string ScaleValue(double value, double step, bool exponent, string? format, Func<double, string>? formatter, CultureInfo culture) =>
        (formatter is null) && String.IsNullOrEmpty(format) ? CompactNumberFormat.FormatScale(value, step, exponent, culture) : Value(value, format, formatter, culture);

    public static (string? Format, Func<double, string>? Formatter) Pick(string? format, Func<double, string>? formatter, string? fallbackFormat, Func<double, string>? fallbackFormatter) =>
        (format is not null) || (formatter is not null) ? (format, formatter) : (fallbackFormat, fallbackFormatter);

    public static string Time(DateTime value, string? format, Func<DateTime, string>? formatter, string defaultFormat, CultureInfo culture)
    {
        if (formatter is not null)
        {
            return formatter(value);
        }

        if (String.IsNullOrEmpty(format))
        {
            return value.ToString(defaultFormat, CultureInfo.InvariantCulture);
        }

        return format.Contains('{', StringComparison.Ordinal) ? String.Format(culture, format, value) : value.ToString(format, culture);
    }

    public static bool IsDayFirst(CultureInfo culture)
    {
        var pattern = culture.DateTimeFormat.ShortDatePattern;
        var quote = '\0';
        for (var i = 0; i < pattern.Length; i++)
        {
            var c = pattern[i];
            if (quote != '\0')
            {
                if (c == quote)
                {
                    quote = '\0';
                }
            }
            else if (c is '\'' or '"')
            {
                quote = c;
            }
            else if (c == '\\')
            {
                i++;
            }
            else if (c is 'd' or 'M')
            {
                return c == 'd';
            }
        }

        return false;
    }

    public static string MergeClass(string own, IReadOnlyDictionary<string, object>? attributes) =>
        (attributes is not null) && attributes.TryGetValue("class", out var value) && (value is string { Length: > 0 } text) ? $"{own} {text}" : own;

    public static string Pixel(double value)
    {
        var whole = (int)value;
        if ((whole >= 0) && (whole < WholePixels.Length) && value.Equals(whole))
        {
            return WholePixels[whole] ??= whole.ToString(CultureInfo.InvariantCulture);
        }

        return value.ToString("0.#", CultureInfo.InvariantCulture);
    }

    public static string Coordinate(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    public static string Position(double value) => value.ToString("G9", CultureInfo.InvariantCulture);

    public static string Time(double seconds, double scale) =>
        scale < 1 ? (Math.Round(seconds * 1000) / (1000 / scale)).ToString(CultureInfo.InvariantCulture) : Coordinate(seconds * scale);

    public static string LevelClass(ChartThresholdLevel level) => level switch
    {
        ChartThresholdLevel.Good => "mussel-good",
        ChartThresholdLevel.Warning => "mussel-warning",
        ChartThresholdLevel.Serious => "mussel-serious",
        ChartThresholdLevel.Critical => "mussel-critical",
        _ => "mussel-neutral"
    };

    public static void SortThresholds(IReadOnlyList<ChartThreshold>? thresholds, List<ChartThreshold> sorted)
    {
        sorted.Clear();
        if (thresholds is null)
        {
            return;
        }

        // ReSharper disable once ForCanBeConvertedToForeach
        for (var i = 0; i < thresholds.Count; i++)
        {
            var threshold = thresholds[i];
            if (Double.IsNaN(threshold.Value))
            {
                continue;
            }

            var index = sorted.Count;
            while ((index > 0) && (sorted[index - 1].Value > threshold.Value))
            {
                index--;
            }

            sorted.Insert(index, threshold);
        }
    }

    public static ChartThreshold? FindThreshold(IReadOnlyList<ChartThreshold>? thresholds, double value)
    {
        if ((thresholds is null) || Double.IsNaN(value))
        {
            return null;
        }

        ChartThreshold? found = null;
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var i = 0; i < thresholds.Count; i++)
        {
            var threshold = thresholds[i];
            if ((threshold.Value <= value) && ((found is null) || (threshold.Value >= found.Value)))
            {
                found = threshold;
            }
        }

        return found;
    }
}
