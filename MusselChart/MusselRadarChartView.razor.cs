namespace MusselChart;

using System.Globalization;

using Microsoft.AspNetCore.Components;

using MusselChart.Internal;

public sealed partial class MusselRadarChartView
{
    private const double RingMargin = 5;

    private const double LevelBoxPadding = 2;

    private readonly string maskId = "mussel-" + Guid.NewGuid().ToString("N")[..12];

    private readonly RadarLayout layout = new();

    private readonly List<RadarSeriesBase> seriesList = [];

    private readonly HashSet<RadarSeriesBase> hiddenSeries = new(ReferenceEqualityComparer.Instance);

    private readonly Dictionary<object, object> copies = new(ReferenceEqualityComparer.Instance);

    private readonly List<(ChartSourceLog? Log, long Version)> logs = [];

    private readonly List<ChartLegendItem> legendItems = [];

    private readonly List<PolygonView> polygons = [];

    private readonly List<AxisLabelView> axisLabels = [];

    private readonly List<LevelLabelView> levelLabels = [];

    private readonly List<AxisAreaView> axisAreas = [];

    private readonly List<List<RadarPoint>> points = [];

    private readonly List<bool> visible = [];

    private readonly List<ChartTipRow> tipRows = [];

    private readonly List<ChartTipMark> tipMarks = [];

    private string[] colors = [];

    private string gridPath = string.Empty;

    private string centerX = string.Empty;

    private string emptyText = string.Empty;

    private bool refreshRequested;

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    [Parameter]
    public IReadOnlyList<string>? Palette { get; set; }

    [Parameter]
    public double? Minimum { get; set; }

    [Parameter]
    public double? Maximum { get; set; }

    [Parameter]
    public ChartRadarGridShape GridShape { get; set; }

    [Parameter]
    public int LevelCount { get; set; } = 5;

    [Parameter]
    public string? ValueFormat { get; set; }

    [Parameter]
    public Func<double, string>? ValueFormatter { get; set; }

    [Parameter]
    public bool? LegendVisible { get; set; }

    [Parameter]
    public ChartLegendPosition LegendPosition { get; set; } = ChartLegendPosition.Bottom;

    [Parameter]
    public bool LegendToggleEnabled { get; set; }

    internal void AddSeries(RadarSeriesBase series)
    {
        seriesList.Add(series);
        RequestChildRender();
    }

    internal void RemoveSeries(RadarSeriesBase series)
    {
        seriesList.Remove(series);
        hiddenSeries.Remove(series);
        RequestChildRender();
    }

    internal void InvalidateSeries() => RequestChildRender();

    private protected override void Refresh() => refreshRequested = true;

    private bool IsSeriesVisible(RadarSeriesBase series) => series.IsVisible && !hiddenSeries.Contains(series);

    private static bool IsListed(RadarSeriesBase series) => series.LegendVisible && !String.IsNullOrEmpty(series.Title);

    private void Prepare()
    {
        EndChildren();
        RestoreHiddenSeries();
        var culture = Culture ?? CultureInfo.CurrentCulture;
        var options = new RadarLayoutOptions
        {
            Minimum = Minimum,
            Maximum = Maximum,
            GridShape = GridShape,
            LevelCount = LevelCount,
            ValueFormat = ValueFormat,
            ValueFormatter = ValueFormatter,
            Culture = culture
        };

        visible.Clear();
        laidOut.Clear();
        laidOut.AddRange(seriesList);
        while (points.Count < seriesList.Count)
        {
            points.Add([]);
        }

        points.RemoveRange(seriesList.Count, points.Count - seriesList.Count);
        foreach (var series in seriesList)
        {
            WatchSource(series.Source);
        }

        BeginRender();
        logs.Clear();
        foreach (var series in seriesList)
        {
            var log = LogOf(series.Source);
            logs.Add((log, log?.Changes.Version ?? 0));
        }

        for (var s = 0; s < seriesList.Count; s++)
        {
            points[s].Clear();
            seriesList[s].ReadPoints(points[s], copies, logs[s].Log, logs[s].Version, refreshRequested);
            visible.Add(IsSeriesVisible(seriesList[s]));
        }

        copies.Clear();
        refreshRequested = false;
        ResolveSelection();

        layout.Update(Width, Height, options, points, visible, RingMargin);
        PrepareSelection();

        gridPath = layout.AxisCount > 0 ? layout.CreateGridPath() : string.Empty;
        centerX = ChartGeometry.Text(layout.CenterX);
        emptyText = layout.HasValues ? string.Empty : EmptyText ?? string.Empty;

        var palette = Palette ?? ChartPalettes.DefaultLight;
        if (colors.Length != seriesList.Count)
        {
            colors = new string[seriesList.Count];
        }

        for (var i = 0; i < colors.Length; i++)
        {
            colors[i] = seriesList[i].Color ?? ChartColor.At(palette, i);
        }

        polygons.Clear();
        for (var s = 0; s < seriesList.Count; s++)
        {
            if (visible[s] && (layout.AxisCount > 0))
            {
                var series = seriesList[s];
                var dimmed = (pickedSeries >= 0) && (s != pickedSeries);
                polygons.Add(new PolygonView(series.LegendKey, layout.CreatePolygon(s), colors[s], series.FillOpacity.ToString("0.###", CultureInfo.InvariantCulture), ChartFormat.Pixel(series.Thickness), dimmed ? "mussel-radar-fill mussel-dimmed" : "mussel-radar-fill"));
            }
        }

        ArrangeSelectionMarks();
        ArrangeLabels();
        ArrangeAreas(culture);
        ArrangeLegend();
    }

