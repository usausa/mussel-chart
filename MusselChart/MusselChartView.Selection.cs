namespace MusselChart;

using System.Globalization;

using Microsoft.AspNetCore.Components;

using MusselChart.Internal;

public sealed partial class MusselChartView
{
    private const double PointRadius = 22;

    private const double PlotTolerance = 1;

    private readonly SelectionTracker selection;

    private readonly List<SelectionPick> picked = [];

    private readonly SelectionPicks picks = new();

    private readonly List<SelectionMarkView> selectionMarks = [];

    public MusselChartView()
    {
        selection = new SelectionTracker(this);
    }

    [Parameter]
    public ChartSelectionMode SelectionMode { get; set; }

    [Parameter]
    public bool MultiSelectEnabled { get; set; }

    [Parameter]
    public object? SelectedItem { get; set; }

    [Parameter]
    public EventCallback<object?> SelectedItemChanged { get; set; }

    [Parameter]
    public IReadOnlyList<ChartSelection> SelectedItems { get; set; } = [];

    [Parameter]
    public EventCallback<IReadOnlyList<ChartSelection>> SelectedItemsChanged { get; set; }

    internal override bool Selectable => SelectionMode != ChartSelectionMode.None;

    internal override bool SeriesPickable => SelectionMode == ChartSelectionMode.Item;

    private protected override bool? OnTap(double x, double y, int? series)
    {
        if (SelectionMode == ChartSelectionMode.None)
        {
            return null;
        }

        var (state, sequence) = SelectionMode == ChartSelectionMode.Category ? HitColumn(x, y, series) : HitItem(x, y, series);
        var removed = (state is not null) && RemoveSelection(state, sequence);
        var added = !removed && (state is not null) && AddSelection(state, sequence);
        if (removed || added || selection.Clear())
        {
            StateHasChanged();
        }

        return added;
    }

    private protected override Task NotifySelectionAsync() => selection.Publish()
        ? selection.NotifyAsync(SelectedItemsChanged, IsBound(SelectedItemsChanged, nameof(SelectedItems)), SelectedItemChanged, IsBound(SelectedItemChanged, nameof(SelectedItem)))
        : Task.CompletedTask;

    private void ResolveSelection()
    {
        if (SelectionMode != ChartSelectionMode.None)
        {
            selection.Resolve(SelectionMode == ChartSelectionMode.Category);
        }
    }

    private bool AddSelection(SeriesState state, long sequence)
    {
        if (!state.Series.TryGetItem(sequence, state.Generation, out var item) || (item is null))
        {
            return false;
        }

        selection.Add(SelectionMode == ChartSelectionMode.Item ? state.Series : null, item, state.Series, sequence);
        return true;
    }

    private bool RemoveSelection(SeriesState state, long sequence)
    {
        var removed = false;
        for (var i = selection.Count - 1; i >= 0; i--)
        {
            if (selection[i].Found && IsSelected(selection[i].Owner!, selection[i].Sequence, state, sequence))
            {
                selection.RemoveAt(i);
                removed = true;
            }
        }

        return removed;
    }

    private bool IsSelected(ChartSeries owner, long selected, SeriesState state, long sequence)
    {
        if (SelectionMode == ChartSelectionMode.Item)
        {
            return ReferenceEquals(owner, state.Series) && (selected == sequence);
        }

        return TryGetPoint(state, sequence, out var point) && states.TryGetValue(owner, out var current) && TryGetPoint(current, selected, out var other) && point.X.Equals(other.X);
    }

