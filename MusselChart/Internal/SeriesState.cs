namespace MusselChart.Internal;

using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

internal readonly record struct SeriesPoint(long Sequence, long Ticks, double X, double Value, double Top, double Bottom)
{
    public SeriesState? Owner { get; init; }
}

internal readonly record struct SeriesBar(long Key, string XText, string? BottomText, string? HeightText, double Bottom, double Top, double Value, long StackSlot, double X);

internal readonly record struct SeriesMarker(long Key, string XText, string YText, double X, double Y, double Size);

internal readonly record struct PointMark(long Key, string XText, double Y)
{
    public string? Style { get; init; }
}

internal readonly record struct StackTop(double Positive, double Negative)
{
    public SeriesState? PositiveOwner { get; init; }

    public long PositiveSequence { get; init; }

    public SeriesState? NegativeOwner { get; init; }

    public long NegativeSequence { get; init; }
}

internal readonly record struct DashShape(int Generation, int Shift, ChartLineInterpolation Interpolation, bool ConnectsNulls, long LongestGap);

internal readonly record struct DashFrame(DashShape Shape, double ScaleP, double ScaleV)
{
    private const double ScaleTolerance = 1e-6;

    public static bool IsNear(double written, double scale) => Math.Abs(written - scale) <= scale * ScaleTolerance;

    public bool KeepsLengths(in DashFrame other) => (Shape == other.Shape) && IsNear(ScaleP, other.ScaleP) && IsNear(ScaleV, other.ScaleV);
}

internal readonly record struct DownsampleLevel(int Shift, double? FixedStart, double? FixedEnd, double? Size, double Origin);

internal readonly record struct ValueRangeKey(int Version, double Start, double End, bool Log, bool Bottom);

internal readonly record struct FillRangeKey(int Version, double Start, double End);

internal readonly record struct StatisticsKey(int Version, double Start, double End);

internal readonly record struct SeriesStatistics(int Count, double First, double Last, double Sum, double Minimum, double Maximum, double High, int HighIndex, double Low, int LowIndex, double LowBottom, int LowBottomIndex);

internal readonly record struct ChunkPoint(long Sequence, string XText, double X, double Top, double Bottom)
{
    public SeriesState? Owner { get; init; }

    public long OwnerSequence { get; init; }

    public long OwnerPrevious { get; init; }

    public double OwnerTangent { get; init; }

    public bool Thinned { get; init; }
}

internal sealed class SeriesChunk
{
    private const double DashTolerance = 0.01;

    private readonly List<ChunkPoint> points;

    private readonly ChartLineInterpolation interpolation;

    private readonly bool area;

    private readonly bool stacked;

    private readonly bool timeX;

    private ChunkPoint? before;

    private ChunkPoint? after;

    private SeriesTones? markerTones;

    private string[] markerPaths = [];

    private double dashStart;

    private double writtenDashOffset;

    private double length = Double.NaN;

    private double lengthScaleX;

    private double lengthScaleY;

    public SeriesChunk(long key, int capacity, ChartLineInterpolation interpolation, bool area, bool stacked, bool timeX)
    {
        Key = key;
        points = new List<ChunkPoint>(capacity);
        this.interpolation = interpolation;
        this.area = area;
        this.stacked = stacked;
        this.timeX = timeX;
    }

    public long Key { get; }

    public int Count => points.Count;

    public ChunkPoint First => points[0];

    public ChunkPoint Last => points[^1];

    public ReadOnlySpan<ChunkPoint> Points => CollectionsMarshal.AsSpan(points);

    public long LastSequence => points[^1].Sequence;

    public bool Closed => after.HasValue;

    public bool Continued { get; private set; }

    public string? DashOffset { get; private set; }

    [AllowNull]
    public string LinePath
    {
        get => field ??= CreateLinePath();
        private set;
    }

    [AllowNull]
    public string AreaPath
    {
        get => field ??= area ? CreateAreaPath() : string.Empty;
        private set;
    }

    [AllowNull]
    public string MarkerPath
    {
        get => field ??= CreateMarkerPath();
        private set;
    }

    public string MarkerPathOf(SeriesTones? tones, int index)
    {
        if (tones is not { Count: > 1 })
        {
            return MarkerPath;
        }

        if (!ReferenceEquals(tones, markerTones))
        {
            markerTones = tones;
            markerPaths = CreateMarkerPaths(tones);
        }

        return markerPaths[index];
    }

    public void Continue(SeriesChunk previous)
    {
        before = previous.points.Count > 1 ? previous.points[^2] : previous.before;
        points.Add(previous.points[^1]);
        Continued = true;
    }

    public void Close(in ChunkPoint next)
    {
        after = next;
        if (interpolation == ChartLineInterpolation.Smooth)
        {
            length = Double.NaN;
            LinePath = null;
            AreaPath = null;
        }
    }

    public void Add(in ChunkPoint point)
    {
        points.Add(point);
        Invalidate();
    }

    public void RemoveLast(int count)
    {
        points.RemoveRange(points.Count - count, count);
        Invalidate();
    }

    public void RemoveFrom(long sequence)
    {
        var count = points.Count;
        while ((count > 0) && (points[count - 1].Sequence >= sequence))
        {
            count--;
        }

        if (count < points.Count)
        {
            RemoveLast(points.Count - count);
        }
    }

    public void Reopen()
    {
        after = null;
        if (interpolation == ChartLineInterpolation.Smooth)
        {
            length = Double.NaN;
            LinePath = null;
            AreaPath = null;
        }
    }

    public bool HasDropped(long sequence) =>
        ((before is { } previous) && (previous.Sequence < sequence)) || (points[0].Sequence < sequence);

    public bool Reaches(long sequence, double limit)
    {
        var count = CountBefore(sequence);
        var shaped = (interpolation == ChartLineInterpolation.Smooth) || (stacked && (points[count].Owner is { } owner) && (owner.Series.Options.Interpolation == ChartLineInterpolation.Smooth));
        var end = Math.Min(shaped ? count + 1 : count, points.Count - 1);
        var reach = (before is { } previous) && (previous.Sequence < sequence) ? previous.X : Double.NegativeInfinity;
        for (var i = 0; i <= end; i++)
        {
            if (points[i].X < reach)
            {
                return true;
            }

            reach = points[i].X;
        }

        return reach > limit;
    }

    public bool IsAlone(long sequence) => !Closed && (points.Count == 1 ? !Continued : points[^2].Sequence < sequence);

    public void DropBefore(long sequence)
    {
        var count = CountBefore(sequence);
        var end = HasDashes ? dashStart + MeasureLength() : 0;
        points.RemoveRange(0, count);
        before = null;
        Continued &= count == 0;
        Invalidate();
        if (HasDashes)
        {
            dashStart = end - MeasureLength();
        }
    }