    private void ArrangeLabels()
    {
        axisLabels.Clear();
        levelLabels.Clear();
        if (!layout.ShowsLabels)
        {
            return;
        }

        for (var k = 0; k < layout.Axes.Count; k++)
        {
            var axis = layout.Axes[k];
            if (axis.Text is not null)
            {
                axisLabels.Add(new AxisLabelView(ChartGeometry.Text(axis.LabelX), ChartGeometry.Text(axis.LabelY), axis.Anchor, axis.Text, (k == pickedAxis) && (pickedSeries < 0) ? "mussel-radar-axis mussel-radar-picked" : "mussel-radar-axis"));
            }
        }

        var height = ChartText.LineHeight(RadarLayout.LabelFontSize);
        foreach (var level in layout.Levels)
        {
            var y = layout.CenterY - (layout.Radius * layout.GetRatio(level.Value));
            levelLabels.Add(new LevelLabelView(
                ChartGeometry.Text(y),
                level.Text,
                ChartGeometry.Text(layout.CenterX - (level.Width / 2) - LevelBoxPadding),
                ChartGeometry.Text(y - (height / 2)),
                ChartGeometry.Text(level.Width + (LevelBoxPadding * 2)),
                ChartGeometry.Text(height)));
        }
    }

    private void ArrangeAreas(CultureInfo culture)
    {
        axisAreas.Clear();
        if (TrackballMode != ChartTrackballMode.Hover)
        {
            return;
        }

        for (var k = 0; k < layout.AxisCount; k++)
        {
            tipRows.Clear();
            tipMarks.Clear();
            for (var s = 0; s < seriesList.Count; s++)
            {
                var value = layout.GetValue(s, k);
                if (!visible[s] || !Double.IsFinite(value))
                {
                    continue;
                }

                var series = seriesList[s];
                var (format, formatter) = ChartFormat.Pick(series.ValueFormat, series.ValueFormatter, ValueFormat, ValueFormatter);
                var text = ChartFormat.Value(value, format, formatter, culture);
                tipRows.Add(new ChartTipRow(colors[s], series.Title, text));
                var (x, y) = layout.GetPoint(k, layout.GetRatio(value));
                tipMarks.Add(new ChartTipMark(x, y, colors[s]));
            }

            var (endX, endY) = layout.GetPoint(k, 1);
            var tip = ChartTip.Create(layout.Axes[k].Header, tipRows, tipMarks, new ChartTipLine(layout.CenterX, layout.CenterY, endX, endY));
            axisAreas.Add(new AxisAreaView(layout.CreateAxisArea(k), tip));
        }
    }

    private void ArrangeLegend()
    {
        legendItems.Clear();
        var listed = 0;
        foreach (var series in seriesList)
        {
            listed += IsListed(series) ? 1 : 0;
        }

        if (!(LegendVisible ?? (listed >= 2)))
        {
            return;
        }

        for (var i = 0; i < seriesList.Count; i++)
        {
            var series = seriesList[i];
            if (IsListed(series))
            {
                legendItems.Add(new ChartLegendItem(series.LegendKey, series.Title!, colors[i], null, !IsSeriesVisible(series)));
            }
        }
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
        hiddenSeries.RemoveWhere(x => !togglable || !IsListed(x));
    }

    private void ToggleSeries(string key)
    {
        if (!LegendToggleEnabled || (seriesList.Find(x => String.Equals(x.LegendKey, key, StringComparison.Ordinal)) is not { } series))
        {
            return;
        }

        if (!hiddenSeries.Remove(series) && (seriesList.Count(IsSeriesVisible) > 1))
        {
            hiddenSeries.Add(series);
        }
    }

    private readonly record struct PolygonView(string Key, string Points, string Color, string Opacity, string Thickness, string Class);

    private readonly record struct AxisLabelView(string X, string Y, string Anchor, string Text, string Class);

    private readonly record struct LevelLabelView(string Y, string Text, string BoxX, string BoxY, string BoxWidth, string BoxHeight);

    private readonly record struct AxisAreaView(string Path, string Tip);
}
