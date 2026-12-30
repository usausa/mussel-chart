namespace MusselChart;

using System.Globalization;
using System.Runtime.InteropServices;

using MusselChart.Internal;

public sealed partial class MusselChartView
{
    private const int ChunkSize = 32;

    private const long RebaseTicks = 100_000 * TimeSpan.TicksPerSecond;

    private readonly Dictionary<ChartSeries, SeriesState> states = new(ReferenceEqualityComparer.Instance);

    private readonly List<SeriesState> orderedStates = [];

    private readonly List<(SeriesState State, ChartBufferRead Read, int Start, int Count)> reads = [];

    private readonly Dictionary<IChartBuffer, ChartBufferMark> marks = [];

    private readonly Dictionary<(ChartSeriesKind Kind, string Group, ChartAxisTarget Axis), Dictionary<long, StackTop>> stacks = [];

    private readonly Dictionary<(ChartSeriesKind Kind, string Group, ChartAxisTarget Axis), Dictionary<long, StackTop>> totals = [];

    private readonly Dictionary<string, int> categoryIndexes = new(StringComparer.Ordinal);

    private readonly List<string> categories = [];

    private readonly WrittenScale positionScale = new();

    private readonly WrittenScale valueScale = new();

    private readonly WrittenScale secondaryValueScale = new();

    private bool rebuildRequired = true;

    private bool refreshRequested;

    private bool redrawRequired;

    private long baseTicks;

    private double positionOrigin;

    private bool originPinned;

    private double valueBase;

    private bool hasValueBase;

    private double secondaryValueBase;

    private bool hasSecondaryValueBase;

    private ChartXKind xKind;

    private ChartStackMode stackMode;

    private bool primaryLog;

    private bool secondaryLog;

    private TimeZoneInfo? readZone;