    public void PlaceDashesBefore(SeriesChunk next)
    {
        if (next.Continued && next.HasDashes && HasDashes)
        {
            dashStart = next.dashStart - MeasureLength();
        }
    }

    public bool CarryDashes(SeriesChunk other, long middle)
    {
        var shared = Int64.MaxValue;
        var from = 0;
        foreach (ref readonly var point in Points)
        {
            while ((from < other.points.Count) && (other.points[from].Sequence < point.Sequence))
            {
                from++;
            }

            if ((from < other.points.Count) && (other.points[from].Sequence == point.Sequence) && (Math.Abs(point.Sequence - middle) < Math.Abs(shared - middle)))
            {
                shared = point.Sequence;
            }
        }

        if (shared == Int64.MaxValue)
        {
            return false;
        }

        dashStart = other.dashStart + other.MeasureLength(other.CountBefore(shared)) - MeasureLength(CountBefore(shared));
        return true;
    }

    public void ScaleDashes(double scaleX, double scaleY)
    {
        if (!DashFrame.IsNear(lengthScaleX, scaleX) || !DashFrame.IsNear(lengthScaleY, scaleY))
        {
            lengthScaleX = scaleX;
            lengthScaleY = scaleY;
            length = Double.NaN;
        }
    }

    public void PlaceDashes(SeriesChunk? previous, double scaleX, double scaleY, double total)
    {
        ScaleDashes(scaleX, scaleY);
        if (Continued && (previous is not null))
        {
            dashStart = previous.dashStart + previous.MeasureLength();
        }

        var offset = total > 0 ? dashStart - (Math.Floor(dashStart / total) * total) : 0;
        var moved = Math.Abs(offset - writtenDashOffset);
        if (Math.Min(moved, Math.Abs(total - moved)) >= DashTolerance)
        {
            writtenDashOffset = offset;
            DashOffset = ChartFormat.Coordinate(offset);
        }
    }

    public void RewritePositions(Func<long, double, (double X, string Text)> rewrite)
    {
        foreach (ref var point in CollectionsMarshal.AsSpan(points))
        {
            var (x, text) = rewrite(point.Sequence, point.X);
            point = point with { X = x, XText = text };
        }

        if (before is { } previous)
        {
            before = previous with { X = rewrite(previous.Sequence, previous.X).X };
        }

        if (after is { } next)
        {
            after = next with { X = rewrite(next.Sequence, next.X).X };
        }

        Invalidate();
    }

    public void RefreshOwnerTangent(Index index, double tangent)
    {
        var point = points[index];
        if (!point.OwnerTangent.Equals(tangent))
        {
            points[index] = point with { OwnerTangent = tangent };
            AreaPath = null;
        }
    }

    private bool HasDashes => lengthScaleX > 0;

    private double MeasureLength()
    {
        if (Double.IsNaN(length))
        {
            length = MeasureLength(points.Count - 1);
        }

        return length;
    }

    private double MeasureLength(int last)
    {
        var total = 0d;
        for (var i = 1; i <= last; i++)
        {
            total += MeasureStep(i);
        }

        return total;
    }

    private double MeasureStep(int index)
    {
        var from = points[index - 1];
        var to = points[index];
        var width = Math.Abs(to.X - from.X) * lengthScaleX;
        var height = (to.Top - from.Top) * lengthScaleY;
        return interpolation switch
        {
            ChartLineInterpolation.StepBefore or ChartLineInterpolation.StepAfter => width + Math.Abs(height),
            ChartLineInterpolation.Smooth when to.X > from.X => MonotoneCurve.Length(width, height, Tangent(index - 1, false) * lengthScaleY / lengthScaleX, Tangent(index, false) * lengthScaleY / lengthScaleX),
            _ => Math.Sqrt((width * width) + (height * height))
        };
    }

    private int CountBefore(long sequence)
    {
        var count = 0;
        while ((count < points.Count) && (points[count].Sequence < sequence))
        {
            count++;
        }

        return count;
    }

    private void Invalidate()
    {
        length = Double.NaN;
        LinePath = null;
        AreaPath = null;
        MarkerPath = null;
        markerTones = null;
    }

    private double Tangent(int index, bool bottom)
    {
        var point = points[index];
        var previous = index > 0 ? points[index - 1] : before;
        var next = index < points.Count - 1 ? points[index + 1] : after;
        return bottom
            ? MonotoneCurve.Tangent(point.X, point.Bottom, previous?.X ?? Double.NaN, previous?.Bottom ?? 0, next?.X ?? Double.NaN, next?.Bottom ?? 0)
            : MonotoneCurve.Tangent(point.X, point.Top, previous?.X ?? Double.NaN, previous?.Top ?? 0, next?.X ?? Double.NaN, next?.Top ?? 0);
    }

    private string CreateLinePath()
    {
        var builder = ChartStringBuilder.Rent();
        builder.Append('M');
        for (var i = 0; i < points.Count; i++)
        {
            var point = points[i];
            if (i > 0)
            {
                var previous = points[i - 1];
                switch (interpolation)
                {
                    case ChartLineInterpolation.Smooth when point.X > previous.X:
                        var (x1, y1, x2, y2) = MonotoneCurve.Controls(previous.X, previous.Top, Tangent(i - 1, false), point.X, point.Top, Tangent(i, false));
                        builder.Append(" C");
                        AppendPoint(builder, x1, y1).Append(' ');
                        AppendPoint(builder, x2, y2).Append(' ');
                        break;
                    case ChartLineInterpolation.Smooth:
                        builder.Append(" L");
                        break;
                    case ChartLineInterpolation.StepAfter:
                        builder.Append(' ');
                        AppendPoint(builder, point.XText, previous.Top).Append(' ');
                        break;
                    case ChartLineInterpolation.StepBefore:
                        builder.Append(' ');
                        AppendPoint(builder, previous.XText, point.Top).Append(' ');
                        break;
                    default:
                        builder.Append(' ');
                        break;
                }
            }

            AppendPoint(builder, point.XText, point.Top);
        }

        return ChartStringBuilder.ToStringAndReturn(builder);
    }

