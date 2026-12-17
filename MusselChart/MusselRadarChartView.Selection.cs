namespace MusselChart;

using System.Diagnostics.CodeAnalysis;

using Microsoft.AspNetCore.Components;

using MusselChart.Internal;

public sealed partial class MusselRadarChartView
{
    private const double MarkRadius = 4;

    private readonly List<RadarSeriesBase> laidOut = [];

    private readonly List<MarkView> selectionMarks = [];

    private object? givenSelectedItem;

    private RadarSeriesBase? givenSelectedSeries;

    private ChartSelectionMode givenSelectionMode;

    private object? selectedItem;

    private RadarSeriesBase? selectedSeries;

    private RadarSeriesBase? selectedOwner;

    private int selectedSource = -1;

    private int selectedAxis = -1;

    private bool selectionFound;

    private bool seriesNotice;

    private bool itemNotice;

    private bool tapped;

    private int pickedSeries = -1;

    private int pickedAxis = -1;

    [Parameter]
    public ChartSelectionMode SelectionMode { get; set; }

    [Parameter]
    public object? SelectedItem { get; set; }

    [Parameter]
    public EventCallback<object?> SelectedItemChanged { get; set; }

    [Parameter]
    public RadarSeriesBase? SelectedSeries { get; set; }

    [Parameter]
    public EventCallback<RadarSeriesBase?> SelectedSeriesChanged { get; set; }

    internal override bool Selectable => SelectionMode != ChartSelectionMode.None;

    protected override void OnParametersSet()
    {
        if (SelectionMode != givenSelectionMode)
        {
            givenSelectionMode = SelectionMode;
            if (SelectionMode == ChartSelectionMode.None)
            {
                ClearSelection();
            }
        }

        if (!Equals(SelectedItem, givenSelectedItem))
        {
            givenSelectedItem = SelectedItem;
            if (!Equals(SelectedItem, selectedItem))
            {
                selectedItem = SelectedItem;
                itemNotice = false;
                selectionFound = false;
            }
        }

        if (!ReferenceEquals(SelectedSeries, givenSelectedSeries))
        {
            givenSelectedSeries = SelectedSeries;
            if (!ReferenceEquals(SelectedSeries, selectedSeries))
            {
                selectedSeries = SelectedSeries;
                seriesNotice = false;
            }
        }
    }

    protected override Task OnAfterRenderAsync(bool firstRender) => NotifySelectionAsync();

    internal override async Task OnTapAsync(double x, double y)
    {
        if (SelectionMode == ChartSelectionMode.None)
        {
            return;
        }

        var previousOwner = selectedOwner;
        var previousSource = selectedSource;
        var (series, axis) = layout.FindNearestPoint(x, y, visible);
        if (SelectionMode == ChartSelectionMode.Category)
        {
            axis = series >= 0 ? axis : layout.FindAxis(x, y);
            series = axis >= 0 ? FindLead(axis) : -1;
        }

        var source = (series >= 0) && (series < laidOut.Count) ? layout.GetSource(series, axis) : -1;
        if ((source >= 0) && !IsSelected(laidOut[series], source, axis) && laidOut[series].TryGetItem(source, out var item) && (item is not null))
        {
            Select(laidOut[series], source, item);
        }
        else
        {
            ClearSelection();
        }

        tapped = true;
        if (!ReferenceEquals(previousOwner, selectedOwner) || (previousSource != selectedSource) || seriesNotice || itemNotice)
        {
            StateHasChanged();
        }

        await NotifySelectionAsync().ConfigureAwait(true);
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
            selectedOwner = null;
            selectedSource = -1;
            selectionFound = false;
            return;
        }

        if (FindSelection(item, out var owner, out var source))
        {
            Select(owner, source, item);
        }
        else if (selectionFound)
        {
            ClearSelection();
        }
        else
        {
            selectedOwner = null;
            selectedSource = -1;
        }
    }

    private bool FindSelection(object item, [NotNullWhen(true)] out RadarSeriesBase? owner, out int source)
    {
        if ((SelectionMode == ChartSelectionMode.Item) && (selectedSeries is { } preferred) && laidOut.Contains(preferred))
        {
            source = preferred.FindItem(item, ReferenceEquals(preferred, selectedOwner) ? selectedSource : -1);
            if (source >= 0)
            {
                owner = preferred;
                return true;
            }
        }

        RadarSeriesBase? hidden = null;
        var hiddenSource = -1;
        foreach (var series in laidOut)
        {
            var candidate = series.FindItem(item, ReferenceEquals(series, selectedOwner) ? selectedSource : -1);
            if (candidate < 0)
            {
                continue;
            }

            if (IsSeriesVisible(series))
            {
                owner = series;
                source = candidate;
                return true;
            }

            if (hidden is null)
            {
                hidden = series;
                hiddenSource = candidate;
            }
        }

        owner = hidden;
        source = hiddenSource;
        return hidden is not null;
    }

    private void Select(RadarSeriesBase owner, int source, object item)
    {
        var series = SelectionMode == ChartSelectionMode.Item ? owner : null;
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

        selectedOwner = owner;
        selectedSource = source;
        selectionFound = true;
    }

    private void ClearSelection()
    {
        itemNotice |= selectedItem is not null;
        seriesNotice |= selectedSeries is not null;
        selectedItem = null;
        selectedSeries = null;
        selectedOwner = null;
        selectedSource = -1;
        selectedAxis = -1;
        selectionFound = false;
    }

    private bool IsSelected(RadarSeriesBase owner, int source, int axis)
    {
        if (!selectionFound)
        {
            return false;
        }

        return SelectionMode == ChartSelectionMode.Category ? (axis == selectedAxis) : ReferenceEquals(owner, selectedOwner) && (source == selectedSource);
    }

    private int FindLead(int axis)
    {
        for (var s = 0; s < visible.Count; s++)
        {
            if (visible[s] && Double.IsFinite(layout.GetValue(s, axis)))
            {
                return s;
            }
        }

        return -1;
    }

    private void PrepareSelection()
    {
        pickedSeries = -1;
        pickedAxis = -1;
        var owner = selectedOwner is null ? -1 : laidOut.IndexOf(selectedOwner);
        selectedAxis = layout.FindSourceAxis(owner, selectedSource);
        if ((SelectionMode == ChartSelectionMode.None) || (selectedAxis < 0))
        {
            return;
        }

        if (SelectionMode == ChartSelectionMode.Category)
        {
            pickedAxis = selectedAxis;
            return;
        }

        if (visible[owner] && Double.IsFinite(layout.GetValue(owner, selectedAxis)))
        {
            pickedSeries = owner;
            pickedAxis = selectedAxis;
        }
    }

    private void ArrangeSelectionMarks()
    {
        selectionMarks.Clear();
        if (pickedAxis < 0)
        {
            return;
        }

        for (var s = 0; s < laidOut.Count; s++)
        {
            var value = layout.GetValue(s, pickedAxis);
            if (!visible[s] || !Double.IsFinite(value) || ((pickedSeries >= 0) && (s != pickedSeries)))
            {
                continue;
            }

            var (x, y) = layout.GetPoint(pickedAxis, layout.GetRatio(value));
            selectionMarks.Add(new MarkView((laidOut[s].LegendKey, selectedItem), ChartGeometry.Text(x), ChartGeometry.Text(y), ChartGeometry.Text(MarkRadius), colors[s]));
        }
    }

    private readonly record struct MarkView((string Series, object? Item) Key, string X, string Y, string R, string Color);
}