    private void SyncData()
    {
        var rezoned = !zone.Equals(readZone);
        readZone = zone;
        var refresh = refreshRequested;
        refreshRequested = false;
        var ordered = orderedStates;
        ordered.Clear();
        hasSecondaryAxis = secondaryAxis is not null;
        foreach (var series in seriesList)
        {
            hasSecondaryAxis = hasSecondaryAxis || (series.YAxis == ChartAxisTarget.Secondary);
            WatchSource(series.Source);
            if (!states.TryGetValue(series, out var state))
            {
                state = new SeriesState(series);
                states[series] = state;
                rebuildRequired = true;
            }

            var visible = series.IsVisible && !hiddenSeries.Contains(series);
            if (visible != state.Visible)
            {
                state.Visible = visible;
                rebuildRequired = true;
            }

            if (rezoned || refresh || (state.DataVersion != series.DataVersion) || !ReferenceEquals(state.Source, series.Source))
            {
                state.Stale = true;
            }

            ordered.Add(state);
        }

        BeginRender();
        var kind = ResolveXKind();
        if ((kind != xKind) || (stackMode != StackMode))
        {
            xKind = kind;
            stackMode = StackMode;
            rebuildRequired = true;
            originPinned = false;
            primary.ClearFrame();
            secondary.ClearFrame();
        }

        var log = IsLogAxis(yAxis, false, ordered);
        var secondaryLogged = IsLogAxis(secondaryAxis, true, ordered);
        if ((log != primaryLog) || (secondaryLogged != secondaryLog))
        {
            primaryLog = log;
            secondaryLog = secondaryLogged;
            rebuildRequired = true;
            primary.ClearFrame();
            secondary.ClearFrame();
        }

        primary.Prepare(yAxis, primaryLog);
        secondary.Prepare(secondaryAxis, secondaryLog);
        PrepareAnnotations();
        var appendable = (xKind == ChartXKind.Time) && (stackMode == ChartStackMode.Normal) && StacksShareSources(ordered);
        var appended = Read(ordered);
        var rebuild = rebuildRequired || !appendable || !appended || !AppendsInOrder() || ResumesCurve() || !CanRevise();
        if (!rebuild && (OldestVisibleTicks() is { } oldest) && (oldest - baseTicks > RebaseTicks))
        {
            rebuild = true;
        }

        tipOutdated |= rebuild;
        if (rebuild)
        {
            ReadAll();
            stacks.Clear();
            totals.Clear();
            categories.Clear();
            categoryIndexes.Clear();
            foreach (var state in ordered)
            {
                state.Clear();
                state.ApplyGaps(xKind == ChartXKind.Time);
            }

            var leftmost = Double.PositiveInfinity;
            var rightmost = Double.NegativeInfinity;
            if (xKind != ChartXKind.Time)
            {
                foreach (var (state, _, start, count) in reads)
                {
                    var numeric = state.Visible && (state.Series.XKind == ChartXKind.Number);
                    state.Named = (xKind == ChartXKind.Category) && HasNames(CollectionsMarshal.AsSpan(state.Data).Slice(start, count));
                    foreach (ref readonly var point in CollectionsMarshal.AsSpan(state.Data).Slice(start, count))
                    {
                        if (numeric && Double.IsFinite(point.Number))
                        {
                            leftmost = Math.Min(leftmost, point.Number);
                            rightmost = Math.Max(rightmost, point.Number);
                        }

                        if (state.Named)
                        {
                            AddCategory(point.Category ?? string.Empty);
                        }
                    }
                }
            }

            var pinnedTicks = originPinned && (xKind == ChartXKind.Time) ? ToTicks(positionOrigin) : 0;
            baseTicks = (xKind == ChartXKind.Time) && (OldestVisibleTicks() is { } first) ? first - (first % TimeSpan.TicksPerSecond) : 0;
            if (!originPinned)
            {
                positionOrigin = (xKind == ChartXKind.Number) && Double.IsFinite(leftmost) ? leftmost : 0;
            }
            else if (xKind == ChartXKind.Time)
            {
                positionOrigin = ToSeconds(pinnedTicks);
            }

            EstimatePositionScale(leftmost, rightmost);
            WriteBase();
            valueBase = 0;
            secondaryValueBase = 0;
            hasValueBase = false;
            hasSecondaryValueBase = false;
            primary.ClearReads();
            secondary.ClearReads();
            if (stackMode == ChartStackMode.Percent)
            {
                CollectTotals();
            }

            ChooseDownsampled(ordered);
        }
        else
        {
            foreach (var state in ordered)
            {
                state.RetractProvisional();
            }

            foreach (var (state, read, _, count) in reads)
            {
                if (read.Revised > 0)
                {
                    tipOutdated = true;
                    redrawRequired |= state.Retract(read.Sequence - count + 1);
                }
            }
        }

        if (!hasValueBase && (MeasureReads(ChartAxisTarget.Primary, primaryLog) is { } primaryReads))
        {
            valueBase = primary.ResolveOrigin(primaryReads.Lowest);
            hasValueBase = true;
            EstimateValueScale(valueScale, primary, primaryReads, valueBase);
        }

        if (!hasSecondaryValueBase && (MeasureReads(ChartAxisTarget.Secondary, secondaryLog) is { } secondaryReads))
        {
            secondaryValueBase = secondary.ResolveOrigin(secondaryReads.Lowest);
            hasSecondaryValueBase = true;
            EstimateValueScale(secondaryValueScale, secondary, secondaryReads, secondaryValueBase);
        }

        foreach (var (state, read, start, count) in reads)
        {
            var first = read.Sequence - count + 1;
            var data = state.Data;
            for (var i = 0; i < count; i++)
            {
                Append(state, data[start + i], first + i, i);
            }

            var kept = read.Sequence - read.Count + 1;
            state.Source = state.Series.Source;
            state.Sequence = read.Sequence;
            state.Generation = read.Generation;
            state.Trim(kept);
            state.TrimData(kept);
        }

        if (xKind == ChartXKind.Time)
        {
            PruneStacks(ordered);
        }

        DownsampleRead(rebuild || redrawRequired);
        redrawRequired = false;
        rebuildRequired = false;
    }