    private string CreateAreaPath()
    {
        var line = LinePath;
        var builder = ChartStringBuilder.Rent();
        var first = points[0];
        var last = points[^1];
        builder.Append(line).Append(" L");
        if (!stacked)
        {
            AppendPoint(builder, last.XText, first.Bottom).Append(' ');
            AppendPoint(builder, first.XText, first.Bottom).Append('Z');
            return ChartStringBuilder.ToStringAndReturn(builder);
        }

        AppendPoint(builder, last.XText, last.Bottom);
        var straight = true;
        for (var i = points.Count - 1; i > 0; i--)
        {
            var point = points[i];
            var previous = points[i - 1];
            var shared = (previous.Owner is not null) && ReferenceEquals(previous.Owner, point.Owner);
            var owned = shared && !point.Thinned && (point.OwnerPrevious == previous.OwnerSequence);
            var shape = owned || (shared && point.Thinned) ? previous.Owner!.Series.Options.Interpolation : interpolation;
            if ((shape == ChartLineInterpolation.Smooth) && (point.X > previous.X))
            {
                var m0 = owned ? previous.OwnerTangent : Tangent(i - 1, true);
                var m1 = owned ? point.OwnerTangent : Tangent(i, true);
                var (x1, y1, x2, y2) = MonotoneCurve.Controls(previous.X, previous.Bottom, m0, point.X, point.Bottom, m1);
                builder.Append(" C");
                AppendPoint(builder, x2, y2).Append(' ');
                AppendPoint(builder, x1, y1).Append(' ');
                AppendPoint(builder, previous.XText, previous.Bottom);
                straight = false;
                continue;
            }

            builder.Append(straight ? " " : " L");
            straight = true;
            if (shape == ChartLineInterpolation.StepAfter)
            {
                AppendPoint(builder, point.XText, previous.Bottom).Append(' ');
            }
            else if (shape == ChartLineInterpolation.StepBefore)
            {
                AppendPoint(builder, previous.XText, point.Bottom).Append(' ');
            }

            AppendPoint(builder, previous.XText, previous.Bottom);
        }

        builder.Append('Z');
        return ChartStringBuilder.ToStringAndReturn(builder);
    }

    private string CreateMarkerPath()
    {
        var builder = ChartStringBuilder.Rent();
        for (var i = Continued ? 1 : 0; i < points.Count; i++)
        {
            AppendMarker(builder, points[i].XText, points[i].Top);
        }

        return ChartStringBuilder.ToStringAndReturn(builder);
    }

    private string[] CreateMarkerPaths(SeriesTones tones)
    {
        var builders = new StringBuilder?[tones.Count];
        for (var i = Continued ? 1 : 0; i < points.Count; i++)
        {
            AppendMarker(builders[tones.IndexAt(points[i].Top)] ??= ChartStringBuilder.Rent(), points[i].XText, points[i].Top);
        }

        return Array.ConvertAll(builders, static x => x is null ? string.Empty : ChartStringBuilder.ToStringAndReturn(x));
    }

    private StringBuilder AppendPoint(StringBuilder builder, double x, double y) =>
        timeX
            ? builder.Append(ChartFormat.Coordinate(x)).Append(',').Append(CultureInfo.InvariantCulture, $"{y:G9}")
            : builder.Append(CultureInfo.InvariantCulture, $"{x:G9},{y:G9}");

    private static StringBuilder AppendPoint(StringBuilder builder, string x, double y) =>
        builder.Append(x).Append(',').Append(CultureInfo.InvariantCulture, $"{y:G9}");

    internal static StringBuilder AppendMarker(StringBuilder builder, string x, double y) =>
        AppendPoint(builder.Append('M'), x, y).Append("h5e-4");
}

internal sealed class SeriesState
{
    private const int MaxLevels = 4;

    private readonly List<DrawnLevel> levels = [];

    private readonly List<SeriesChunk> heldChunks = [];

    private DashFrame dashFrame;

    private SeriesOptions? options;

    private int drawnVersion = -1;

    private int levelsVersion;

    private long oldestSequence;

    private long provisionalSequence = -1;

    private bool provisionalGap;

    private string gradientPaint = string.Empty;

    private int chunksBefore;

    private int countBefore;

    private bool closedBefore;

    private int provisionalChunks;

    private int provisionalPoints;

    private bool provisionalReopens;

    private ValueRangeKey valueRangeKey = new(-1, Double.NaN, Double.NaN, false, false);

    private double valueRangeMinimum;

    private double valueRangeMaximum;

    private FillRangeKey fillRangeKey = new(-1, Double.NaN, Double.NaN);

    private double fillRangeMinimum;

    private double fillRangeMaximum;

    private double writtenBarOffset = Double.NaN;

    private double writtenBarWidth = Double.NaN;

    private int colorValuesVersion = -1;

    private bool lacksColorValues;

    private StatisticsKey statisticsKey = new(-1, Double.NaN, Double.NaN);

    private SeriesStatistics statistics;

    public SeriesState(ChartSeries series)
    {
        Series = series;
    }

    public ChartSeries Series { get; }

    public object? Source { get; set; }

    public List<ChartPointData> Data { get; } = [];

    public bool Stale { get; set; } = true;

    public int DataVersion { get; set; }

    public long Sequence { get; set; } = -1;

    public int Generation { get; set; }

    public bool Visible { get; set; }

    public bool Named { get; set; }

    public bool Gap { get; set; } = true;

    public bool Downsampled { get; set; }

    public long ScanFrom { get; set; } = -1;

    public bool HasProvisional => provisionalSequence >= 0;

    public string Color { get; set; } = string.Empty;

    public string LegendColor { get; private set; } = string.Empty;

    public string GroupColor { get; private set; } = string.Empty;

    public string Paint { get; private set; } = string.Empty;

    public string FillPaint { get; private set; } = string.Empty;

    public SeriesTones? Tones { get; private set; }

    public string? GradientId { get; private set; }

    public string GradientStart { get; private set; } = string.Empty;

    public string GradientEnd { get; private set; } = string.Empty;

    public bool HasGradient { get; private set; }

    public List<ToneStop> GradientStops { get; } = [];

    public bool Shares { get; set; }

    public bool IsSplit { get; private set; }

    public int ToneCount => Tones?.Count ?? 1;

    public string ThicknessText { get; private set; } = string.Empty;

    public string? DashText { get; private set; }

    public double DashTotal { get; private set; }

    public string OpacityText { get; private set; } = string.Empty;

    public int BarSlot { get; set; }

    public double BarOffset { get; private set; }

    public double BarWidth { get; private set; }

    public string BarOffsetText { get; private set; } = string.Empty;

    public string BarWidthText { get; private set; } = string.Empty;

    public string BarTransform { get; private set; } = string.Empty;

    public double BarHitStart { get; set; }

    public double BarHitEnd { get; set; }

    public List<SeriesPoint> Points { get; } = [];

    public bool Ascending { get; private set; } = true;

    public int PointsVersion { get; private set; }

    public int NonFinite { get; private set; }

    public bool ConnectsNulls { get; private set; }

    public long LongestGap { get; private set; } = Int64.MaxValue;

    public bool HasCuts { get; private set; }

    public List<SeriesChunk> Chunks { get; private set; } = [];

    public int ChunkStart { get; private set; }

    public int ChunkEnd { get; private set; }

    public List<SeriesBar> Bars { get; } = [];

    public int BarStart { get; private set; }

    public int BarEnd { get; private set; }

    public List<SeriesMarker> Markers { get; } = [];