    private void PrepareSelection()
    {
        picked.Clear();
        picks.Clear();
        if (SelectionMode == ChartSelectionMode.None)
        {
            return;
        }

        var several = selection.Count > 1;
        for (var i = 0; i < selection.Count; i++)
        {
            var entry = selection[i];
            if (!entry.Found || !states.TryGetValue(entry.Owner!, out var state) || !TryGetPoint(state, entry.Sequence, out var point))
            {
                continue;
            }

            if (SelectionMode == ChartSelectionMode.Category)
            {
                if (Double.IsFinite(point.X) && (!several || picks.Add(point.X)))
                {
                    picked.Add(new SelectionPick(entry.Id, null, -1, point.X));
                }
            }
            else if (state.Visible)
            {
                if (several)
                {
                    picks.Add(state, entry.Sequence);
                }

                picked.Add(new SelectionPick(entry.Id, state, entry.Sequence, Double.NaN));
            }
        }
    }

    private string SeriesClassOf(SeriesState state, ChartSeriesKind kind)
    {
        if ((picked.Count == 0) || (picked[0].State is null) || !IsLineKind(kind))
        {
            return "mussel-series";
        }

        foreach (var pick in picked)
        {
            if (ReferenceEquals(pick.State, state))
            {
                return "mussel-series";
            }
        }

        return "mussel-series mussel-dimmed";
    }

    private bool IsPicked(SeriesState state, long key, double x) => picked.Count switch
    {
        0 => false,
        1 => (ReferenceEquals(state, picked[0].State) && (key == picked[0].Sequence)) || x.Equals(picked[0].X),
        _ => picks.Contains(state, key, x)
    };

    private void ArrangeSelectionMarks(in PositionRange position)
    {
        selectionMarks.Clear();
        if (picked.Count == 0)
        {
            return;
        }

        foreach (var view in seriesViews)
        {
            if (!IsLineKind(view.Kind))
            {
                continue;
            }

            foreach (var pick in picked)
            {
                if ((pick.State is null) || ReferenceEquals(pick.State, view.State))
                {
                    AddSelectionMark(view, pick, position);
                }
            }
        }
    }

    private void AddSelectionMark(SeriesView view, in SelectionPick pick, in PositionRange position)
    {
        var state = view.State;
        var index = pick.State is null ? IndexOfPosition(state.Points, pick.X) : IndexOfSequence(state.Points, pick.Sequence);
        if (index < 0)
        {
            return;
        }

        var point = state.Points[index];
        var options = state.Series.Options;
        if (!Double.IsFinite(point.Value) || !(options.MarkerSize > 0) || (point.X < position.Start) || (point.X > position.End))
        {
            return;
        }

        AddSelectionMark(view, pick.Id, point.X, point.Top, false);
        if (view.Kind == ChartSeriesKind.RangeArea)
        {
            AddSelectionMark(view, pick.Id, point.X, point.Bottom, true);
        }
    }

    private void AddSelectionMark(SeriesView view, int id, double position, double value, bool low)
    {
        if (view.Log && !(value > 0))
        {
            return;
        }

        var state = view.State;
        var axis = AxisOf(state.Series);
        var (x, y) = axis.Map.Map(position, axis.Coordinate(value));
        var radius = state.Series.Options.MarkerSize / 2;
        selectionMarks.Add(new SelectionMarkView(
            new SelectionMarkKey(state, id, low),
            ChartGeometry.Text(x),
            ChartGeometry.Text(y),
            ChartGeometry.Text(radius),
            MarkerGeometry.Path(x, y, radius, state.Series.Options.Shape),
            state.ColorOf(value)));
    }

    private string? SeriesText(int index) => (KeysText is not null) && Selectable ? index.ToString(CultureInfo.InvariantCulture) : null;

    private (SeriesState? State, long Sequence) HitItem(double x, double y, int? series)
    {
        if (series is { } index)
        {
            return HitSeries(x, y, index);
        }

        var plot = plotBox;
        if ((x < plot.Left - PointRadius) || (x > plot.Right + PointRadius) || (y < plot.Top - PointRadius) || (y > plot.Bottom + PointRadius))
        {
            return default;
        }

        var horizontal = Orientation == ChartOrientation.Horizontal;
        var along = horizontal ? y : x;
        var across = horizontal ? x : y;
        var hit = FindScatter(x, y, null);
        if (hit.State is null)
        {
            hit = FindLinePoint(along, across);
        }

        if ((hit.State is not null) || !Contains(plot, x, y, 0))
        {
            return hit;
        }

        hit = FindBar(along, across);
        return hit.State is not null ? hit : FindArea(along, across);
    }