    private bool IsLogAxis(NumericAxis? axis, bool secondaryTarget, List<SeriesState> ordered)
    {
        if ((axis?.ScaleDistribution != ChartScaleDistribution.Log) || (stackMode != ChartStackMode.Percent))
        {
            return axis?.ScaleDistribution == ChartScaleDistribution.Log;
        }

        var stacked = false;
        foreach (var state in ordered)
        {
            if (state.Visible && ((state.Series.YAxis == ChartAxisTarget.Secondary) == secondaryTarget))
            {
                if (state.Series.StackKey is null)
                {
                    return true;
                }

                stacked = true;
            }
        }

        return !stacked;
    }

    private static double CoordinateOf(double value, bool log) => log ? LogScale.Coordinate(value) : value;

    private bool CanRevise()
    {
        foreach (var (state, read, _, _) in reads)
        {
            if ((read.Revised > 0) && state.Visible && (state.Series.StackKey is not null))
            {
                return false;
            }
        }

        return true;
    }

    private static bool StacksShareSources(List<SeriesState> ordered)
    {
        for (var i = 0; i < ordered.Count; i++)
        {
            var series = ordered[i].Series;
            if (!ordered[i].Visible || (series.StackKey is not { } key))
            {
                continue;
            }

            for (var j = i + 1; j < ordered.Count; j++)
            {
                var other = ordered[j].Series;
                if (ordered[j].Visible && (other.Kind == series.Kind) && (other.YAxis == series.YAxis) && String.Equals(other.StackKey, key, StringComparison.Ordinal) && !ReferenceEquals(other.Source, series.Source))
                {
                    return false;
                }
            }
        }

        return true;
    }

    private long? OldestVisibleTicks()
    {
        long? oldest = null;
        foreach (var (state, read, start, count) in reads)
        {
            if (state.Visible && (FirstTicks(state, read.Sequence - read.Count + 1, start, count) is { } first))
            {
                oldest = Math.Min(oldest ?? first, first);
            }
        }

        return oldest;
    }

    private long? NewestVisibleTicks()
    {
        long? newest = null;
        foreach (var (state, _, start, count) in reads)
        {
            for (var i = start + count - 1; state.Visible && (i >= start); i--)
            {
                var time = state.Data[i].Ticks;
                if (time != 0)
                {
                    newest = Math.Max(newest ?? time, time);
                    break;
                }
            }
        }

        return newest;
    }

    private static long? FirstTicks(SeriesState state, long kept, int start, int count)
    {
        foreach (var point in state.Points)
        {
            if ((point.Sequence >= kept) && (point.Ticks != 0))
            {
                return point.Ticks;
            }
        }

        var data = state.Data;
        for (var i = start; i < start + count; i++)
        {
            if (data[i].Ticks != 0)
            {
                return data[i].Ticks;
            }
        }

        return null;
    }

    private ChartXKind ResolveXKind() => xAxis switch
    {
        DateTimeAxis => ChartXKind.Time,
        CategoryAxis => ChartXKind.Category,
        NumericXAxis => ChartXKind.Number,
        _ => seriesList.Count > 0 ? seriesList[0].XKind : ChartXKind.Time
    };