    public bool MarkersSorted { get; set; }

    public List<MarkerView> MarkerViews { get; } = [];

    public List<PointMark> PointMarks { get; private set; } = [];

    public List<PointMark> PointMarkViews { get; } = [];

    public string MarkerPath { get; private set; } = string.Empty;

    public string? MarkerCap { get; private set; }

    public string MarkerWidthText { get; private set; } = string.Empty;

    public double MarkerExtent { get; private set; }

    public bool MarksAll { get; set; }

    public List<string> IsolatedMarkerPaths { get; } = [];

    public bool ScalesMarkers => (MarkerCap is null) && (PointMarkViews.Count > 0);

    public void ApplyOptions(SeriesOptions value)
    {
        if (!ReferenceEquals(options, value))
        {
            options = value;
            ThicknessText = ChartFormat.Pixel(value.Thickness);
            DashText = value.DashPattern is null ? null : ChartFormat.Dash(value.DashPattern, value.Thickness);
            DashTotal = ChartFormat.DashTotal(DashText);
            if (DashText is null)
            {
                heldChunks.Clear();
            }

            OpacityText = value.Opacity.ToString("0.###", CultureInfo.InvariantCulture);
            var radius = value.MarkerSize > 0 ? value.MarkerSize / 2 : 0;
            MarkerExtent = MarkerGeometry.Extent(radius, value.Shape);
            MarkerCap = value.Shape switch
            {
                ChartMarkerShape.Circle => "round",
                ChartMarkerShape.Square => "square",
                _ => null
            };
            MarkerWidthText = ChartFormat.Pixel(value.MarkerSize);
            MarkerPath = (radius > 0) && (MarkerCap is null) ? MarkerGeometry.Path(0, 0, radius, value.Shape)! : string.Empty;
        }
    }

    public void SetIsolatedMarkerPath(int index, StringBuilder builder)
    {
        while (IsolatedMarkerPaths.Count <= index)
        {
            IsolatedMarkerPaths.Add(string.Empty);
        }

        if (!builder.Equals(IsolatedMarkerPaths[index].AsSpan()))
        {
            IsolatedMarkerPaths[index] = builder.ToString();
        }

        ChartStringBuilder.Return(builder);
    }

    public void ApplyColor()
    {
        Tones = null;
        IsSplit = false;
        HasGradient = false;
        LegendColor = Color;
        GroupColor = Color;
        Paint = Color;
        FillPaint = Color;
    }

    public void ApplyColor(SeriesTones tones, string legendColor)
    {
        Tones = tones;
        IsSplit = (tones.Count > 1) || ((Series.Options.ColorBy == ChartColorBy.Value) && LacksColorValues());
        HasGradient = false;
        LegendColor = legendColor;
        GroupColor = tones.Count == 1 ? tones[0] : Color;
        Paint = GroupColor;
        FillPaint = GroupColor;
    }

    public void ApplyGradient(string id, double start, double end)
    {
        SetGradient(id, start, end);
        Paint = gradientPaint;
        Tones!.AddStops(start, end, GradientStops);
    }

    public void ApplyFade(string id, double low, double origin, double high, string tail)
    {
        SetGradient(id, low, high);
        GradientStops.Clear();
        if (low < origin)
        {
            GradientStops.Add(new ToneStop("0", GroupColor));
        }

        GradientStops.Add(new ToneStop(ChartFormat.Position((origin - low) / (high - low)), GroupColor, tail));
        if (high > origin)
        {
            GradientStops.Add(new ToneStop("1", GroupColor));
        }
    }

    private bool HasColorValues => Series.Options.Selectors.ColorValue is not null;

    public string ToneOf(int index) => Tones is null ? Color : Tones[index];

    public string ColorOf(double value) => (Tones is null) || (IsSplit && !Double.IsFinite(value)) ? Color : Tones.ColorOf(value);

    public string? FillAt(double place) => Tones is { Count: > 1 } tones ? tones[tones.IndexAt(place)] : null;

    public string? FillOf(in SeriesBar bar) => IsSplit ? ColorOf(PaintedValueOf(bar)) : null;

    public string? FillOf(in SeriesMarker marker) => IsSplit ? ColorOf(PaintedValueOf(marker)) : null;

    public double ValueOf(in SeriesBar bar) => Shares ? Math.Sign(bar.Value) * (bar.Top - bar.Bottom) : bar.Value;

    public double ValueOf(in SeriesPoint point) => Shares ? Math.Sign(point.Value) * (point.Top - point.Bottom) : point.Value;

    public double PaintedValueOf(in SeriesBar bar) => HasColorValues ? ColorValueOf(bar.Key) : ValueOf(bar);

    public double PaintedValueOf(in SeriesMarker marker) => HasColorValues ? ColorValueOf(marker.Key) : marker.Y;

    public double PaintedValueOf(in SeriesPoint point) => HasColorValues ? ColorValueOf(point.Sequence) : Series.Kind is ChartSeriesKind.Line or ChartSeriesKind.Area or ChartSeriesKind.RangeArea ? point.Top : ValueOf(point);

    public double FindLast(double start, double end)
    {
        var (from, to) = FindPoints(start, end);
        for (var i = to - 1; i >= from; i--)
        {
            var point = Points[i];
            if (Double.IsFinite(point.Value) && (point.X >= start) && (point.X <= end))
            {
                return HasColorValues ? ColorValueOf(point.Sequence) : ValueOf(point);
            }
        }

        return Double.NaN;
    }

    public void PlaceBars(double offset, double width, double scale, bool position)
    {
        BarOffset = offset / scale;
        BarWidth = width / scale;
        if (writtenBarOffset.Equals(offset) && writtenBarWidth.Equals(width))
        {
            return;
        }

        writtenBarOffset = offset;
        writtenBarWidth = width;
        BarOffsetText = position ? ChartFormat.Position(offset) : ChartFormat.Coordinate(offset);
        BarWidthText = position ? ChartFormat.Position(width) : ChartFormat.Coordinate(width);
        BarTransform = String.Create(CultureInfo.InvariantCulture, $"translate({(position ? ChartFormat.Position(offset - (width / 2)) : ChartFormat.Coordinate(offset - (width / 2)))} 0)");
    }

    public void AddPoint(in SeriesPoint point)
    {
        Ascending = Ascending && !Double.IsNaN(point.X) && ((Points.Count == 0) || (point.X >= Points[^1].X));
        Points.Add(point);
        PointsVersion++;
        NonFinite += Double.IsFinite(point.Value) ? 0 : 1;
    }

    public void ApplyGaps(bool time)
    {
        var current = Series.Options;
        ConnectsNulls = current.ConnectNulls;
        LongestGap = time && (current.MaxGap is { Ticks: > 0 } gap) ? gap.Ticks : Int64.MaxValue;
        HasCuts = false;
    }

