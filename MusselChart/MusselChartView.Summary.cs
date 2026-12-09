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

            var range = series.Kind == ChartSeriesKind.RangeBar;
            var points = state.Points;
            var count = 0;
            var maximum = 0;
            var minimum = 0;
            var high = Double.NegativeInfinity;
            var low = Double.PositiveInfinity;
            for (var j = 0; j < points.Count; j++)
            {
                var point = points[j];
                if (!Double.IsFinite(point.Value) || (point.X < position.Start) || (point.X > position.End))
                {
                    continue;
                }

                count++;
                if (point.Value > high)
                {
                    high = point.Value;
                    maximum = j;
                }

                var bottom = range ? point.Bottom : point.Value;
                if (bottom < low)
                {
                    low = bottom;
                    minimum = j;
                }
            }

            if (count == 0)
            {
                continue;
            }

            var (format, formatter) = ValueFormatOf(series);
            text.BeginSeries(series.Title, named ? i + 1 : 0);
            text.AddCount(count);
            text.AddMaximum(ChartFormat.Value(high, format, formatter, culture), FormatSummaryPosition(points[maximum]));
            text.AddMinimum(ChartFormat.Value(low, format, formatter, culture), FormatSummaryPosition(points[minimum]));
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