    private bool Read(List<SeriesState> ordered)
    {
        reads.Clear();
        marks.Clear();
        foreach (var state in ordered)
        {
            if (state.Series.Source is IChartBuffer buffer)
            {
                marks.TryAdd(buffer, buffer.Mark());
            }
        }

        var appended = true;
        foreach (var state in ordered)
        {
            var series = state.Series;
            var data = state.Data;
            var count = data.Count;
            ChartBufferMark? until = series.Source is IChartBuffer buffer ? marks[buffer] : null;
            var read = series.ReadPoints(state.Stale ? -1 : state.Sequence, state.Generation, until, LogOf(series.Source), zone, data);
            state.Stale = false;
            state.DataVersion = series.DataVersion;
            if (!read.Appended)
            {
                data.RemoveRange(0, count);
                appended = false;
                reads.Add((state, read, 0, data.Count));
                continue;
            }

            data.RemoveRange(count - read.Revised, read.Revised);
            reads.Add((state, read, count - read.Revised, data.Count - count + read.Revised));
        }

        foreach (var (buffer, mark) in marks)
        {
            AlignOldest(buffer, mark);
        }

        return appended;
    }

    private void ReadAll()
    {
        for (var i = 0; i < reads.Count; i++)
        {
            var (state, read, _, _) = reads[i];
            var count = Math.Min(read.Count, state.Data.Count);
            reads[i] = (state, read, state.Data.Count - count, count);
        }

        foreach (var (buffer, mark) in marks)
        {
            AlignOldest(buffer, mark);
        }
    }

    private void AlignOldest(IChartBuffer buffer, ChartBufferMark mark)
    {
        var oldest = Int64.MinValue;
        foreach (var (state, read, _, _) in reads)
        {
            if (ReferenceEquals(state.Series.Source, buffer) && (read.Generation == mark.Generation))
            {
                oldest = Math.Max(oldest, read.Sequence - read.Count + 1);
            }
        }

        for (var i = 0; i < reads.Count; i++)
        {
            var (state, read, start, count) = reads[i];
            if (ReferenceEquals(state.Series.Source, buffer) && (read.Generation == mark.Generation) && (read.Sequence - read.Count + 1 < oldest))
            {
                var kept = (int)Math.Max(read.Sequence - oldest + 1, 0);
                var dropped = Math.Max(count - kept, 0);
                reads[i] = (state, read with { Count = kept }, start + dropped, count - dropped);
            }
        }
    }

    private int AddCategory(string category)
    {
        if (!categoryIndexes.TryGetValue(category, out var index))
        {
            index = categories.Count;
            categoryIndexes.Add(category, index);
            categories.Add(category);
        }

        return index;
    }

    private static bool HasNames(ReadOnlySpan<ChartPointData> points)
    {
        foreach (ref readonly var point in points)
        {
            if (point.Category is not null)
            {
                return true;
            }
        }

        return false;
    }

    private int GetCategoryIndex(bool named, string? category, int position)
    {
        if (named)
        {
            return AddCategory(category ?? string.Empty);
        }

        while (categories.Count <= position)
        {
            categories.Add(string.Empty);
        }

        return position;
    }

    private double GetX(SeriesState state, in ChartPointData point, int position) => xKind switch
    {
        ChartXKind.Time => state.Series.XKind == ChartXKind.Time ? (point.Ticks - baseTicks) / (double)TimeSpan.TicksPerSecond : Double.NaN,
        ChartXKind.Number => state.Series.XKind == ChartXKind.Number ? point.Number : Double.NaN,
        _ => GetCategoryIndex(state.Named, point.Category, position)
    };

    private long GetStackSlot(double x, in ChartPointData point) =>
        xKind == ChartXKind.Time ? point.Ticks : BitConverter.DoubleToInt64Bits(x);

    private double PlaceX(double x) => (x - positionOrigin) * positionScale.Value;

    private string FormatX(double x) => xKind == ChartXKind.Time ? ChartFormat.Time(x - positionOrigin, positionScale.Value) : ChartFormat.Position(PlaceX(x));

    private void WriteBase()
    {
        var seconds = xKind == ChartXKind.Time ? (baseTicks - DateTime.UnixEpoch.Ticks) / TimeSpan.TicksPerSecond : 0;
        baseText = (seconds + positionOrigin).ToString(CultureInfo.InvariantCulture);
    }