    public bool IsCut(in SeriesPoint from, in SeriesPoint to) => Math.Abs(to.Ticks - from.Ticks) > LongestGap;

    public int FindLinked(int index, int step)
    {
        var linked = SkipNulls(index + step, step);
        return (linked >= 0) && (linked < Points.Count) && Double.IsFinite(Points[linked].Value) && !IsCut(Points[index], Points[linked]) ? linked : -1;
    }

    public int SkipNulls(int index, int step)
    {
        while (ConnectsNulls && (index >= 0) && (index < Points.Count) && !Double.IsFinite(Points[index].Value))
        {
            index += step;
        }

        return index;
    }

    public bool StartsLine(int index)
    {
        if ((LongestGap == Int64.MaxValue) || (FindLinked(index, -1) >= 0))
        {
            return false;
        }

        HasCuts = HasCuts || (index > 0);
        return true;
    }

    public (int From, int To) FindPoints(double start, double end) =>
        Ascending ? (FindX(start, false), FindX(end, true)) : (0, Points.Count);

    public (double Minimum, double Maximum) MeasureValueRange(double start, double end, bool log, bool bottom)
    {
        var key = new ValueRangeKey(PointsVersion, start, end, log, bottom);
        if (key == valueRangeKey)
        {
            return (valueRangeMinimum, valueRangeMaximum);
        }

        var minimum = Double.PositiveInfinity;
        var maximum = Double.NegativeInfinity;
        var (from, to) = FindPoints(start, end);
        for (var i = from; i < to; i++)
        {
            var point = Points[i];
            if (Double.IsFinite(point.Value) && (point.X >= start) && (point.X <= end))
            {
                LogScale.Include(point.Top, log, ref minimum, ref maximum);
                if (bottom)
                {
                    LogScale.Include(point.Bottom, log, ref minimum, ref maximum);
                }
            }
        }

        valueRangeKey = key;
        valueRangeMinimum = minimum;
        valueRangeMaximum = maximum;
        return (minimum, maximum);
    }

    public (double Minimum, double Maximum) MeasureFillRange(double start, double end)
    {
        if (Series.Kind == ChartSeriesKind.Bar)
        {
            return MeasureBarRange(start, end);
        }

        var key = new FillRangeKey(PointsVersion, start, end);
        if (key == fillRangeKey)
        {
            return (fillRangeMinimum, fillRangeMaximum);
        }

        var minimum = Double.PositiveInfinity;
        var maximum = Double.NegativeInfinity;
        var (from, to) = FindPoints(start, end);
        from = Math.Max(SkipNulls(from - 1, -1), 0);
        to = Math.Min(SkipNulls(to, 1) + 1, Points.Count);
        var previous = -1;
        for (var i = from; i < to; i++)
        {
            var point = Points[i];
            if (!Double.IsFinite(point.Value))
            {
                previous = ConnectsNulls ? previous : -1;
                continue;
            }

            if ((previous >= 0) && !IsCut(Points[previous], point))
            {
                var other = Points[previous];
                if ((Math.Min(other.X, point.X) < end) && (Math.Max(other.X, point.X) > start))
                {
                    minimum = Math.Min(minimum, Math.Min(other.Top, point.Top));
                    maximum = Math.Max(maximum, Math.Max(other.Top, point.Top));
                }
            }

            previous = i;
        }

        fillRangeKey = key;
        fillRangeMinimum = minimum;
        fillRangeMaximum = maximum;
        return (minimum, maximum);
    }

    public SeriesStatistics MeasureStatistics(double start, double end)
    {
        var key = new StatisticsKey(PointsVersion, start, end);
        if (key == statisticsKey)
        {
            return statistics;
        }

        var count = 0;
        var first = 0d;
        var last = 0d;
        var sum = 0d;
        var minimum = Double.PositiveInfinity;
        var maximum = Double.NegativeInfinity;
        var high = Double.NegativeInfinity;
        var highIndex = 0;
        var low = Double.PositiveInfinity;
        var lowIndex = 0;
        var lowBottom = Double.PositiveInfinity;
        var lowBottomIndex = 0;
        var (from, to) = FindPoints(start, end);
        for (var i = from; i < to; i++)
        {
            var point = Points[i];
            if (!Double.IsFinite(point.Value) || (point.X < start) || (point.X > end))
            {
                continue;
            }

            first = count == 0 ? point.Value : first;
            count++;
            last = point.Value;
            sum += point.Value;
            minimum = Math.Min(minimum, point.Value);
            maximum = Math.Max(maximum, point.Value);
            if (point.Value > high)
            {
                high = point.Value;
                highIndex = i;
            }

            if (point.Value < low)
            {
                low = point.Value;
                lowIndex = i;
            }

            if (point.Bottom < lowBottom)
            {
                lowBottom = point.Bottom;
                lowBottomIndex = i;
            }
        }

        statisticsKey = key;
        statistics = new SeriesStatistics(count, first, last, sum, minimum, maximum, high, highIndex, low, lowIndex, lowBottom, lowBottomIndex);
        return statistics;
    }

    public (int First, int Last) FindFinite()
    {
        var first = 0;
        while ((first < Points.Count) && !Double.IsFinite(Points[first].Value))
        {
            first++;
        }

        if (first == Points.Count)
        {
            return (-1, -1);
        }

        var last = Points.Count - 1;
        while (!Double.IsFinite(Points[last].Value))
        {
            last--;
        }

        return (first, last);
    }

    public (int From, int To) FindMarkers(double start, double end)
    {
        var from = 0;
        var to = Markers.Count;
        while (from < to)
        {
            var middle = from + ((to - from) / 2);
            if (Markers[middle].X < start)
            {
                from = middle + 1;
            }
            else
            {
                to = middle;
            }
        }

        to = Markers.Count;
        var low = from;
        while (low < to)
        {
            var middle = low + ((to - low) / 2);
            if (Markers[middle].X <= end)
            {
                low = middle + 1;
            }
            else
            {
                to = middle;
            }
        }

        return (from, to);
    }