    private (SeriesState? State, long Sequence) HitSeries(double x, double y, int index)
    {
        if ((index < 0) || (index >= seriesViews.Count))
        {
            return default;
        }

        var view = seriesViews[index];
        if (view.Markers is not null)
        {
            return FindScatter(x, y, view);
        }

        var points = view.State.Points;
        var position = AxisOf(view.State.Series).Map.ToPosition(Orientation == ChartOrientation.Horizontal ? y : x);
        var found = FindNearest(points, position);
        if ((found >= 0) && Double.IsFinite(points[found].Value))
        {
            return (view.State, points[found].Sequence);
        }

        if (!view.State.ConnectsNulls || !IsSorted(points) || !TryFindEnds(view.State, position, out var from, out var to))
        {
            return default;
        }

        return (view.State, position - from.X < to.X - position ? from.Sequence : to.Sequence);
    }

    private (SeriesState? State, long Sequence) HitColumn(double x, double y, int? series)
    {
        var (state, sequence) = HitItem(x, y, series);
        double position;
        if ((state is not null) && TryGetPoint(state, sequence, out var point))
        {
            position = point.X;
        }
        else if (Contains(plotBox, x, y, 0))
        {
            position = primary.Map.ToPosition(Orientation == ChartOrientation.Horizontal ? y : x);
        }
        else
        {
            return default;
        }

        SeriesState? found = null;
        var foundSequence = -1L;
        var nearest = Double.PositiveInfinity;
        foreach (var view in seriesViews)
        {
            var points = view.State.Points;
            var index = FindNearest(points, position);
            if ((index < 0) || !Double.IsFinite(points[index].Value))
            {
                continue;
            }

            var distance = Math.Abs(points[index].X - position);
            if (distance < nearest)
            {
                nearest = distance;
                found = view.State;
                foundSequence = points[index].Sequence;
            }
        }

        return (found, foundSequence);
    }

    private (SeriesState? State, long Sequence) FindScatter(double x, double y, SeriesView? only)
    {
        SeriesState? found = null;
        var sequence = -1L;
        var nearest = Double.PositiveInfinity;
        foreach (var view in seriesViews)
        {
            if ((view.Markers is null) || ((only is not null) && !ReferenceEquals(view, only)))
            {
                continue;
            }

            var state = view.State;
            var options = state.Series.Options;
            var axis = AxisOf(state.Series);
            var bubble = view.Kind == ChartSeriesKind.Bubble;
            foreach (var marker in state.Markers)
            {
                if (!IsDrawn(marker.X))
                {
                    continue;
                }

                var (px, py) = axis.Map.Map(marker.X, axis.Coordinate(marker.Y));
                if (!Contains(plotBox, px, py, PlotTolerance))
                {
                    continue;
                }

                var dx = px - x;
                var dy = py - y;
                var distance = (dx * dx) + (dy * dy);
                var reach = bubble ? Math.Max(PointRadius, GetBubbleSize(marker.Size, options) / 2) : PointRadius;
                if ((distance <= reach * reach) && (distance <= nearest))
                {
                    nearest = distance;
                    found = state;
                    sequence = marker.Key;
                }
            }
        }

        return (found, sequence);
    }

    private (SeriesState? State, long Sequence) FindLinePoint(double along, double across)
    {
        SeriesState? found = null;
        var sequence = -1L;
        var nearest = Double.PositiveInfinity;
        for (var i = seriesViews.Count - 1; i >= 0; i--)
        {
            var view = seriesViews[i];
            if (view.Kind is not (ChartSeriesKind.Line or ChartSeriesKind.Area))
            {
                continue;
            }

            var state = view.State;
            var axis = AxisOf(state.Series);
            var index = FindNearest(state.Points, axis.Map.ToPosition(along));
            if (index < 0)
            {
                continue;
            }

            var point = state.Points[index];
            if (!Double.IsFinite(point.Value) || (view.Log && !(point.Top > 0)))
            {
                continue;
            }

            var distance = Math.Abs(across - axis.Map.Across(axis.Coordinate(point.Top)));
            if ((distance <= PointRadius) && (distance < nearest))
            {
                nearest = distance;
                found = state;
                sequence = point.Sequence;
            }
        }

        return (found, sequence);
    }

