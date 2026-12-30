namespace MusselChart;

using System.Globalization;

using Microsoft.AspNetCore.Components;

using MusselChart.Internal;

public sealed partial class MusselChartView
{
    private readonly string clipId = "mussel-" + Guid.NewGuid().ToString("N")[..12];

    private readonly List<ChartSeries> seriesList = [];

    private readonly HashSet<ChartSeries> hiddenSeries = new(ReferenceEqualityComparer.Instance);

    private ElementReference element;

    private ChartAxis? xAxis;

    private NumericAxis? yAxis;

    private SecondaryNumericAxis? secondaryAxis;

    private CultureInfo culture = CultureInfo.CurrentCulture;

    private CultureInfo timeCultureSource = CultureInfo.InvariantCulture;

    private CultureInfo timeCulture = CultureInfo.InvariantCulture;

    private TimeZoneInfo zone = TimeZoneInfo.Local;

    private ChartLegendSortKey legendSortBy;

    private ChartSortMode legendSortMode;

    private ChartLegendSortKey givenLegendSortBy;

    private ChartSortMode givenLegendSortMode;

    private ChartDownsampling givenDownsampling;

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    [Parameter]
    public IReadOnlyList<string>? Palette { get; set; }

    [Parameter]
    public ChartOrientation Orientation { get; set; }

    [Parameter]
    public ChartStackMode StackMode { get; set; }

    [Parameter]
    public ChartFillMode FillMode { get; set; }

    [Parameter]
    public bool? LegendVisible { get; set; }

    [Parameter]
    public ChartLegendMode LegendMode { get; set; }

    [Parameter]
    public ChartLegendValues LegendValues { get; set; }

    [Parameter]
    public bool LegendToggleEnabled { get; set; }

    [Parameter]
    public bool LegendSortEnabled { get; set; }

    [Parameter]
    public ChartLegendSortKey LegendSortBy { get; set; }

    [Parameter]
    public EventCallback<ChartLegendSortKey> LegendSortByChanged { get; set; }

    [Parameter]
    public ChartSortMode LegendSortMode { get; set; }

    [Parameter]
    public EventCallback<ChartSortMode> LegendSortModeChanged { get; set; }

    [Parameter]
    public ChartSortMode TooltipSortMode { get; set; }

    [Parameter]
    public ChartDataLabelsMode DataLabelsMode { get; set; }

    [Parameter]
    public string? TrackingGroup { get; set; }

    [Parameter]
    public ChartTrackingGroupMode TrackingGroupMode { get; set; }

    [Parameter]
    public IReadOnlyList<ChartThreshold>? Thresholds { get; set; }

    [Parameter]
    public ChartThresholdsMode ThresholdsMode { get; set; }

    [Parameter]
    public IReadOnlyList<ChartAnnotation>? Annotations { get; set; }

    [Parameter]
    public TimeZoneInfo? TimeZone { get; set; }

    [Parameter]
    public ChartDownsampling Downsampling { get; set; }

    private string GroupModeText => TrackingGroupMode == ChartTrackingGroupMode.Tooltip ? "tooltip" : "crosshair";

    private string? LegendKeysText => !KeyboardEnabled ? null : LegendMode == ChartLegendMode.Table ? LegendToggleEnabled || LegendSortEnabled ? "table" : null : LegendToggleEnabled ? "list" : null;

    private string LegendSortText => legendSortMode == ChartSortMode.Descending ? "descending" : "ascending";

    private string LegendArrowPoints => legendSortMode == ChartSortMode.Descending ? "0,0 3.6,3.6 7.2,0" : "0,3.6 3.6,0 7.2,3.6";

    protected override void OnParametersSet()
    {
        if (LegendSortBy != givenLegendSortBy)
        {
            givenLegendSortBy = LegendSortBy;
            legendSortBy = LegendSortBy;
        }

        if (LegendSortMode != givenLegendSortMode)
        {
            givenLegendSortMode = LegendSortMode;
            legendSortMode = LegendSortMode;
        }

        if (Downsampling != givenDownsampling)
        {
            givenDownsampling = Downsampling;
            rebuildRequired = true;
        }

        tipOutdated = true;
        selection.Apply(Selectable, MultiSelectEnabled, SelectedItem, SelectedItems);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            await AttachAsync(element, element).ConfigureAwait(true);
        }