    private bool PinOrigin(double start, double end, double pixels)
    {
        if (!(MeasureReach(start, end) * pixels > MaxPositionDistance))
        {
            return false;
        }

        var unit = pixels > MaxPositionDistance ? TimeSpan.TicksPerSecond : 1d;
        positionOrigin = xKind == ChartXKind.Time ? Math.Floor(start * unit) / unit : start;
        originPinned = true;
        return true;
    }

    private void RewritePositions(double previousOrigin)
    {
        (double X, string Text) Rewrite(SeriesState state, long sequence, double drawn)
        {
            var x = FindPoint(state, sequence)?.X ?? ((drawn / positionScale.Value) + previousOrigin);
            return (PlaceX(x), FormatX(x));
        }

        WriteBase();
        foreach (var state in orderedStates)
        {
            state.ForgetLevels();
            if (!state.Downsampled)
            {
                state.RewritePositions((sequence, drawn) => Rewrite(state, sequence, drawn), FormatX);
            }
        }
    }

    private double ValueBaseOf(SeriesState state) => state.Series.YAxis == ChartAxisTarget.Secondary ? secondaryValueBase : valueBase;

    private double ValueScaleOf(SeriesState state) => state.Series.YAxis == ChartAxisTarget.Secondary ? secondaryValueScale.Value : valueScale.Value;

    private bool IsLogOf(SeriesState state) => state.Series.YAxis == ChartAxisTarget.Secondary ? secondaryLog : primaryLog;

    private ValueReads? MeasureReads(ChartAxisTarget axis, bool log)
    {
        var percent = stackMode == ChartStackMode.Percent;
        var origin = Double.PositiveInfinity;
        var (low, high) = (Double.PositiveInfinity, Double.NegativeInfinity);
        var (stackLow, stackHigh) = (0d, 0d);
        var found = false;
        var fromZero = false;
        foreach (var (state, _, start, count) in reads)
        {
            var series = state.Series;
            if (!state.Visible || (series.YAxis != axis))
            {
                continue;
            }

            var range = IsRangeKind(series.Kind);
            var (lowest, highest) = (Double.PositiveInfinity, Double.NegativeInfinity);
            foreach (ref readonly var point in CollectionsMarshal.AsSpan(state.Data).Slice(start, count))
            {
                found = found || Double.IsFinite(point.Value);
                Include(point.Value, log, ref lowest, ref highest);
                if (range)
                {
                    Include(point.Low, log, ref lowest, ref highest);
                }
            }

            fromZero = fromZero || (series.Kind is ChartSeriesKind.Area or ChartSeriesKind.Bar);
            origin = Math.Min(origin, lowest);
            if (series.StackKey is not null)
            {
                stackLow += percent ? 0 : Math.Min(lowest, 0);
                stackHigh = percent ? 100 : stackHigh + Math.Max(highest, 0);
                (lowest, highest) = (stackLow, stackHigh);
            }

            low = Math.Min(low, lowest);
            high = Math.Max(high, highest);
        }

        if (!found)
        {
            return null;
        }

        if (log)
        {
            return Double.IsFinite(origin) ? new ValueReads(Math.Log10(origin), Math.Log10(origin), Math.Log10(high), fromZero) : default;
        }

        return new ValueReads(percent ? 0 : origin, low, high, fromZero);
    }

    private static void Include(double value, bool log, ref double lowest, ref double highest)
    {
        if (Double.IsFinite(value) && (!log || (value > 0)))
        {
            lowest = Math.Min(lowest, value);
            highest = Math.Max(highest, value);
        }
    }