    private (SeriesState? State, long Sequence) FindBar(double along, double across)
    {
        SeriesState? found = null;
        var sequence = -1L;
        var nearest = Double.PositiveInfinity;
        for (var i = seriesViews.Count - 1; i >= 0; i--)
        {
            var view = seriesViews[i];
            if (!IsBarKind(view.Kind))
            {
                continue;
            }

            var state = view.State;
            var axis = AxisOf(state.Series);
            var position = axis.Map.ToPosition(along);
            var index = -1;
            var closest = Double.PositiveInfinity;
            for (var b = 0; b < state.Bars.Count; b++)
            {
                var gap = Math.Abs(state.Bars[b].X - position);
                if (gap < closest)
                {
                    closest = gap;
                    index = b;
                }
            }

            if ((index < 0) || (closest > barColumn / 2))
            {
                continue;
            }

            var bar = state.Bars[index];
            if ((position < bar.X + state.BarHitStart) || (position >= bar.X + state.BarHitEnd) || !view.TryGetBarRange(bar, out var bottom, out var top))
            {
                continue;
            }

            var start = axis.Map.Across(bottom);
            var end = axis.Map.Across(top);
            var distance = (across >= Math.Min(start, end)) && (across <= Math.Max(start, end)) ? 0 : Math.Min(Math.Abs(across - start), Math.Abs(across - end));
            if (distance < nearest)
            {
                nearest = distance;
                found = state;
                sequence = bar.Key;
            }
        }

        return (found, sequence);
    }

    private (SeriesState? State, long Sequence) FindArea(double along, double across)
    {
        for (var i = seriesViews.Count - 1; i >= 0; i--)
        {
            var view = seriesViews[i];
            if (view.Kind is not (ChartSeriesKind.Area or ChartSeriesKind.RangeArea))
            {
                continue;
            }

            var state = view.State;
            var points = state.Points;
            var axis = AxisOf(state.Series);
            var position = axis.Map.ToPosition(along);
            if (!IsSorted(points))
            {
                continue;
            }

            if (!TryFindEnds(state, position, out var from, out var to))
            {
                continue;
            }

            var ratio = to.X > from.X ? (position - from.X) / (to.X - from.X) : 0;
            var top = Lerp(axis.Coordinate(from.Top), axis.Coordinate(to.Top), ratio);
            var bottom = Lerp(axis.Coordinate(from.Bottom), axis.Coordinate(to.Bottom), ratio);
            if (!Double.IsFinite(top) || !Double.IsFinite(bottom))
            {
                continue;
            }

            var low = Math.Min(axis.Map.Across(top), axis.Map.Across(bottom));
            var high = Math.Max(axis.Map.Across(top), axis.Map.Across(bottom));
            if ((across >= low) && (across <= high))
            {
                return (state, ratio < 0.5 ? from.Sequence : to.Sequence);
            }
        }

        return default;
    }

    private static bool TryFindEnds(SeriesState state, double position, out SeriesPoint from, out SeriesPoint to)
    {
        var points = state.Points;
        var next = LowerBound(points, position);
        var previous = (next < points.Count) && points[next].X.Equals(position) ? next : next - 1;
        previous = state.SkipNulls(previous, -1);
        next = state.SkipNulls(next, 1);
        if ((previous < 0) || (next >= points.Count) || state.IsCut(points[previous], points[next]))
        {
            from = default;
            to = default;
            return false;
        }

        from = points[previous];
        to = points[next];
        return true;
    }

