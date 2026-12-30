namespace MusselChart;

using System.Globalization;

using MusselChart.Internal;

public sealed partial class MusselChartView
{
    private const double WrittenReach = 1e-3;

    private readonly List<ChartTipRow> tipRows = [];

    private TipQuestion tipQuestion;

    private string? tipText;

    private bool tipOutdated;

    private int tipVersion;

    private string? TipVersionText => tipVersion > 0 ? tipVersion.ToString(CultureInfo.InvariantCulture) : null;

    internal override string? CreateTooltip(string origin, string? scale, double x) => AnswerTip(new TipQuestion(origin, scale, -1, x, Double.NaN));

    internal override string? CreatePointTooltip(string origin, string? scale, int series, double x, double y) => AnswerTip(new TipQuestion(origin, scale, series, x, y));

    private string? AnswerTip(in TipQuestion question)
    {
        tipQuestion = question;
        tipText = DescribeTip(question);
        return tipText;
    }

    private void RefreshTip()
    {
        if (tipOutdated && (tipText is not null))
        {
            var text = DescribeTip(tipQuestion);
            if (!String.Equals(text, tipText, StringComparison.Ordinal))
            {
                tipText = null;
                tipVersion += text is null ? 0 : 1;
            }
        }

        tipOutdated = false;
    }

    private string? DescribeTip(in TipQuestion question) => question.Series < 0
        ? DescribePlace(question.Origin, question.Scale, question.X)
        : DescribePoint(question.Origin, question.Scale, question.Series, question.X, question.Y);

    private string? DescribePlace(string origin, string? scale, double x)
    {
        if (!IsWrittenFrom(origin, scale))
        {
            return null;
        }

        tipRows.Clear();
        string? title = null;
        AddTipRows(x, false, ref title);
        AddTipRows(x, true, ref title);
        SortTipRows();
        return title is null ? null : ChartTip.Create(title, tipRows);
    }

    private string? DescribePoint(string origin, string? scale, int series, double x, double y)
    {
        if (!IsWrittenFrom(origin, scale))
        {
            return null;
        }

        var index = 0;
        foreach (var view in seriesViews)
        {
            if ((view.Markers is not { } markers) || (index++ != series))
            {
                continue;
            }

            foreach (var marker in markers)
            {
                if ((marker.OutsideText is null) && IsWrittenAt(PlaceX(marker.X), marker.XText, x) && Double.Parse(marker.YText, CultureInfo.InvariantCulture).Equals(y) && (FindPoint(view.State, marker.Key) is { } point))
                {
                    tipRows.Clear();
                    tipRows.Add(CreateTipRow(view, point, marker.Size));
                    return ChartTip.Create(FormatPosition(point), tipRows);
                }
            }
        }

        return null;
    }

    private bool IsWrittenFrom(string origin, string? scale) => String.Equals(origin, baseText, StringComparison.Ordinal) && String.Equals(scale, positionScale.Text, StringComparison.Ordinal);

    private void AddTipRows(double x, bool markers, ref string? title)
    {
        foreach (var view in seriesViews)
        {
            if (((view.Markers is not null) == markers) && FindDrawn(view, x, out var key, out var size) && (FindPoint(view.State, key) is { } point))
            {
                title ??= FormatPosition(point);
                tipRows.Add(CreateTipRow(view, point, size));
            }
        }
    }

    private void SortTipRows()
    {
        if (TooltipSortMode == ChartSortMode.None)
        {
            return;
        }

        for (var i = 1; i < tipRows.Count; i++)
        {
            var row = tipRows[i];
            var place = i;
            while ((place > 0) && (TooltipSortMode == ChartSortMode.Descending ? row.Number > tipRows[place - 1].Number : row.Number < tipRows[place - 1].Number))
            {
                tipRows[place] = tipRows[place - 1];
                place--;
            }

            tipRows[place] = row;
        }
    }

    private bool FindDrawn(SeriesView view, double x, out long key, out double size)
    {
        var state = view.State;
        size = 0;
        if (view.Markers is { } markers)
        {
            for (var i = markers.Count - 1; i >= 0; i--)
            {
                if ((markers[i].OutsideText is null) && IsWrittenAt(PlaceX(markers[i].X), markers[i].XText, x))
                {
                    (key, size) = (markers[i].Key, markers[i].Size);
                    return true;
                }
            }
        }
        else if (view.Kind is ChartSeriesKind.Bar or ChartSeriesKind.RangeBar)
        {
            for (var i = state.BarEnd - 1; i >= state.BarStart; i--)
            {
                var bar = state.Bars[i];
                if (IsWrittenAt(PlaceX(bar.X), bar.XText, x) && view.TryGetBarRange(bar, out _, out _))
                {
                    key = bar.Key;
                    return true;
                }
            }
        }
        else
        {
            for (var i = state.ChunkEnd - 1; i >= state.ChunkStart; i--)
            {
                var points = state.Chunks[i].Points;
                for (var j = points.Length - 1; j >= 0; j--)
                {
                    if (IsWrittenAt(points[j].X, points[j].XText, x))
                    {
                        key = points[j].Sequence;
                        return true;
                    }
                }
            }
        }

        key = -1;
        return false;
    }

    private static bool IsWrittenAt(double place, string text, double x) =>
        (Math.Abs(place - x) <= Math.Max(Math.Abs(x) * 1e-8, WrittenReach)) && Double.Parse(text, CultureInfo.InvariantCulture).Equals(x);

    private static SeriesPoint? FindPoint(SeriesState state, long sequence)
    {
        var points = state.Points;
        var index = FindSequence(points, sequence);
        return (index < points.Count) && (points[index].Sequence == sequence) ? points[index] : null;
    }

    private ChartTipRow CreateTipRow(SeriesView view, in SeriesPoint point, double size)
    {
        var (format, formatter) = ValueFormatOf(view.State.Series);
        var value = ChartFormat.Value(point.Value, format, formatter, culture);
        return new ChartTipRow(view.State.ColorOf(view.State.PaintedValueOf(point)), view.State.Series.Title, view.Kind switch
        {
            ChartSeriesKind.RangeBar or ChartSeriesKind.RangeArea => $"{ChartFormat.Value(point.Bottom, format, formatter, culture)} – {value}",
            ChartSeriesKind.Bubble => $"{value} ({CompactNumberFormat.Format(size, culture)})",
            _ => value
        }, point.Value);
    }

    private readonly record struct TipQuestion(string Origin, string? Scale, int Series, double X, double Y);
}