    private void EstimatePositionScale(double leftmost, double rightmost)
    {
        switch (xKind)
        {
            case ChartXKind.Category:
                positionScale.Reset();
                break;
            case ChartXKind.Number:
                var scale = ResolveNumberScale(leftmost, rightmost, PositionLength);
                EstimatePositionScale(scale.Minimum, scale.Maximum, leftmost, rightmost);
                break;
            default:
                var oldest = OldestVisibleTicks();
                var newest = NewestVisibleTicks();
                var window = ResolveTimeWindow(FixedTimeEnds(), oldest, newest, 0);
                if (oldest is null)
                {
                    positionOrigin = Math.Floor(window.Start);
                    originPinned = false;
                }

                EstimatePositionScale(window.Start, window.End, oldest is { } first ? ToSeconds(first) : window.Start, newest is { } last ? ToSeconds(last) : window.End);
                break;
        }
    }

    private void EstimatePositionScale(double start, double end, double first, double last)
    {
        var pixels = PositionLength / (end - start);
        PinOrigin(start, end, pixels);
        positionScale.Estimate(pixels, MeasureReach(Math.Min(start, first), Math.Max(end, last)));
    }

    private void EstimateValueScale(WrittenScale scale, ValueAxisState axis, in ValueReads values, double origin)
    {
        var (length, spacing) = Orientation == ChartOrientation.Horizontal ? (Width, TickGenerator.HorizontalLabelSpacing) : (Height, TickGenerator.VerticalLabelSpacing);
        var range = ResolveValueRange(axis, values.Low, values.High, values.FromZero, length, spacing, null);
        scale.Estimate(length / (range.Maximum - range.Minimum), Math.Abs(Math.Max(range.Maximum, values.High) - origin));
    }

    private void CollectTotals()
    {
        foreach (var (state, _, start, count) in reads)
        {
            if (!state.Visible || (state.Series.StackKey is not { } stackKey))
            {
                continue;
            }

            var key = (state.Series.Kind, stackKey, state.Series.YAxis);
            if (!totals.TryGetValue(key, out var group))
            {
                group = [];
                totals[key] = group;
            }

            for (var i = 0; i < count; i++)
            {
                var point = state.Data[start + i];
                var x = GetX(state, point, i);
                if (!Double.IsFinite(x) || !Double.IsFinite(point.Value))
                {
                    continue;
                }

                var slot = GetStackSlot(x, point);
                var total = group.GetValueOrDefault(slot);
                group[slot] = point.Value >= 0 ? total with { Positive = total.Positive + point.Value } : total with { Negative = total.Negative - point.Value };
            }
        }
    }

