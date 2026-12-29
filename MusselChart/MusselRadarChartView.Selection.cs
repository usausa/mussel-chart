namespace MusselChart;

using Microsoft.AspNetCore.Components;

using MusselChart.Internal;

public sealed partial class MusselRadarChartView
{
    private const double MarkRadius = 4;

    private readonly List<RadarSeriesBase> laidOut = [];

    private readonly List<MarkView> selectionMarks = [];

    private readonly SelectionTracker selection;

    private readonly List<SelectionPick> picked = [];

    public MusselRadarChartView()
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
    public IReadOnlyList<RadarSelection> SelectedItems { get; set; } = [];

    [Parameter]
    public EventCallback<IReadOnlyList<RadarSelection>> SelectedItemsChanged { get; set; }

    internal override bool Selectable => SelectionMode != ChartSelectionMode.None;

    protected override void OnParametersSet() => selection.Apply(Selectable, MultiSelectEnabled, SelectedItem, SelectedItems);

    protected override Task OnAfterRenderAsync(bool firstRender) => NotifySelectionAsync();

    internal override bool SeriesPickable => SelectionMode == ChartSelectionMode.Item;

    private protected override bool? OnTap(double x, double y, int? series)
    {
        if (SelectionMode == ChartSelectionMode.None)
        {
            return null;
        }

        var (owner, axis) = series is { } row ? FindRow(x, y, row) : layout.FindNearestPoint(x, y, visible);
        if (SelectionMode == ChartSelectionMode.Category)
        {
            axis = owner >= 0 ? axis : layout.FindAxis(x, y);
            owner = axis >= 0 ? FindLead(axis) : -1;
        }

        var source = (owner >= 0) && (owner < laidOut.Count) ? layout.GetSource(owner, axis) : -1;
        var removed = (source >= 0) && RemoveSelection(laidOut[owner], source, axis);
        var added = !removed && (source >= 0) && AddSelection(laidOut[owner], source);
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

    private bool AddSelection(RadarSeriesBase owner, int source)
    {
        if (!owner.TryGetItem(source, out var item) || (item is null))
        {
            return false;
        }

        selection.Add(SelectionMode == ChartSelectionMode.Item ? owner : null, item, owner, source);
        return true;
    }

    private bool RemoveSelection(RadarSeriesBase owner, int source, int axis)
    {
        var removed = false;
        for (var i = selection.Count - 1; i >= 0; i--)
        {
            var entry = selection[i];
            if (entry.Found && (SelectionMode == ChartSelectionMode.Category ? FindAxis(entry.Owner!, entry.Sequence) == axis : ReferenceEquals(entry.Owner, owner) && (entry.Sequence == source)))
            {
                selection.RemoveAt(i);
                removed = true;
            }
        }

        return removed;
    }

    private int FindAxis(RadarSeriesBase owner, long source) => layout.FindSourceAxis(laidOut.IndexOf(owner), (int)source);

    private (int Series, int Axis) FindRow(double x, double y, int row)
    {
        var axis = layout.FindAxis(x, y);
        return (axis >= 0 ? FindShown(axis, row) : -1, axis);
    }

    private int FindLead(int axis) => FindShown(axis, 0);

    private int FindShown(int axis, int row)
    {
        for (var s = 0; s < visible.Count; s++)
        {
            if (visible[s] && Double.IsFinite(layout.GetValue(s, axis)) && (row-- == 0))
            {
                return s;
            }
        }

        return -1;
    }

    private void PrepareSelection()
    {
        picked.Clear();
        if (SelectionMode == ChartSelectionMode.None)
        {
            return;
        }

        for (var i = 0; i < selection.Count; i++)
        {
            var entry = selection[i];
            var axis = entry.Found ? FindAxis(entry.Owner!, entry.Sequence) : -1;
            if (axis < 0)
            {
                continue;
            }

            if (SelectionMode == ChartSelectionMode.Category)
            {
                if (!IsPicked(-1, axis))
                {
                    picked.Add(new SelectionPick(entry.Id, -1, axis));
                }

                continue;
            }

            var series = laidOut.IndexOf(entry.Owner!);
            if (visible[series] && Double.IsFinite(layout.GetValue(series, axis)))
            {
                picked.Add(new SelectionPick(entry.Id, series, axis));
            }
        }
    }

    private bool IsPicked(int series, int axis)
    {
        foreach (var pick in picked)
        {
            if ((pick.Series == series) && (pick.Axis == axis))
            {
                return true;
            }
        }

        return false;
    }

    private bool IsDimmed(int series)
    {
        if ((picked.Count == 0) || (picked[0].Series < 0))
        {
            return false;
        }

        foreach (var pick in picked)
        {
            if (pick.Series == series)
            {
                return false;
            }
        }

        return true;
    }

    private void ArrangeSelectionMarks()
    {
        selectionMarks.Clear();
        if (picked.Count == 0)
        {
            return;
        }

        for (var s = 0; s < laidOut.Count; s++)
        {
            if (!visible[s])
            {
                continue;
            }

            foreach (var pick in picked)
            {
                var value = layout.GetValue(s, pick.Axis);
                if (!Double.IsFinite(value) || ((pick.Series >= 0) && (pick.Series != s)))
                {
                    continue;
                }

                var (x, y) = layout.GetPoint(pick.Axis, layout.GetRatio(value));
                selectionMarks.Add(new MarkView((laidOut[s].LegendKey, pick.Id), ChartGeometry.Text(x), ChartGeometry.Text(y), ChartGeometry.Text(MarkRadius), colors[s]));
            }
        }
    }

    private readonly record struct SelectionPick(int Id, int Series, int Axis);

    private readonly record struct MarkView((string Series, int Id) Key, string X, string Y, string R, string Color);

    private sealed class SelectionTracker(MusselRadarChartView view) : SelectionTracker<RadarSelection, RadarSeriesBase, object?>
    {
        protected override IReadOnlyList<RadarSeriesBase> SeriesList => view.laidOut;

        protected override RadarSelection Create(RadarSeriesBase? series, object? item) => new(series, item);

        protected override RadarSeriesBase? SeriesOf(RadarSelection selection) => selection.Series;

        protected override object? ItemOf(RadarSelection selection) => selection.Item;

        protected override bool HasSeries(RadarSeriesBase series) => view.laidOut.Contains(series);

        protected override bool IsVisible(RadarSeriesBase series) => view.IsSeriesVisible(series);

        protected override bool HasItem(RadarSeriesBase series, object? item, long sequence) => (item is not null) && series.HasItem(item, (int)sequence);

        protected override long FindItem(RadarSeriesBase series, object? item, long after) => item is null ? -1 : series.FindItem(item, (int)after);
    }
}