        await NotifySelectionAsync().ConfigureAwait(true);
    }

    internal void AddSeries(ChartSeries series)
    {
        seriesList.Add(series);
        rebuildRequired = true;
        RequestChildRender();
    }

    internal void RemoveSeries(ChartSeries series)
    {
        seriesList.Remove(series);
        states.Remove(series);
        hiddenSeries.Remove(series);
        rebuildRequired = true;
        RequestChildRender();
    }

    internal void InvalidateSeries(bool rebuild)
    {
        rebuildRequired |= rebuild;
        tipOutdated = true;
        RequestChildRender();
    }

    private protected override void Refresh() => refreshRequested = true;

    internal void SetAxis(ChartAxis axis)
    {
        tipOutdated = true;
        switch (axis)
        {
            case SecondaryNumericAxis secondaryNumericAxis:
                secondaryAxis = secondaryNumericAxis;
                break;
            case NumericAxis numericAxis:
                yAxis = numericAxis;
                break;
            default:
                xAxis = axis;
                break;
        }

        RequestChildRender();
    }

    internal void RemoveAxis(ChartAxis axis)
    {
        tipOutdated = true;
        if (ReferenceEquals(xAxis, axis))
        {
            xAxis = null;
        }

        if (ReferenceEquals(yAxis, axis))
        {
            yAxis = null;
        }

        if (ReferenceEquals(secondaryAxis, axis))
        {
            secondaryAxis = null;
        }

        RequestChildRender();
    }

    private void ToggleSeries(ChartSeries series)
    {
        if (!LegendToggleEnabled || !series.IsVisible)
        {
            return;
        }

        if (!hiddenSeries.Remove(series))
        {
            var visible = seriesList.Count(x => x.IsVisible && !hiddenSeries.Contains(x));
            if (visible <= 1)
            {
                return;
            }

            hiddenSeries.Add(series);
        }

        rebuildRequired = true;
    }

    private async Task SortLegendAsync(ChartLegendSortKey key)
    {
        if (!LegendSortEnabled)
        {
            return;
        }

        var previousKey = legendSortBy;
        var previousMode = legendSortMode;
        if ((key != legendSortBy) || (legendSortMode == ChartSortMode.None))
        {
            legendSortBy = key;
            legendSortMode = ChartSortMode.Descending;
        }
        else
        {
            legendSortMode = legendSortMode == ChartSortMode.Descending ? ChartSortMode.Ascending : ChartSortMode.None;
        }

        if (legendSortBy != previousKey)
        {
            if (IsBound(LegendSortByChanged, nameof(LegendSortBy)))
            {
                givenLegendSortBy = legendSortBy;
            }

            await LegendSortByChanged.InvokeAsync(legendSortBy).ConfigureAwait(true);
        }

        if (legendSortMode != previousMode)
        {
            if (IsBound(LegendSortModeChanged, nameof(LegendSortMode)))
            {
                givenLegendSortMode = legendSortMode;
            }

            await LegendSortModeChanged.InvokeAsync(legendSortMode).ConfigureAwait(true);
        }
    }

    private void Prepare()
    {
        EndChildren();
        culture = Culture ?? CultureInfo.CurrentCulture;
        if (!ReferenceEquals(culture, timeCultureSource))
        {
            timeCultureSource = culture;
            timeCulture = ChartCulture.Gregorian(culture);
        }

        zone = ZoneOf(TimeZone);
        RestoreHiddenSeries();
        SyncData();
        ResolveSelection();
        Arrange();
        var origin = positionOrigin;
        var moved = (xKind != ChartXKind.Category) && PinOrigin(drawnPosition.Start, drawnPosition.End, drawnScale);
        var refitted = Refit();
        var restepped = Restep();
        if (refitted)
        {
            var passes = 1;
            do
            {
                SyncData();
                ResolveSelection();
                Arrange();
                passes++;
            }
            while ((passes < MaxScalePasses) && Refit());
        }
        else if (moved || restepped)
        {
            if (moved)
            {
                RewritePositions(origin);
            }

            Downsample(true);
            Arrange();
        }

        TrackScroll();
        RefreshTip();
    }

    private void RestoreHiddenSeries()
    {
        if (hiddenSeries.Count == 0)
        {
            return;
        }

        var listed = 0;
        foreach (var series in seriesList)
        {
            listed += IsListed(series) ? 1 : 0;
        }

        var togglable = LegendToggleEnabled && (LegendVisible ?? (listed >= 2));
        if (hiddenSeries.RemoveWhere(x => !togglable || !IsListed(x)) > 0)
        {
            rebuildRequired = true;
        }
    }
}
