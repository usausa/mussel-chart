namespace MusselChart;

using Microsoft.AspNetCore.Components;

using MusselChart.Internal;

public sealed partial class MusselChartView
{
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

    private long TimeAt(double pixel, double origin) =>
        ToTicks(drawnPosition.Start + ((Math.Clamp(pixel, origin, origin + drawnLength) - origin) / drawnScale));
}
