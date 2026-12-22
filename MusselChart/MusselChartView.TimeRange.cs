namespace MusselChart;

using Microsoft.AspNetCore.Components;

using MusselChart.Internal;

public sealed partial class MusselChartView
{
    private PanArea? panArea;

    [Parameter]
    public EventCallback<ChartTimeRange> TimeRangeSelected { get; set; }

    internal override bool RangeSelectable => TimeRangeSelected.HasDelegate && (xKind == ChartXKind.Time);

    private string RangePlot => plotLeftText + " " + plotTopText + " " + plotRightText + " " + plotBottomText;

    internal override Task OnRangeAsync(double start, double end)
    {
        if (!RangeSelectable)
        {
            return Task.CompletedTask;
        }

        var origin = Orientation == ChartOrientation.Horizontal ? plotBox.Top : plotBox.Left;
        return ReportTimeRangeAsync(TimeRangeSelected, TimeAt(Math.Min(start, end), origin), TimeAt(Math.Max(start, end), origin));
    }

    internal override Task OnPanAsync(double shift) => panArea is null
        ? Task.CompletedTask
        : ReportPannedRangeAsync(TimeRangeSelected, ToTicks(drawnPosition.Start), ToTicks(drawnPosition.End), shift / drawnScale * TimeSpan.TicksPerSecond);

    private long TimeAt(double pixel, double origin) =>
        ToTicks(drawnPosition.Start + ((Math.Clamp(pixel, origin, origin + drawnLength) - origin) / drawnScale));

    private void ArrangePan(in LabelBox plot, bool labelsVisible)
    {
        var axis = xAxis as DateTimeAxis;
        TrackRange(axis?.Minimum, axis?.Maximum, axis?.WindowSize);
        if (!RangeSelectable || !labelsVisible)
        {
            panArea = null;
            return;
        }

        panArea = Orientation == ChartOrientation.Horizontal
            ? new PanArea("0", plotTopText, plotLeftText, ChartFormat.Pixel(plot.Bottom - plot.Top))
            : new PanArea(plotLeftText, plotBottomText, ChartFormat.Pixel(plot.Right - plot.Left), ChartFormat.Pixel(Height - plot.Bottom));
    }

    private readonly record struct PanArea(string X, string Y, string Width, string Height);
}
