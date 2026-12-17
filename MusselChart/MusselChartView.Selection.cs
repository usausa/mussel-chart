namespace MusselChart;

using System.Diagnostics.CodeAnalysis;

using Microsoft.AspNetCore.Components;

using MusselChart.Internal;

public sealed partial class MusselChartView
{
    private const double PointRadius = 22;

    private const double PlotTolerance = 1;

    private readonly List<SelectionMarkView> selectionMarks = [];

    private object? givenSelectedItem;

    private ChartSeries? givenSelectedSeries;

    private ChartSelectionMode givenSelectionMode;

    private object? selectedItem;

    private ChartSeries? selectedSeries;

    private SeriesState? selectedState;

    private long selectedSequence = -1;

    private int selectedGeneration;

    private bool selectionFound;

    private bool selectionRequested;

    private bool seriesNotice;

    private bool itemNotice;

    private bool tapped;

    private bool picking;

    private SeriesState? pickedState;

    private long pickedSequence = -1;

    private double pickedX = Double.NaN;

    [Parameter]
    public ChartSelectionMode SelectionMode { get; set; }

    [Parameter]
    public object? SelectedItem { get; set; }

    [Parameter]
    public EventCallback<object?> SelectedItemChanged { get; set; }

    [Parameter]
    public ChartSeries? SelectedSeries { get; set; }

    [Parameter]
    public EventCallback<ChartSeries?> SelectedSeriesChanged { get; set; }

    internal override bool Selectable => SelectionMode != ChartSelectionMode.None;

    internal override async Task OnTapAsync(double x, double y)
    {
        if (SelectionMode == ChartSelectionMode.None)
        {
            return;
        }

        var previousState = selectedState;
        var previousSequence = selectedSequence;
        var (state, sequence) = SelectionMode == ChartSelectionMode.Category ? HitColumn(x, y) : HitItem(x, y);
        if ((state is not null) && !IsSelected(state, sequence) && state.Series.TryGetItem(sequence, state.Generation, out var item) && (item is not null))
        {
            Select(state, sequence, item);
        }
        else
        {
            ClearSelection();
        }

        tapped = true;
        if (!ReferenceEquals(previousState, selectedState) || (previousSequence != selectedSequence) || seriesNotice || itemNotice)
        {
            StateHasChanged();
        }

        await NotifySelectionAsync().ConfigureAwait(true);
    }

    private void ApplySelectionParameters()
    {
        if (SelectionMode != givenSelectionMode)
        {
            givenSelectionMode = SelectionMode;
            if (SelectionMode == ChartSelectionMode.None)
            {
                ClearSelection();
            }

            selectionRequested = true;
        }

        if (!Equals(SelectedItem, givenSelectedItem))
        {
            givenSelectedItem = SelectedItem;
            if (!Equals(SelectedItem, selectedItem))
            {
                selectedItem = SelectedItem;
                itemNotice = false;
                selectionFound = false;
                selectionRequested = true;
            }
        }

        if (!ReferenceEquals(SelectedSeries, givenSelectedSeries))
        {
            givenSelectedSeries = SelectedSeries;
            if (!ReferenceEquals(SelectedSeries, selectedSeries))
            {
                selectedSeries = SelectedSeries;
                seriesNotice = false;
                selectionRequested = true;
            }
        }
    }

    private async Task NotifySelectionAsync()
    {
        var series = seriesNotice;
        var item = itemNotice;
        var byTap = tapped;
        var seriesValue = selectedSeries;
        var itemValue = selectedItem;
        seriesNotice = false;
        itemNotice = false;
        tapped = false;
        if (series)
        {
            if (byTap && IsBound(SelectedSeriesChanged, nameof(SelectedSeries)))
            {
                givenSelectedSeries = seriesValue;
            }

            await SelectedSeriesChanged.InvokeAsync(seriesValue).ConfigureAwait(true);
        }

        if (item)
        {
            if (byTap && IsBound(SelectedItemChanged, nameof(SelectedItem)))
            {
                givenSelectedItem = itemValue;
            }

            await SelectedItemChanged.InvokeAsync(itemValue).ConfigureAwait(true);
        }
    }

    private void ResolveSelection()
    {
        if ((SelectionMode == ChartSelectionMode.None) || (selectedItem is not { } item))
        {
            selectedState = null;
            selectedSequence = -1;
            selectionFound = false;
            selectionRequested = false;
            return;
        }

        if (!selectionRequested && selectionFound && IsSelectionCurrent())
        {
            return;
        }

        selectionRequested = false;
        if (FindSelection(item, out var state, out var sequence))
        {
            Select(state, sequence, item);
        }
        else if (selectionFound)
        {
            ClearSelection();
        }
        else
        {
            selectedState = null;
            selectedSequence = -1;
        }
    }

    private bool IsSelectionCurrent()
    {
        var state = selectedState;
        return (state is { Series.Source: IChartBuffer })
            && states.TryGetValue(state.Series, out var current)
            && ReferenceEquals(current, state)
            && (state.Generation == selectedGeneration)
            && (IndexOfSequence(state.Points, selectedSequence) >= 0);
    }

    private bool FindSelection(object item, [NotNullWhen(true)] out SeriesState? found, out long sequence)
    {
        if ((SelectionMode == ChartSelectionMode.Item) && (selectedSeries is { } preferred) && states.TryGetValue(preferred, out var preferredState))
        {
            sequence = FindItem(preferredState, item);
            if (sequence >= 0)
            {
                found = preferredState;
                return true;
            }
        }

        SeriesState? hidden = null;
        var hiddenSequence = -1L;
        foreach (var series in seriesList)
        {
            if (!states.TryGetValue(series, out var state))
            {
                continue;
            }

            var candidate = FindItem(state, item);
            if (candidate < 0)
            {
                continue;
            }

            if (state.Visible)
            {
                found = state;
                sequence = candidate;
                return true;
            }

            if (hidden is null)
            {
                hidden = state;
                hiddenSequence = candidate;
            }
        }

        found = hidden;
        sequence = hiddenSequence;
        return hidden is not null;
    }