    private void Append(SeriesState state, in ChartPointData point, long sequence, int position)
    {
        var kind = state.Series.Kind;
        var log = IsLogOf(state);
        var scale = ValueScaleOf(state);
        var x = GetX(state, point, position);
        var value = kind switch
        {
            ChartSeriesKind.RangeBar or ChartSeriesKind.RangeArea when !Double.IsFinite(point.Low) => Double.NaN,
            ChartSeriesKind.RangeBar or ChartSeriesKind.RangeArea => Math.Max(point.Low, point.Value),
            ChartSeriesKind.Bubble when !Double.IsFinite(point.Size) => Double.NaN,
            _ => point.Value
        };

        if (!Double.IsFinite(x))
        {
            value = Double.NaN;
        }

        var bottom = IsRangeKind(kind) ? Math.Min(point.Low, point.Value) : 0d;
        var top = value;
        var stackKey = state.Visible ? state.Series.StackKey : null;
        var slot = 0L;
        SeriesState? owner = null;
        var ownerSequence = 0L;
        if (!state.Downsampled && (kind == ChartSeriesKind.Area) && (stackKey is not null) && (state.Chunks.Count > 0) && (state.Chunks[^1].Last.Owner is { } previousOwner))
        {
            state.Chunks[^1].RefreshOwnerTangent(^1, GetOwnerTangent(previousOwner, state.Chunks[^1].Last.OwnerSequence, log) * scale / positionScale.Value);
        }

        if ((stackKey is not null) && Double.IsFinite(value))
        {
            slot = GetStackSlot(x, point);
            (top, bottom, owner, ownerSequence) = Stack((kind, stackKey, state.Series.YAxis), slot, value, state, sequence);
        }

        state.AddPoint(new SeriesPoint(sequence, point.Ticks, x, value, top, bottom) { Owner = owner });
        var finite = Double.IsFinite(value);
        var starts = finite && state.StartsLine(state.Points.Count - 1);
        if (state.Downsampled || !state.Visible)
        {
            return;
        }

        if (!finite)
        {
            state.Gap = state.Gap || !state.ConnectsNulls;
            return;
        }

        state.Gap = state.Gap || starts;

        var text = FormatX(x);
        var origin = ValueBaseOf(state);
        switch (kind)
        {
            case ChartSeriesKind.Bar:
            case ChartSeriesKind.RangeBar:
                AppendBar(state, text, sequence, x, bottom, top, value, slot, stackKey is not null, origin, scale, log);
                return;
            case ChartSeriesKind.Scatter:
            case ChartSeriesKind.Bubble:
                state.Markers.Add(new SeriesMarker(sequence, text, ChartFormat.Position((CoordinateOf(value, log) - origin) * scale), x, value, point.Size));
                state.MarkersSorted = false;
                return;
        }

        var (drawnTop, drawnBottom) = Place(state, top, bottom, log);
        var entry = new ChunkPoint(sequence, text, PlaceX(x), drawnTop, drawnBottom)
        {
            Owner = owner,
            OwnerSequence = ownerSequence,
            OwnerPrevious = GetOwnerPrevious(owner, ownerSequence),
            OwnerTangent = GetOwnerTangent(owner, ownerSequence, log) * scale / positionScale.Value
        };
        AddChunkPoint(state, entry, stackKey is not null);
        if ((kind != ChartSeriesKind.RangeArea) && (!log || (top > 0)))
        {
            state.PointMarks.Add(new PointMark(sequence, text, drawnTop));
        }
    }

    private (double Top, double Bottom) Place(SeriesState state, double top, double bottom, bool log)
    {
        var axis = AxisOf(state.Series);
        var origin = ValueBaseOf(state);
        var scale = ValueScaleOf(state);
        var low = state.Series.Kind is ChartSeriesKind.Area or ChartSeriesKind.RangeArea ? axis.Fit(CoordinateOf(bottom, log)) : CoordinateOf(bottom, log);
        return ((axis.Fit(CoordinateOf(top, log)) - origin) * scale, (low - origin) * scale);
    }

    private void AddChunkPoint(SeriesState state, in ChunkPoint entry, bool stacked)
    {
        var chunk = state.Chunks.Count > 0 ? state.Chunks[^1] : null;
        if ((chunk is null) || state.Gap || (chunk.Count >= ChunkSize))
        {
            var range = state.Series.Kind == ChartSeriesKind.RangeArea;
            var next = new SeriesChunk(entry.Sequence, ChunkSize + 1, state.Series.Options.Interpolation, range || (state.Series.Kind == ChartSeriesKind.Area), range || stacked, xKind == ChartXKind.Time);
            if ((chunk is not null) && !state.Gap)
            {
                next.Continue(chunk);
                chunk.Close(entry);
            }

            state.Chunks.Add(next);
            chunk = next;
        }

        chunk.Add(entry);
        state.Gap = false;
    }

    private void DropLeftPoints(List<SeriesState> visible, double start)
    {
        var limit = PlaceX(start);
        foreach (var state in visible)
        {
            var dropped = state.DropBefore(limit);
            for (var i = 0; i < dropped; i++)
            {
                var chunk = state.Chunks[i];
                if (chunk.First.Owner is { } owner)
                {
                    chunk.RefreshOwnerTangent(0, GetOwnerTangent(owner, chunk.First.OwnerSequence, IsLogOf(state)) * ValueScaleOf(state) / positionScale.Value);
                }
            }
        }
    }

