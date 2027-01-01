namespace MusselChart;

using MusselChart.Internal;

public sealed partial class MusselChartView
{
    private const int NoShift = Int32.MinValue;

    private const int MaxTimeShift = 62;

    private const int MaxNumberShift = 1000;

    private const double KeptShiftRatio = 0.4;

    private readonly List<SeriesState> downsampledGroup = [];

    private readonly List<int> groupCursors = [];

    private readonly List<int> groupEnds = [];

    private readonly List<int> groupRuns = [];

    private readonly List<int> keptIndexes = [];

    private readonly List<long> keptKeys = [];

    private int downsampleShift = NoShift;

    private double bucketOrigin;

    private DownsampleWindow downsampleWindow;

    private DownsampleLevel drawnLevel;

    private double drawnLength;

    private double drawnScale;

    private double PositionLength => drawnLength > 0 ? drawnLength : Orientation == ChartOrientation.Horizontal ? Height : Width;

    private bool AppendsInOrder()
    {
        foreach (var (state, _, start, count) in reads)
        {
            if (state.Downsampled && !IsAscending(state, state.Data, start, count))
            {
                return false;
            }
        }

        return true;
    }

    private bool ResumesCurve()
    {
        foreach (var (state, _, start, count) in reads)
        {
            if (!state.ConnectsNulls || state.Downsampled || !state.Visible || (state.Series.StackKey is null) || (state.Series.Options.Interpolation != ChartLineInterpolation.Smooth) || (state.Points.Count == 0) || Double.IsFinite(state.Points[^1].Value))
            {
                continue;
            }

            for (var i = start; i < start + count; i++)
            {
                if (Double.IsFinite(state.Data[i].Value))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool IsAscending(SeriesState? appendedTo, List<ChartPointData> data, int start, int count)
    {
        var time = xKind == ChartXKind.Time;
        var lastTicks = Int64.MinValue;
        var lastNumber = Double.NegativeInfinity;
        if ((appendedTo is not null) && (appendedTo.Points.Count > 0))
        {
            lastTicks = appendedTo.Points[^1].Ticks;
            lastNumber = appendedTo.Points[^1].X;
        }

        for (var i = start; i < start + count; i++)
        {
            var point = data[i];
            if (time)
            {
                if (point.Ticks < lastTicks)
                {
                    return false;
                }

                lastTicks = point.Ticks;
            }
            else
            {
                if (!Double.IsFinite(point.Number) || (point.Number < lastNumber))
                {
                    return false;
                }

                lastNumber = point.Number;
            }
        }

        return true;
    }

    private void ChooseDownsampled(List<SeriesState> ordered)
    {
        foreach (var state in ordered)
        {
            state.Downsampled = false;
        }

        if ((Downsampling != ChartDownsampling.Auto) || (xKind is not (ChartXKind.Time or ChartXKind.Number)))
        {
            return;
        }

        foreach (var (state, _, start, count) in reads)
        {
            var series = state.Series;
            state.Downsampled = state.Visible && IsLineKind(series.Kind) && (series.XKind == xKind) && IsAscending(null, state.Data, start, count);
        }

        foreach (var state in ordered)
        {
            if (!state.Downsampled || (state.Series.StackKey is null))
            {
                continue;
            }

            foreach (var other in ordered)
            {
                if (other.Visible && !other.Downsampled && IsSameStack(state.Series, other.Series))
                {
                    state.Downsampled = false;
                    break;
                }
            }
        }
    }

    private static bool IsSameStack(ChartSeries series, ChartSeries other) =>
        (other.Kind == series.Kind) && (other.YAxis == series.YAxis) && String.Equals(other.StackKey, series.StackKey, StringComparison.Ordinal);

    private void DownsampleRead(bool rebuilt)
    {
        if (!HasDownsampled())
        {
            downsampleShift = NoShift;
            return;
        }

        var window = ResolveDownsampleWindow();
        var (first, last) = MeasureDownsampledSpan();
        var start = Double.IsFinite(window.Start) ? window.Start : first;
        var end = Double.IsFinite(window.End) ? window.End : last;
        var shift = ChooseShift((end - start) / PositionLength, downsampleShift, xKind == ChartXKind.Time);
        var reset = rebuilt || (shift != downsampleShift) || !window.HasSameEnds(downsampleWindow);
        downsampleShift = shift;
        Downsample(reset, window);
    }

    private bool Restep()
    {
        if (!HasDownsampled() || !(drawnScale > 0))
        {
            return false;
        }

        var target = (xKind == ChartXKind.Time ? TimeSpan.TicksPerSecond : 1) / drawnScale;
        var shift = ChooseShift(target, downsampleShift, xKind == ChartXKind.Time);
        if (shift == downsampleShift)
        {
            return false;
        }

        downsampleShift = shift;
        return true;
    }

    private bool HasDownsampled()
    {
        foreach (var state in orderedStates)
        {
            if (state.Downsampled)
            {
                return true;
            }
        }

        return false;
    }

    private static int ChooseShift(double target, int current, bool time)
    {
        if (!(target > 0) || Double.IsInfinity(target))
        {
            return NoShift;
        }

        if ((current != NoShift) && (Math.ScaleB(1d, current) <= target) && (Math.ScaleB(1d, current) > target * KeptShiftRatio))
        {
            return current;
        }

        var shift = (int)Math.Floor(Math.Log2(target));
        if (Math.ScaleB(1d, shift) > target)
        {
            shift--;
        }

        return time ? Math.Clamp(shift, 0, MaxTimeShift) : Math.Clamp(shift, -MaxNumberShift, MaxNumberShift);
    }

    private DownsampleWindow ResolveDownsampleWindow()
    {
        if (xKind == ChartXKind.Time)
        {
            var (fixedStart, fixedEnd, size) = FixedTimeEnds();
            double? start = fixedStart;
            double? end = fixedEnd;
            if (size is { } window)
            {
                var (_, last) = MeasureDownsampledSpan();
                start = (end ?? last) - window.Ticks;
            }

            return new DownsampleWindow(start ?? Double.NegativeInfinity, end ?? Double.PositiveInfinity, fixedStart, fixedEnd, size?.Ticks);
        }

        var numeric = xAxis as NumericAxisBase;
        var (low, high) = ChartRange.FixedEnds(numeric?.Minimum, numeric?.Maximum);
        return new DownsampleWindow(low ?? Double.NegativeInfinity, high ?? Double.PositiveInfinity, low, high, null);
    }

    private (double First, double Last) MeasureDownsampledSpan()
    {
        var first = Double.PositiveInfinity;
        var last = Double.NegativeInfinity;
        foreach (var state in orderedStates)
        {
            if (!state.Downsampled)
            {
                continue;
            }

            var points = state.Points;
            foreach (var point in points)
            {
                if (Double.IsFinite(point.Value))
                {
                    first = Math.Min(first, PositionOf(point));
                    break;
                }
            }

            for (var i = points.Count - 1; i >= 0; i--)
            {
                if (Double.IsFinite(points[i].Value))
                {
                    last = Math.Max(last, PositionOf(points[i]));
                    break;
                }
            }
        }

        return (first, last);
    }

    private double PositionOf(in SeriesPoint point) => xKind == ChartXKind.Time ? point.Ticks : point.X;

    private long KeyOf(in SeriesPoint point) => xKind == ChartXKind.Time ? point.Ticks : BitConverter.DoubleToInt64Bits(point.X);

    private long BucketOf(in SeriesPoint point)
    {
        if (downsampleShift == NoShift)
        {
            return point.Sequence;
        }

        return xKind == ChartXKind.Time ? point.Ticks >> downsampleShift : (long)(Math.Floor(Math.ScaleB(point.X, -downsampleShift)) - bucketOrigin);
    }

    private void Downsample(bool reset) => Downsample(reset, ResolveDownsampleWindow());

    private void Downsample(bool reset, in DownsampleWindow window)
    {
        var drawn = drawnLevel;
        downsampleWindow = window;
        if ((xKind == ChartXKind.Number) && (downsampleShift != NoShift))
        {
            var (first, _) = MeasureDownsampledSpan();
            var origin = Double.IsFinite(first) ? Math.Floor(Math.ScaleB(first, -downsampleShift)) : 0;
            reset |= !origin.Equals(bucketOrigin);
            bucketOrigin = origin;
        }

        var level = new DownsampleLevel(downsampleShift, window.FixedStart, window.FixedEnd, window.Size, bucketOrigin);
        drawnLevel = level;

        var ordered = orderedStates;
        for (var i = 0; i < ordered.Count; i++)
        {
            var state = ordered[i];
            if (!state.Downsampled || IsGrouped(ordered, i))
            {
                continue;
            }

            var group = downsampledGroup;
            group.Clear();
            group.Add(state);
            if (state.Series.StackKey is not null)
            {
                for (var j = i + 1; j < ordered.Count; j++)
                {
                    if (ordered[j].Downsampled && IsSameStack(state.Series, ordered[j].Series))
                    {
                        group.Add(ordered[j]);
                    }
                }
            }

            if (reset)
            {
                var restored = true;
                foreach (var member in group)
                {
                    member.HoldDashes();
                    member.StoreLevel(drawn, level);
                    member.ClearDrawn();
                    restored &= member.HasLevel(level);
                }

                if (restored)
                {
                    foreach (var member in group)
                    {
                        member.RestoreLevel(level);
                    }
                }
            }

            DownsampleGroup(group, window);
            foreach (var member in group)
            {
                member.MarkDrawn();
            }
        }
    }

    private static bool IsGrouped(List<SeriesState> ordered, int index)
    {
        var series = ordered[index].Series;
        if (series.StackKey is null)
        {
            return false;
        }

        for (var i = 0; i < index; i++)
        {
            if (ordered[i].Downsampled && IsSameStack(series, ordered[i].Series))
            {
                return true;
            }
        }

        return false;
    }

    private void DownsampleGroup(List<SeriesState> group, in DownsampleWindow window)
    {
        groupCursors.Clear();
        groupEnds.Clear();
        groupRuns.Clear();
        var open = true;
        foreach (var member in group)
        {
            var points = member.Points;
            var from = member.ScanFrom < 0 ? 0 : FindSequence(points, member.ScanFrom);
            if (Double.IsFinite(window.Start))
            {
                from = Math.Max(from, member.SkipNulls(FindPosition(points, window.Start, false) - 1, -1));
            }

            var to = points.Count - 1;
            if (Double.IsFinite(window.End))
            {
                var beyond = FindPosition(points, window.End, true);
                open &= beyond >= points.Count;
                to = Math.Min(to, member.SkipNulls(beyond, 1));
            }

            groupCursors.Add(from);
            groupEnds.Add(to);
            groupRuns.Add(from);
        }

        var provisional = false;
        while (true)
        {
            var found = false;
            var bucket = 0L;
            for (var m = 0; m < group.Count; m++)
            {
                if (groupCursors[m] <= groupEnds[m])
                {
                    var candidate = BucketOf(group[m].Points[groupCursors[m]]);
                    bucket = found ? Math.Min(bucket, candidate) : candidate;
                    found = true;
                }
            }

            if (!found)
            {
                break;
            }

            var last = true;
            for (var m = 0; m < group.Count; m++)
            {
                var points = group[m].Points;
                var run = groupCursors[m];
                while ((run <= groupEnds[m]) && (BucketOf(points[run]) == bucket))
                {
                    run++;
                }

                groupRuns[m] = run;
                last &= run > groupEnds[m];
            }

            provisional = last && open;
            EmitBucket(group, provisional);
            for (var m = 0; m < group.Count; m++)
            {
                groupCursors[m] = groupRuns[m];
            }
        }

        for (var m = 0; m < group.Count; m++)
        {
            var member = group[m];
            if ((provisional && member.HasProvisional) || (groupEnds[m] < 0))
            {
                continue;
            }

            member.ScanFrom = Math.Max(member.ScanFrom, member.Points[groupEnds[m]].Sequence + 1);
        }
    }

    private void EmitBucket(List<SeriesState> group, bool provisional)
    {
        if (group.Count == 1)
        {
            var state = group[0];
            var from = groupCursors[0];
            var to = groupRuns[0];
            if (from >= to)
            {
                return;
            }

            keptIndexes.Clear();
            CollectKept(state, from, to, state.ConnectsNulls);
            BeginEmit(state, from, provisional);
            foreach (var index in keptIndexes)
            {
                EmitPoint(state, index);
            }

            EndEmit(state, provisional);
            return;
        }

        keptKeys.Clear();
        for (var m = 0; m < group.Count; m++)
        {
            keptIndexes.Clear();
            var points = group[m].Points;
            CollectKept(group[m], groupCursors[m], groupRuns[m], false);
            foreach (var index in keptIndexes)
            {
                keptKeys.Add(KeyOf(points[index]));
            }
        }

        for (var m = 0; m < group.Count; m++)
        {
            var state = group[m];
            var from = groupCursors[m];
            var to = groupRuns[m];
            if (from >= to)
            {
                continue;
            }

            BeginEmit(state, from, provisional);
            for (var i = from; i < to; i++)
            {
                var point = state.Points[i];
                if (!Double.IsFinite(point.Value) || keptKeys.Contains(KeyOf(point)))
                {
                    EmitPoint(state, i);
                }
            }

            EndEmit(state, provisional);
        }
    }

    private void CollectKept(SeriesState state, int from, int to, bool connected)
    {
        var points = state.Points;
        var range = state.Series.Kind == ChartSeriesKind.RangeArea;
        var first = -1;
        var low = -1;
        var high = -1;
        var last = -1;
        for (var i = from; i < to; i++)
        {
            var point = points[i];
            if (!Double.IsFinite(point.Value))
            {
                if (connected)
                {
                    continue;
                }

                AddKept(first, low, high, last);
                first = -1;
                keptIndexes.Add(i);
                continue;
            }

            if ((first >= 0) && state.IsCut(points[last], point))
            {
                AddKept(first, low, high, last);
                first = -1;
            }

            if (first < 0)
            {
                first = i;
                low = i;
                high = i;
            }
            else if (range)
            {
                low = point.Bottom < points[low].Bottom ? i : low;
                high = point.Top > points[high].Top ? i : high;
            }
            else if (point.Top < points[low].Top)
            {
                low = i;
            }
            else if (point.Top > points[high].Top)
            {
                high = i;
            }

            last = i;
        }

        AddKept(first, low, high, last);
    }

    private void AddKept(int first, int low, int high, int last)
    {
        if (first < 0)
        {
            return;
        }

        keptIndexes.Add(first);
        var lower = Math.Min(low, high);
        var upper = Math.Max(low, high);
        if (lower > first)
        {
            keptIndexes.Add(lower);
        }

        if (upper > lower)
        {
            keptIndexes.Add(upper);
        }

        if (last > Math.Max(upper, first))
        {
            keptIndexes.Add(last);
        }
    }

    private static void BeginEmit(SeriesState state, int from, bool provisional)
    {
        if (provisional)
        {
            state.BeginProvisional(state.Points[from].Sequence);
            state.ScanFrom = state.Points[from].Sequence;
        }
    }

    private static void EndEmit(SeriesState state, bool provisional)
    {
        if (provisional)
        {
            state.EndProvisional();
        }
    }

    private void EmitPoint(SeriesState state, int index)
    {
        var point = state.Points[index];
        if (!Double.IsFinite(point.Value))
        {
            state.Gap = state.Gap || !state.ConnectsNulls;
            return;
        }

        state.Gap = state.Gap || state.StartsLine(index);

        var log = IsLogOf(state);
        var text = FormatX(point.X);
        var (top, bottom) = Place(state, point.Top, point.Bottom, log);
        var entry = new ChunkPoint(point.Sequence, text, PlaceX(point.X), top, bottom)
        {
            Owner = point.Owner,
            Thinned = true
        };
        AddChunkPoint(state, entry, state.Series.StackKey is not null);
        if ((state.Series.Kind != ChartSeriesKind.RangeArea) && (!log || (point.Top > 0)))
        {
            state.PointMarks.Add(new PointMark(point.Sequence, text, top));
        }
    }

    private static int FindSequence(List<SeriesPoint> points, long sequence)
    {
        var low = 0;
        var high = points.Count;
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (points[middle].Sequence < sequence)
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

    private int FindPosition(List<SeriesPoint> points, double position, bool after)
    {
        var low = 0;
        var high = points.Count;
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            var value = PositionOf(points[middle]);
            if (after ? value <= position : value < position)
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

    private readonly record struct DownsampleWindow(double Start, double End, double? FixedStart, double? FixedEnd, double? Size)
    {
        public bool HasSameEnds(in DownsampleWindow other) => Nullable.Equals(FixedStart, other.FixedStart) && Nullable.Equals(FixedEnd, other.FixedEnd) && Nullable.Equals(Size, other.Size);
    }
}
