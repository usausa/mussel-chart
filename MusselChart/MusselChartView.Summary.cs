namespace MusselChart;

using System.Globalization;

using MusselChart.Internal;

public sealed partial class MusselChartView
{
    private string? summaryText;

    private void ArrangeSummary(in PositionRange position)
    {
        summaryText = null;
        if ((AdditionalAttributes is { } attributes) && (attributes.ContainsKey("aria-label") || attributes.ContainsKey("aria-labelledby")))
        {
            return;
        }

        var text = new ChartSummaryText(Culture ?? CultureInfo.CurrentUICulture, culture);
        var named = visibleStates.Count > 1;
        for (var i = 0; i < seriesList.Count; i++)
        {
            var series = seriesList[i];
            var state = states[series];
            if (!state.Visible)
            {
                continue;
            }

            var statistics = state.MeasureStatistics(position.Start, position.End);
            if (statistics.Count == 0)
            {
                continue;
            }

            var range = series.Kind == ChartSeriesKind.RangeBar;
            var points = state.Points;
            var (format, formatter) = ValueFormatOf(series);
            text.BeginSeries(series.Title, named ? i + 1 : 0);
            text.AddCount(statistics.Count);
            text.AddMaximum(ChartFormat.Value(statistics.High, format, formatter, culture), FormatSummaryPosition(points[statistics.HighIndex]));
            text.AddMinimum(ChartFormat.Value(range ? statistics.LowBottom : statistics.Low, format, formatter, culture), FormatSummaryPosition(points[range ? statistics.LowBottomIndex : statistics.LowIndex]));
        }

        summaryText = text.Build();
    }

    private string FormatSummaryPosition(in SeriesPoint point) => xKind switch
    {
        ChartXKind.Time => new DateTime(Math.Clamp(ChartTime.ToZoneTicks(point.Ticks, zone), 0, DateTime.MaxValue.Ticks)).ToString(timeFormat, CultureInfo.InvariantCulture),
        ChartXKind.Number => ChartFormat.Value(point.X, xAxis?.LabelFormat, (xAxis as NumericAxisBase)?.LabelFormatter, culture),
        _ => categories[(int)point.X]
    };
}