    private static void AppendBar(SeriesState state, string text, long sequence, double x, double bottom, double top, double value, long slot, bool stacked, double origin, double scale, bool log)
    {
        var low = Math.Min(bottom, top);
        var high = Math.Max(bottom, top);
        var lowText = stacked ? null : ChartFormat.Position((CoordinateOf(low, log) - origin) * scale);
        var heightText = stacked ? null : ChartFormat.Position((CoordinateOf(high, log) - CoordinateOf(low, log)) * scale);
        state.Bars.Add(new SeriesBar(sequence, text, lowText, heightText, low, high, value, slot, x));
    }

    private static long GetOwnerPrevious(SeriesState? owner, long sequence)
    {
        if ((owner is null) || (!owner.ConnectsNulls && (owner.LongestGap == Int64.MaxValue)))
        {
            return sequence - 1;
        }

        var index = IndexOfSequence(owner.Points, sequence);
        var previous = index < 0 ? -1 : owner.FindLinked(index, -1);
        return previous < 0 ? -1 : owner.Points[previous].Sequence;
    }

    private static double GetOwnerTangent(SeriesState? owner, long sequence, bool log)
    {
        if ((owner is null) || (owner.Series.Options.Interpolation != ChartLineInterpolation.Smooth))
        {
            return 0;
        }

        var points = owner.Points;
        var index = IndexOfSequence(points, sequence);
        if (index < 0)
        {
            return 0;
        }

        var point = points[index];
        var before = owner.FindLinked(index, -1);
        var after = owner.FindLinked(index, 1);
        var previous = before >= 0 ? points[before] : point;
        var next = after >= 0 ? points[after] : point;
        return MonotoneCurve.Tangent(point.X, CoordinateOf(point.Top, log), before >= 0 ? previous.X : Double.NaN, CoordinateOf(previous.Top, log), after >= 0 ? next.X : Double.NaN, CoordinateOf(next.Top, log));
    }

    private (double Top, double Bottom, SeriesState? Owner, long OwnerSequence) Stack((ChartSeriesKind Kind, string Group, ChartAxisTarget Axis) key, long slot, double value, SeriesState state, long sequence)
    {
        if (!stacks.TryGetValue(key, out var tops))
        {
            tops = [];
            stacks[key] = tops;
        }

        var scaled = value;
        if ((stackMode == ChartStackMode.Percent) && totals.TryGetValue(key, out var group) && group.TryGetValue(slot, out var total))
        {
            var sum = value >= 0 ? total.Positive : total.Negative;
            scaled = sum > 0 ? value / sum * 100 : 0;
        }

        var current = tops.GetValueOrDefault(slot);
        if (value >= 0)
        {
            var top = current.Positive + scaled;
            tops[slot] = current with { Positive = top, PositiveOwner = state, PositiveSequence = sequence };
            return (top, current.Positive, current.PositiveOwner, current.PositiveSequence);
        }

        var low = current.Negative + scaled;
        tops[slot] = current with { Negative = low, NegativeOwner = state, NegativeSequence = sequence };
        return (low, current.Negative, current.NegativeOwner, current.NegativeSequence);
    }

    private void PruneStacks(List<SeriesState> ordered)
    {
        foreach (var (key, tops) in stacks)
        {
            var minimum = Int64.MaxValue;
            foreach (var state in ordered)
            {
                if ((state.Points.Count > 0) && (state.Series.Kind == key.Kind) && (state.Series.YAxis == key.Axis) && String.Equals(state.Series.StackKey, key.Group, StringComparison.Ordinal))
                {
                    minimum = Math.Min(minimum, state.Points[0].Ticks);
                }
            }

            foreach (var slot in tops.Keys)
            {
                if (slot < minimum)
                {
                    tops.Remove(slot);
                }
            }
        }
    }

    private readonly record struct ValueReads(double Lowest, double Low, double High, bool FromZero);
}