    private long FindItem(SeriesState state, object item)
    {
        var sequence = state.Series.FindItem(item, ReferenceEquals(state, selectedState) ? selectedSequence : -1, out var generation);
        return (sequence >= 0) && (generation == state.Generation) && (IndexOfSequence(state.Points, sequence) >= 0) ? sequence : -1;
    }

    private void Select(SeriesState state, long sequence, object item)
    {
        var series = SelectionMode == ChartSelectionMode.Item ? state.Series : null;
        if (!ReferenceEquals(series, selectedSeries))
        {
            selectedSeries = series;
            seriesNotice = true;
        }

        if (!Equals(item, selectedItem))
        {
            selectedItem = item;
            itemNotice = true;
        }

        selectedState = state;
        selectedSequence = sequence;
        selectedGeneration = state.Generation;
        selectionFound = true;
    }

    private void ClearSelection()
    {
        itemNotice |= selectedItem is not null;
        seriesNotice |= selectedSeries is not null;
        selectedItem = null;
        selectedSeries = null;
        selectedState = null;
        selectedSequence = -1;
        selectionFound = false;
        selectionRequested = false;
    }

    private bool IsSelected(SeriesState state, long sequence)
    {
        if (!selectionFound || (selectedState is not { } current))
        {
            return false;
        }

        if (SelectionMode == ChartSelectionMode.Item)
        {
            return ReferenceEquals(state, current) && (sequence == selectedSequence);
        }

        return TryGetPoint(state, sequence, out var point) && TryGetPoint(current, selectedSequence, out var selected) && point.X.Equals(selected.X);
    }

    private void PrepareSelection()
    {
        picking = false;
        pickedState = null;
        pickedSequence = -1;
        pickedX = Double.NaN;
        if ((SelectionMode == ChartSelectionMode.None) || (selectedState is not { } state) || !TryGetPoint(state, selectedSequence, out var point))
        {
            return;
        }

        if (SelectionMode == ChartSelectionMode.Category)
        {
            picking = Double.IsFinite(point.X);
            pickedX = point.X;
            return;
        }

        if (state.Visible)
        {
            picking = true;
            pickedState = state;
            pickedSequence = selectedSequence;
        }
    }

    private string SeriesClassOf(SeriesState state, ChartSeriesKind kind) =>
        picking && (pickedState is not null) && !ReferenceEquals(state, pickedState) && (kind is ChartSeriesKind.Line or ChartSeriesKind.Area) ? "mussel-series mussel-dimmed" : "mussel-series";

    private bool IsPicked(SeriesState state, long key, double x) =>
        (ReferenceEquals(state, pickedState) && (key == pickedSequence)) || x.Equals(pickedX);

    private void ArrangeSelectionMarks(in PositionRange position)
    {
        selectionMarks.Clear();
        if (!picking)
        {
            return;
        }

        foreach (var view in seriesViews)
        {
            var state = view.State;
            if ((view.Kind is not (ChartSeriesKind.Line or ChartSeriesKind.Area)) || ((pickedState is not null) && !ReferenceEquals(state, pickedState)))
            {
                continue;
            }

            var index = pickedState is null ? IndexOfPosition(state.Points, pickedX) : IndexOfSequence(state.Points, pickedSequence);
            if (index < 0)
            {
                continue;
            }

            var point = state.Points[index];
            var options = state.Series.Options;
            if (!Double.IsFinite(point.Value) || !(options.MarkerSize > 0) || (view.Log && !(point.Top > 0)) || (point.X < position.Start) || (point.X > position.End))
            {
                continue;
            }

            var axis = AxisOf(state.Series);
            var (x, y) = axis.Map.Map(point.X, axis.Coordinate(point.Top));
            var radius = options.MarkerSize / 2;
            selectionMarks.Add(new SelectionMarkView(
                new SelectionMarkKey(state, selectedItem),
                ChartGeometry.Text(x),
                ChartGeometry.Text(y),
                ChartGeometry.Text(radius),
                MarkerGeometry.Path(x, y, radius, options.Shape),
                state.Color));
        }
    }

    private (SeriesState? State, long Sequence) HitItem(double x, double y)
    {
        var plot = plotBox;
        if ((x < plot.Left - PointRadius) || (x > plot.Right + PointRadius) || (y < plot.Top - PointRadius) || (y > plot.Bottom + PointRadius))
        {
            return default;
        }

        var horizontal = Orientation == ChartOrientation.Horizontal;
        var along = horizontal ? y : x;
        var across = horizontal ? x : y;
        var hit = FindScatter(x, y);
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

    private (SeriesState? State, long Sequence) HitColumn(double x, double y)
    {
        var (state, sequence) = HitItem(x, y);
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

    private (SeriesState? State, long Sequence) FindScatter(double x, double y)
    {
        SeriesState? found = null;
        var sequence = -1L;
        var nearest = Double.PositiveInfinity;
        foreach (var view in seriesViews)
        {
            if (view.Markers is null)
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
            if (view.Kind != ChartSeriesKind.Area)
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

            var next = LowerBound(points, position);
            var previous = next;
            if ((next >= points.Count) || !points[next].X.Equals(position))
            {
                previous = next - 1;
                if ((previous < 0) || (next >= points.Count))
                {
                    continue;
                }
            }

            var from = points[previous];
            var to = points[next];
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
}