    public int FindPointMark(long sequence)
    {
        var low = 0;
        var high = PointMarks.Count;
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (PointMarks[middle].Key < sequence)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    public void Frame(double start, double end)
    {
        (ChunkStart, ChunkEnd, BarStart, BarEnd) = (0, Chunks.Count, 0, Bars.Count);
        if (!Ascending || (Points.Count == 0))
        {
            return;
        }

        var (from, to) = FindPoints(start, end);
        var first = Points[Math.Max(from - 1, 0)].Sequence;
        var last = Points[Math.Min(to, Points.Count - 1)].Sequence;
        ChunkStart = FindChunk(first, false);
        ChunkEnd = Math.Min(FindChunk(last, true) + (ConnectsNulls ? 1 : 0), Chunks.Count);
        BarStart = FindBar(first);
        BarEnd = FindBar(last + 1);
    }

    public void HoldDashes()
    {
        if (Visible && (DashText is not null) && (Chunks.Count > 0))
        {
            heldChunks.Clear();
            heldChunks.AddRange(Chunks);
        }
    }

    public void PlaceDashes(double scaleX, double scaleY, in DashFrame frame)
    {
        if (heldChunks.Count > 0)
        {
            if (frame.KeepsLengths(dashFrame))
            {
                CarryDashes(scaleX, scaleY);
            }

            heldChunks.Clear();
        }

        dashFrame = frame;
        SeriesChunk? previous = null;
        foreach (var chunk in Chunks)
        {
            chunk.PlaceDashes(previous, scaleX, scaleY, DashTotal);
            previous = chunk;
        }
    }

    public (int From, int To) FindChunks(double start, double end)
    {
        if (!Ascending)
        {
            return (0, Chunks.Count);
        }

        var (from, to) = FindPoints(start, end);
        return from < to ? (FindChunk(Points[from].Sequence, false), FindChunk(Points[to - 1].Sequence, true)) : (0, 0);
    }

    public void StoreLevel(in DownsampleLevel key, in DownsampleLevel kept)
    {
        if ((drawnVersion != PointsVersion) || (Chunks.Count == 0))
        {
            return;
        }

        if (levelsVersion != PointsVersion)
        {
            levels.Clear();
            levelsVersion = PointsVersion;
        }

        RetractProvisional();
        DrawnLevel level;
        if (levels.Count < MaxLevels)
        {
            level = new DrawnLevel();
        }
        else
        {
            var oldest = levels[0].Key.Equals(kept) ? 1 : 0;
            level = levels[oldest];
            levels.RemoveAt(oldest);
            level.Chunks.Clear();
            level.PointMarks.Clear();
        }

        level.Key = key;
        (level.Chunks, Chunks) = (Chunks, level.Chunks);
        (level.PointMarks, PointMarks) = (PointMarks, level.PointMarks);
        level.Gap = Gap;
        level.ScanFrom = ScanFrom;
        levels.Add(level);
    }

    public bool HasLevel(in DownsampleLevel key) => (levelsVersion == PointsVersion) && (FindLevel(key) >= 0);

    public void RestoreLevel(in DownsampleLevel key)
    {
        var index = FindLevel(key);
        var level = levels[index];
        levels.RemoveAt(index);
        (Chunks, level.Chunks) = (level.Chunks, Chunks);
        (PointMarks, level.PointMarks) = (level.PointMarks, PointMarks);
        Gap = level.Gap;
        ScanFrom = level.ScanFrom;
        provisionalSequence = -1;
    }

    public void ForgetLevels()
    {
        levels.Clear();
        drawnVersion = -1;
    }

    public void RewritePositions(Func<long, double, (double X, string Text)> rewrite, Func<double, string> format)
    {
        foreach (ref var bar in CollectionsMarshal.AsSpan(Bars))
        {
            bar = bar with { XText = format(bar.X) };
        }

        foreach (ref var marker in CollectionsMarshal.AsSpan(Markers))
        {
            marker = marker with { XText = format(marker.X) };
        }

        var marks = CollectionsMarshal.AsSpan(PointMarks);
        var next = 0;
        foreach (var chunk in Chunks)
        {
            chunk.RewritePositions(rewrite);
            foreach (ref readonly var point in chunk.Points)
            {
                while ((next < marks.Length) && (marks[next].Key < point.Sequence))
                {
                    next++;
                }

                if ((next < marks.Length) && (marks[next].Key == point.Sequence))
                {
                    marks[next] = marks[next] with { XText = point.XText, Style = null };
                }
            }
        }
    }

    public void MarkDrawn() => drawnVersion = PointsVersion;

    public void Clear()
    {
        HoldDashes();
        Points.Clear();
        Chunks.Clear();
        Bars.Clear();
        Markers.Clear();
        PointMarks.Clear();
        levels.Clear();
        Ascending = true;
        PointsVersion++;
        NonFinite = 0;
        drawnVersion = -1;
        Gap = true;
        Sequence = -1;
        ScanFrom = -1;
        provisionalSequence = -1;
    }

    public void ClearDrawn()
    {
        Chunks.Clear();
        PointMarks.Clear();
        Gap = true;
        ScanFrom = -1;
        provisionalSequence = -1;
    }

    public void BeginProvisional(long sequence)
    {
        provisionalSequence = sequence;
        provisionalGap = Gap;
        chunksBefore = Chunks.Count;
        countBefore = chunksBefore > 0 ? Chunks[^1].Count : 0;
        closedBefore = (chunksBefore > 0) && Chunks[^1].Closed;
    }

    public void EndProvisional()
    {
        provisionalChunks = Chunks.Count - chunksBefore;
        provisionalPoints = chunksBefore > 0 ? Chunks[chunksBefore - 1].Count - countBefore : 0;
        provisionalReopens = (chunksBefore > 0) && !closedBefore && Chunks[chunksBefore - 1].Closed;
    }

    public void RetractProvisional()
    {
        if (provisionalSequence < 0)
        {
            return;
        }

        Chunks.RemoveRange(Chunks.Count - provisionalChunks, provisionalChunks);
        if (provisionalPoints > 0)
        {
            Chunks[^1].RemoveLast(provisionalPoints);
        }

        if (provisionalReopens)
        {
            Chunks[^1].Reopen();
        }

        var marks = PointMarks.Count;
        while ((marks > 0) && (PointMarks[marks - 1].Key >= provisionalSequence))
        {
            marks--;
        }

        PointMarks.RemoveRange(marks, PointMarks.Count - marks);
        Gap = provisionalGap;
        provisionalSequence = -1;
    }

    public void Trim(long minimumSequence)
    {
        var points = 0;
        while ((points < Points.Count) && (Points[points].Sequence < minimumSequence))
        {
            points++;
        }

        if (points > 0)
        {
            NonFinite -= CountNonFinite(0, points);
            Points.RemoveRange(0, points);
            PointsVersion++;
        }

        var chunks = 0;
        while ((chunks < Chunks.Count) && (Chunks[chunks].LastSequence < minimumSequence))
        {
            chunks++;
        }

        Chunks.RemoveRange(0, chunks);
        oldestSequence = minimumSequence;

        var bars = 0;
        while ((bars < Bars.Count) && (Bars[bars].Key < minimumSequence))
        {
            bars++;
        }

        Bars.RemoveRange(0, bars);

        var marks = 0;
        while ((marks < PointMarks.Count) && (PointMarks[marks].Key < minimumSequence))
        {
            marks++;
        }

        PointMarks.RemoveRange(0, marks);

        var kept = 0;
        for (var i = 0; i < Markers.Count; i++)
        {
            if (Markers[i].Key >= minimumSequence)
            {
                Markers[kept++] = Markers[i];
            }
        }

        Markers.RemoveRange(kept, Markers.Count - kept);
    }

    private void CarryDashes(double scaleX, double scaleY)
    {
        foreach (var chunk in Chunks)
        {
            chunk.ScaleDashes(scaleX, scaleY);
        }

        var held = 0;
        var from = 0;
        while (from < Chunks.Count)
        {
            var to = from + 1;
            while ((to < Chunks.Count) && Chunks[to].Continued)
            {
                to++;
            }

            var first = Math.Max(Chunks[from].First.Sequence, heldChunks[0].First.Sequence);
            var last = Math.Min(Chunks[to - 1].LastSequence, heldChunks[^1].LastSequence);
            CarryDashes(from, to, first + ((last - first) / 2), ref held);
            from = to;
        }
    }

    private void CarryDashes(int from, int to, long middle, ref int held)
    {
        var index = from;
        while ((index < to) && (held < heldChunks.Count))
        {
            var chunk = Chunks[index];
            if (chunk.CarryDashes(heldChunks[held], middle))
            {
                while (index > from)
                {
                    index--;
                    Chunks[index].PlaceDashesBefore(Chunks[index + 1]);
                }

                return;
            }

            if (heldChunks[held].LastSequence <= chunk.LastSequence)
            {
                held++;
            }
            else
            {
                index++;
            }
        }
    }

    private (double Minimum, double Maximum) MeasureBarRange(double start, double end)
    {
        var minimum = Double.PositiveInfinity;
        var maximum = Double.NegativeInfinity;
        for (var i = BarStart; i < BarEnd; i++)
        {
            var bar = Bars[i];
            var center = bar.X + BarOffset;
            if ((center - (BarWidth / 2) < end) && (center + (BarWidth / 2) > start))
            {
                minimum = Math.Min(minimum, bar.Bottom);
                maximum = Math.Max(maximum, bar.Top);
            }
        }

        return (minimum, maximum);
    }

    private bool LacksColorValues()
    {
        if (!HasColorValues)
        {
            return false;
        }

        if (colorValuesVersion != PointsVersion)
        {
            colorValuesVersion = PointsVersion;
            lacksColorValues = Points.Exists(x => Double.IsFinite(x.Value) && !Double.IsFinite(ColorValueOf(x.Sequence)));
        }

        return lacksColorValues;
    }

    private double ColorValueOf(long sequence) => Data[(int)(sequence - Sequence) + Data.Count - 1].ColorValue;

    private void SetGradient(string id, double start, double end)
    {
        if (!String.Equals(GradientId, id, StringComparison.Ordinal))
        {
            GradientId = id;
            gradientPaint = $"url(#{id})";
        }

        HasGradient = true;
        FillPaint = gradientPaint;
        GradientStart = ChartFormat.Position(start);
        GradientEnd = ChartFormat.Position(end);
    }

    private int CountNonFinite(int from, int to)
    {
        if (NonFinite == 0)
        {
            return 0;
        }

        var count = 0;
        for (var i = from; i < to; i++)
        {
            count += Double.IsFinite(Points[i].Value) ? 0 : 1;
        }

        return count;
    }

    public bool Retract(long sequence)
    {
        var points = Points.Count;
        while ((points > 0) && (Points[points - 1].Sequence >= sequence))
        {
            points--;
        }

        if (points < Points.Count)
        {
            NonFinite -= CountNonFinite(points, Points.Count);
            Points.RemoveRange(points, Points.Count - points);
            PointsVersion++;
        }

        var bars = Bars.Count;
        while ((bars > 0) && (Bars[bars - 1].Key >= sequence))
        {
            bars--;
        }

        Bars.RemoveRange(bars, Bars.Count - bars);

        var kept = 0;
        for (var i = 0; i < Markers.Count; i++)
        {
            if (Markers[i].Key < sequence)
            {
                Markers[kept++] = Markers[i];
            }
        }

        Markers.RemoveRange(kept, Markers.Count - kept);
        if (Downsampled)
        {
            return sequence < ScanFrom;
        }

        var chunks = Chunks.Count;
        while ((chunks > 0) && (Chunks[chunks - 1].Key >= sequence))
        {
            chunks--;
        }

        if (chunks < Chunks.Count)
        {
            Chunks.RemoveRange(chunks, Chunks.Count - chunks);
            if (chunks > 0)
            {
                Chunks[^1].Reopen();
            }
        }

        if (Chunks.Count > 0)
        {
            Chunks[^1].RemoveFrom(sequence);
        }

        var marks = PointMarks.Count;
        while ((marks > 0) && (PointMarks[marks - 1].Key >= sequence))
        {
            marks--;
        }

        PointMarks.RemoveRange(marks, PointMarks.Count - marks);
        Gap = (Chunks.Count == 0) || (Points.Count == 0) || (!ConnectsNulls && !Double.IsFinite(Points[^1].Value));
        return false;
    }

    public void TrimData(long minimumSequence)
    {
        var first = Sequence - Data.Count + 1;
        Data.RemoveRange(0, (int)Math.Clamp(minimumSequence - first, 0, Data.Count));
    }

    public int DropBefore(double limit)
    {
        var count = 0;
        var reached = false;
        while ((count < Chunks.Count) && Chunks[count].HasDropped(oldestSequence))
        {
            reached = reached || Chunks[count].Reaches(oldestSequence, limit);
            count++;
        }

        if (!reached)
        {
            return 0;
        }

        for (var i = 0; i < count; i++)
        {
            Chunks[i].DropBefore(oldestSequence);
        }

        for (var i = count - 2; i >= 0; i--)
        {
            Chunks[i].PlaceDashesBefore(Chunks[i + 1]);
        }

        return count;
    }

    private int FindX(double x, bool after)
    {
        var low = 0;
        var high = Points.Count;
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            var value = Points[middle].X;
            if (after ? value <= x : value < x)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    private int FindChunk(long sequence, bool after)
    {
        var low = 0;
        var high = Chunks.Count;
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (after ? Chunks[middle].Key <= sequence : Chunks[middle].LastSequence < sequence)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    private int FindBar(long sequence)
    {
        var low = 0;
        var high = Bars.Count;
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (Bars[middle].Key < sequence)
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low;
    }

    private int FindLevel(in DownsampleLevel key)
    {
        for (var i = levels.Count - 1; i >= 0; i--)
        {
            if (levels[i].Key.Equals(key))
            {
                return i;
            }
        }

        return -1;
    }

    private sealed class DrawnLevel
    {
        public DownsampleLevel Key { get; set; }

        public List<SeriesChunk> Chunks { get; set; } = [];

        public List<PointMark> PointMarks { get; set; } = [];

        public bool Gap { get; set; }

        public long ScanFrom { get; set; }
    }
}

internal sealed record SeriesView(SeriesState State, ChartSeriesKind Kind, double StackGap, Dictionary<long, StackTop>? StackTops, List<MarkerView>? Markers, double ValueBase, double ValueScale, double RangeLow, double RangeHigh, string? Axis, string MarkerTransform, bool Log)
{
    public string Class { get; init; } = "mussel-series";

    public bool Picking { get; init; }

    public long PickedKey { get; init; } = -1;

    public double PickedX { get; init; } = Double.NaN;

    public SelectionPicks? Picks { get; init; }

    public double MinimumLength { get; init; }

    public string BarsClass => Picking ? "mussel-bars mussel-picking" : "mussel-bars";

    public string MarkersClass => Picking ? "mussel-markers mussel-picking" : "mussel-markers";

    public string? Step => State.Series.Options.Interpolation switch
    {
        ChartLineInterpolation.StepBefore => "before",
        ChartLineInterpolation.StepAfter => "after",
        _ => null
    };

    public (string? Y, string? Height, string? End) GetBarExtent(in SeriesBar bar)
    {
        var upward = (Kind == ChartSeriesKind.RangeBar) || (bar.Value >= 0);
        var clipped = IsClipped(bar);
        if ((bar.BottomText is not null) && !clipped && !IsThin(bar))
        {
            return (bar.BottomText, bar.HeightText, upward ? null : bar.BottomText);
        }

        if (!TryGetStackedRange(bar, out var bottom, out var top))
        {
            return (null, null, null);
        }

        var end = upward ? top : bottom;
        if (IsThin(bar))
        {
            (bottom, top) = Thicken(bottom, top);
        }
        else if (clipped)
        {
            (bottom, top) = Clamp(bottom, top);
        }

        return (
            ChartFormat.Position((bottom - ValueBase) * ValueScale),
            ChartFormat.Position((top - bottom) * ValueScale),
            end.Equals(top) ? null : ChartFormat.Position((end - ValueBase) * ValueScale));
    }

    public bool IsPicked(in SeriesBar bar) => (bar.Key == PickedKey) || bar.X.Equals(PickedX) || ((Picks is not null) && Picks.Contains(State, bar.Key, bar.X));

    public bool TryGetBarRange(in SeriesBar bar, out double bottom, out double top)
    {
        if (!TryGetStackedRange(bar, out bottom, out top))
        {
            return false;
        }

        if (IsThin(bar))
        {
            (bottom, top) = Thicken(bottom, top);
        }
        else if (IsClipped(bar))
        {
            (bottom, top) = Clamp(bottom, top);
        }

        return true;
    }

    private bool TryGetStackedRange(in SeriesBar bar, out double bottom, out double top)
    {
        bottom = Coordinate(bar.Bottom);
        top = Coordinate(bar.Top);
        if (StackGap > 0)
        {
            var half = StackGap / 2;
            if (bar.Value >= 0)
            {
                var outer = (StackTops is null) || (StackTops.TryGetValue(bar.StackSlot, out var stack) && bar.Top.Equals(stack.Positive));
                bottom += bar.Bottom.Equals(0d) ? 0 : half;
                top -= outer ? 0 : half;
            }
            else
            {
                var outer = (StackTops is null) || (StackTops.TryGetValue(bar.StackSlot, out var stack) && bar.Bottom.Equals(stack.Negative));
                top -= bar.Top.Equals(0d) ? 0 : half;
                bottom += outer ? 0 : half;
            }

            if (top <= bottom)
            {
                return false;
            }
        }

        return true;
    }

    private (double Bottom, double Top) Clamp(double bottom, double top)
    {
        var low = Math.Min(Math.Max(bottom, RangeLow), top);
        return (low, Math.Max(Math.Min(top, RangeHigh), low));
    }

    private (double Bottom, double Top) Thicken(double bottom, double top)
    {
        var center = (bottom + top) / 2;
        return (center - (MinimumLength / 2), center + (MinimumLength / 2));
    }

    private bool IsThin(in SeriesBar bar) =>
        (Kind == ChartSeriesKind.RangeBar) && (Coordinate(bar.Top) - Coordinate(bar.Bottom) < MinimumLength);

    private bool IsClipped(in SeriesBar bar) =>
        (Kind is ChartSeriesKind.Bar or ChartSeriesKind.RangeBar) && ((Coordinate(bar.Bottom) < RangeLow) || (Coordinate(bar.Top) > RangeHigh));

    private double Coordinate(double value) => Log ? LogScale.Coordinate(value) : value;
}

internal readonly record struct MarkerView(long Key, double X, double Size, string XText, string YText, string Cx, string Cy, string R, string? Path, string? OutsideText)
{
    public string? Color { get; init; }

    public string? Class { get; init; }
}

internal readonly record struct DataLabelKey(SeriesState State, long Sequence, bool Low);

internal readonly record struct DataLabelView(DataLabelKey Key, string X, string Y, string? Fill, string Text)
{
    public string Class { get; init; } = "mussel-data-label";
}

internal readonly record struct SelectionPick(int Id, SeriesState? State, long Sequence, double X);

internal sealed class SelectionPicks
{
    private readonly HashSet<(SeriesState State, long Sequence)> points = [];

    private readonly HashSet<double> positions = [];

    public void Clear()
    {
        points.Clear();
        positions.Clear();
    }

    public void Add(SeriesState state, long sequence) => points.Add((state, sequence));

    public bool Add(double x) => positions.Add(x);

    public bool Contains(SeriesState state, long sequence, double x) => points.Contains((state, sequence)) || positions.Contains(x);
}

internal readonly record struct SelectionMarkKey(SeriesState State, int Id, bool Low);

internal readonly record struct SelectionMarkView(SelectionMarkKey Key, string X, string Y, string R, string? Path, string Color);

internal readonly record struct AxisLabel(string Position, string Text, string? Transform = null);

internal sealed record AxisTitleView(string Text, string X, string Y, string Anchor, string? Transform, IReadOnlyList<AxisTitleMarker> Markers, ScrollAnchor Place);

internal readonly record struct AxisTitleMarker(string Cx, string Cy, string Color);

internal readonly record struct TickMark(string X1, string Y1, string X2, string Y2);

internal readonly record struct ThresholdLine(string X1, string Y1, string X2, string Y2, string LabelX, string LabelY, string Class, string? Color, string? Label);

internal readonly record struct ThresholdBand(string X, string Y, string Width, string Height, string Class, string? Color);

internal readonly record struct LivePoint(string X, string Y, string Color);

internal sealed record LegendRow(ChartSeries Series, string Title, string Color, bool Hidden, bool Dot, bool Dashed, bool Secondary, List<string> Values, int Index, double SortValue);

internal readonly record struct LegendColumn(ChartLegendSortKey Key, string Text);