    private int FindNearest(List<SeriesPoint> points, double position)
    {
        var index = -1;
        var nearest = Double.PositiveInfinity;
        for (var i = 0; i < points.Count; i++)
        {
            var x = points[i].X;
            if (!IsDrawn(x))
            {
                continue;
            }

            var distance = Math.Abs(x - position);
            if (distance < nearest)
            {
                nearest = distance;
                index = i;
            }
        }

        if (index < 0)
        {
            return -1;
        }

        var limit = xKind == ChartXKind.Category ? 0.5 : HalfGap(points, index, position);
        return nearest <= limit ? index : -1;
    }

    private static double HalfGap(List<SeriesPoint> points, int index, double position)
    {
        var x = points[index].X;
        var after = index + 1 < points.Count ? points[index + 1].X - x : Double.NaN;
        var before = index > 0 ? x - points[index - 1].X : Double.NaN;
        var gap = position >= x ? after : before;
        if (!(gap > 0))
        {
            gap = position >= x ? before : after;
        }

        return gap > 0 ? gap / 2 : Double.PositiveInfinity;
    }

    private static int LowerBound(List<SeriesPoint> points, double position)
    {
        var low = 0;
        var high = points.Count;
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (points[middle].X < position)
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

    private static int IndexOfPosition(List<SeriesPoint> points, double position)
    {
        for (var i = 0; i < points.Count; i++)
        {
            if (points[i].X.Equals(position))
            {
                return i;
            }
        }

        return -1;
    }

    private static bool IsSorted(List<SeriesPoint> points)
    {
        for (var i = 1; i < points.Count; i++)
        {
            if (!(points[i].X >= points[i - 1].X))
            {
                return false;
            }
        }

        return true;
    }

    private static int IndexOfSequence(List<SeriesPoint> points, long sequence)
    {
        var index = FindSequence(points, sequence);
        return (index < points.Count) && (points[index].Sequence == sequence) ? index : -1;
    }

    private static bool TryGetPoint(SeriesState state, long sequence, out SeriesPoint point)
    {
        var index = IndexOfSequence(state.Points, sequence);
        point = index >= 0 ? state.Points[index] : default;
        return index >= 0;
    }

    private bool IsDrawn(double x) => (x >= drawnPosition.Start) && (x <= drawnPosition.End);

    private static bool Contains(in LabelBox box, double x, double y, double tolerance) =>
        (x >= box.Left - tolerance) && (x <= box.Right + tolerance) && (y >= box.Top - tolerance) && (y <= box.Bottom + tolerance);

    private static double Lerp(double from, double to, double ratio) => from + ((to - from) * ratio);

    private sealed class SelectionTracker(MusselChartView view) : SelectionTracker<ChartSelection, ChartSeries, object?>
    {
        protected override IReadOnlyList<ChartSeries> SeriesList => view.seriesList;

        protected override ChartSelection Create(ChartSeries? series, object? item) => new(series, item);

        protected override ChartSeries? SeriesOf(ChartSelection selection) => selection.Series;

        protected override object? ItemOf(ChartSelection selection) => selection.Item;

        protected override bool HasSeries(ChartSeries series) => view.states.ContainsKey(series);

        protected override bool IsVisible(ChartSeries series) => view.states[series].Visible;

        protected override bool HasItem(ChartSeries series, object? item, long sequence)
        {
            var state = view.states[series];
            return (item is not null) && series.HasItem(item, sequence, out var generation) && (generation == state.Generation) && (IndexOfSequence(state.Points, sequence) >= 0);
        }

        protected override long FindItem(ChartSeries series, object? item, long after)
        {
            if (item is null)
            {
                return -1;
            }

            var state = view.states[series];
            var sequence = series.FindItem(item, after, out var generation);
            while ((sequence >= 0) && ((generation != state.Generation) || (IndexOfSequence(state.Points, sequence) < 0)))
            {
                sequence = series.FindItem(item, sequence, out generation);
            }

            return sequence;
        }
    }
}
