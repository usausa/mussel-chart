namespace MusselChart;

using MusselChart.Internal;

public sealed partial class MusselChartView
{
    private const double DataLabelFontSize = 11;

    private const double DataLabelOffset = 4;

    private const double DataLabelPadding = 1;

    private const double DataLabelSpacing = 2;

    private const double LiveDotRadius = 4;

    private const double LabelEdgeTolerance = 0.5;

    private readonly List<DataLabelView> dataLabels = [];

    private readonly List<DataLabelView> secondaryDataLabels = [];

    private readonly List<LabelItem> labelItems = [];

    private readonly List<LabelSeries> labelSeries = [];

    private readonly List<LabelBox> placedLabels = [];

    private void ArrangeDataLabels(in PositionRange position, in LabelBox plot)
    {
        dataLabels.Clear();
        secondaryDataLabels.Clear();
        labelItems.Clear();
        labelSeries.Clear();
        placedLabels.Clear();
        var mode = DataLabelsMode;
        if (mode == ChartDataLabelsMode.None)
        {
            return;
        }

        foreach (var view in seriesViews)
        {
            if ((view.Markers is null) && (view.Kind != ChartSeriesKind.RangeArea))
            {
                labelSeries.Add(CollectLabelItems(view, position));
            }
        }

        var all = mode == ChartDataLabelsMode.All;
        var last = all || (mode == ChartDataLabelsMode.Last);
        var extremes = all || (mode == ChartDataLabelsMode.MinMax);
        if (last)
        {
            foreach (var series in labelSeries)
            {
                if (series.Last >= 0)
                {
                    PlaceDataLabel(series, series.Last, plot);
                }
            }
        }

        if (extremes)
        {
            foreach (var series in labelSeries)
            {
                if ((series.Maximum >= 0) && !(last && (series.Maximum == series.Last)))
                {
                    PlaceDataLabel(series, series.Maximum, plot);
                }
            }

            foreach (var series in labelSeries)
            {
                if ((series.Minimum >= 0) && (series.Minimum != series.Maximum) && !(last && (series.Minimum == series.Last)))
                {
                    PlaceDataLabel(series, series.Minimum, plot);
                }
            }
        }

        if (!all)
        {
            return;
        }

        foreach (var series in labelSeries)
        {
            for (var i = series.Start; i < series.End; i++)
            {
                if ((i != series.Last) && (i != series.Maximum) && (i != series.Minimum))
                {
                    PlaceDataLabel(series, i, plot);
                }
            }
        }
    }

    private LabelSeries CollectLabelItems(SeriesView view, in PositionRange position)
    {
        var state = view.State;
        var share = (stackMode == ChartStackMode.Percent) && (state.Series.StackKey is not null);
        var start = labelItems.Count;
        var dropped = false;
        if (IsBarKind(view.Kind))
        {
            var range = view.Kind == ChartSeriesKind.RangeBar;
            for (var b = state.BarStart; b < state.BarEnd; b++)
            {
                var bar = state.Bars[b];
                if ((bar.X < position.Start) || (bar.X > position.End))
                {
                    continue;
                }

                dropped = true;
                if ((view.Log && !(bar.Top > 0)) || !view.TryGetBarRange(bar, out var low, out var high))
                {
                    continue;
                }

                dropped = false;
                var value = share ? Math.Sign(bar.Value) * (bar.Top - bar.Bottom) : bar.Value;
                labelItems.Add(new LabelItem(bar.Key, bar.X + state.BarOffset, low, high, value, range ? bar.Bottom : value) { Painted = state.PaintedValueOf(bar), Dimmed = view.Picking && !view.IsPicked(bar) });
            }
        }
        else
        {
            var points = state.Points;
            var (from, to) = state.FindPoints(position.Start, position.End);
            for (var i = from; i < to; i++)
            {
                var point = points[i];
                if (!Double.IsFinite(point.Value) || (point.X < position.Start) || (point.X > position.End))
                {
                    continue;
                }

                dropped = view.Log && !(point.Top > 0);
                if (!dropped)
                {
                    var value = share ? point.Top - point.Bottom : point.Value;
                    var top = view.Log ? Math.Log10(point.Top) : point.Top;
                    labelItems.Add(new LabelItem(point.Sequence, point.X, top, top, value, value));
                }
            }
        }

        var end = labelItems.Count;
        var maximum = -1;
        var minimum = -1;
        for (var i = start; i < end; i++)
        {
            if ((maximum < 0) || (labelItems[i].Value > labelItems[maximum].Value))
            {
                maximum = i;
            }

            if ((minimum < 0) || (labelItems[i].LowValue < labelItems[minimum].LowValue))
            {
                minimum = i;
            }
        }

        return new LabelSeries(view, share, start, end, (end > start) && !dropped ? end - 1 : -1, maximum, minimum);
    }

    private void PlaceDataLabel(in LabelSeries series, int index, in LabelBox plot)
    {
        var view = series.View;
        var axis = AxisOf(view.State.Series);
        var map = axis.Map;
        var frame = new LabelBox(plot.Left - map.OriginX, plot.Top - map.OriginY, plot.Right - map.OriginX, plot.Bottom - map.OriginY);
        var item = labelItems[index];
        if (!IsBarKind(view.Kind))
        {
            var text = FormatDataLabel(axis, view.State.Series.Options, item.Value, series.Share);
            var live = view.State.Series.Options.Live && (index == series.Last);
            if (TryPlaceLineLabel(view, item, ChartText.Measure(text, DataLabelFontSize), live, map, frame, out var box))
            {
                AddDataLabel(axis, view.State, item.Key, false, text, box, null, false);
            }

            return;
        }

        PlaceBarLabel(series, item, true, axis, frame);
        if ((view.Kind == ChartSeriesKind.RangeBar) && (!view.Log || (item.LowValue > 0)))
        {
            PlaceBarLabel(series, item, false, axis, frame);
        }
    }

    private void PlaceBarLabel(in LabelSeries series, in LabelItem item, bool high, ValueAxisState axis, in LabelBox plot)
    {
        var view = series.View;
        var text = FormatDataLabel(axis, view.State.Series.Options, high ? item.Value : item.LowValue, series.Share);
        var atHigh = view.Kind == ChartSeriesKind.RangeBar ? high : item.Value >= 0;
        if (TryPlaceBarLabel(view, item, atHigh, ChartText.Measure(text, DataLabelFontSize), axis.Map, plot, out var box, out var inside))
        {
            AddDataLabel(axis, view.State, item.Key, !high, text, box, inside ? ChartColor.Contrast(view.State.ColorOf(item.Painted)) : null, inside && item.Dimmed);
        }
    }

    private void AddDataLabel(ValueAxisState axis, SeriesState state, long key, bool low, string text, in LabelBox box, string? fill, bool dimmed)
    {
        placedLabels.Add(ToPrimaryOrigin(box, axis.Map));
        (ReferenceEquals(axis, secondary) ? secondaryDataLabels : dataLabels).Add(new DataLabelView(
            new DataLabelKey(state, key, low),
            ChartGeometry.Text((box.Left + box.Right) / 2),
            ChartGeometry.Text((box.Top + box.Bottom) / 2),
            fill,
            text)
        {
            Class = dimmed ? "mussel-data-label mussel-dimmed" : "mussel-data-label"
        });
    }

    private LabelBox ToPrimaryOrigin(in LabelBox box, in PlotMap map)
    {
        var dx = map.OriginX - primary.Map.OriginX;
        var dy = map.OriginY - primary.Map.OriginY;
        return new LabelBox(box.Left + dx, box.Top + dy, box.Right + dx, box.Bottom + dy);
    }

    private string FormatDataLabel(ValueAxisState axis, SeriesOptions options, double value, bool share)
    {
        var settings = axis.Axis;
        if (share)
        {
            return axis.Percent && (settings is not null) && ((settings.LabelFormat is not null) || (settings.LabelFormatter is not null))
                ? ChartFormat.Value(value, settings.LabelFormat, settings.LabelFormatter, culture)
                : (value / 100).ToString("P0", culture);
        }

        var (format, formatter) = ChartFormat.Pick(options.ValueFormat, options.ValueFormatter, settings?.LabelFormat, settings?.LabelFormatter);
        return ChartFormat.Value(value, format, formatter, culture);
    }

    private bool TryPlaceBarLabel(SeriesView view, in LabelItem item, bool atHigh, double width, in PlotMap map, in LabelBox plot, out LabelBox box, out bool inside)
    {
        var half = view.State.BarWidth / 2;
        var (x1, y1) = map.MapFromOrigin(item.Position - half, item.Low);
        var (x2, y2) = map.MapFromOrigin(item.Position + half, item.High);
        var bar = new LabelBox(Math.Max(Math.Min(x1, x2), plot.Left), Math.Max(Math.Min(y1, y2), plot.Top), Math.Min(Math.Max(x1, x2), plot.Right), Math.Min(Math.Max(y1, y2), plot.Bottom));
        inside = true;
        if ((bar.Right < bar.Left - LabelEdgeTolerance) || (bar.Bottom < bar.Top - LabelEdgeTolerance))
        {
            box = default;
            return false;
        }

        var height = ChartText.LineHeight(DataLabelFontSize);
        var centerX = (bar.Left + bar.Right) / 2;
        var centerY = (bar.Top + bar.Bottom) / 2;
        if (view.StackGap > 0)
        {
            box = CreateBox(centerX - (width / 2), centerY - (height / 2), width, height);
            return FitsInside(bar, box) && IsFree(box, map);
        }

        if (map.Horizontal)
        {
            var top = Shift(centerY - (height / 2), height, plot.Top, plot.Bottom);
            box = atHigh ? CreateBox(bar.Right + DataLabelOffset, top, width, height) : CreateBox(bar.Left - DataLabelOffset - width, top, width, height);
        }
        else
        {
            var left = Shift(centerX - (width / 2), width, plot.Left, plot.Right);
            box = atHigh ? CreateBox(left, bar.Top - DataLabelOffset - height, width, height) : CreateBox(left, bar.Bottom + DataLabelOffset, width, height);
        }

        if (IsInside(plot, box) && IsFree(box, map))
        {
            inside = false;
            return true;
        }

        if (map.Horizontal)
        {
            box = atHigh ? CreateBox(bar.Right - DataLabelOffset - width, centerY - (height / 2), width, height) : CreateBox(bar.Left + DataLabelOffset, centerY - (height / 2), width, height);
        }
        else
        {
            box = atHigh ? CreateBox(centerX - (width / 2), bar.Top + DataLabelOffset, width, height) : CreateBox(centerX - (width / 2), bar.Bottom - DataLabelOffset - height, width, height);
        }

        return FitsInside(bar, box) && IsFree(box, map);
    }

    private bool TryPlaceLineLabel(SeriesView view, in LabelItem item, double width, bool live, in PlotMap map, in LabelBox plot, out LabelBox box)
    {
        var (x, y) = map.MapFromOrigin(item.Position, item.High);
        if (!IsInside(plot, new LabelBox(x, y, x, y)))
        {
            box = default;
            return false;
        }

        var height = ChartText.LineHeight(DataLabelFontSize);
        var marker = view.State.MarksAll || HasPointMark(view.State.PointMarkViews, item.Key) ? view.State.MarkerExtent : 0;
        var offset = Math.Max(Math.Max(live ? LiveDotRadius : 0, view.State.Series.Options.Thickness / 2), marker) + DataLabelOffset;
        if (map.Horizontal)
        {
            var top = Shift(y - (height / 2), height, plot.Top, plot.Bottom);
            box = CreateBox(x + offset, top, width, height);
            if (IsInside(plot, box) && IsFree(box, map))
            {
                return true;
            }

            box = CreateBox(x - offset - width, top, width, height);
        }
        else
        {
            var left = Shift(x - (width / 2), width, plot.Left, plot.Right);
            box = CreateBox(left, y - offset - height, width, height);
            if (IsInside(plot, box) && IsFree(box, map))
            {
                return true;
            }

            box = CreateBox(left, y + offset, width, height);
        }

        return IsInside(plot, box) && IsFree(box, map);
    }

    private static bool HasPointMark(List<PointMark> marks, long key)
    {
        var low = 0;
        var high = marks.Count - 1;
        while (low <= high)
        {
            var middle = low + ((high - low) / 2);
            var found = marks[middle].Key;
            if (found == key)
            {
                return true;
            }

            if (found < key)
            {
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        return false;
    }

    private bool IsFree(in LabelBox box, in PlotMap map)
    {
        var shifted = ToPrimaryOrigin(box, map);
        foreach (var placed in placedLabels)
        {
            if ((shifted.Left < placed.Right + DataLabelSpacing) && (shifted.Right > placed.Left - DataLabelSpacing) && (shifted.Top < placed.Bottom + DataLabelSpacing) && (shifted.Bottom > placed.Top - DataLabelSpacing))
            {
                return false;
            }
        }

        return true;
    }

    private static LabelBox CreateBox(double left, double top, double width, double height) => new(left, top, left + width, top + height);

    private static double Shift(double start, double length, double low, double high) =>
        length <= high - low ? Math.Clamp(start, low, high - length) : start;

    private static bool IsInside(in LabelBox plot, in LabelBox box) =>
        (box.Left >= plot.Left - LabelEdgeTolerance) && (box.Right <= plot.Right + LabelEdgeTolerance) && (box.Top >= plot.Top - LabelEdgeTolerance) && (box.Bottom <= plot.Bottom + LabelEdgeTolerance);

    private static bool FitsInside(in LabelBox bar, in LabelBox box) =>
        (box.Left >= bar.Left + DataLabelPadding) && (box.Right <= bar.Right - DataLabelPadding) && (box.Top >= bar.Top + DataLabelPadding) && (box.Bottom <= bar.Bottom - DataLabelPadding);

    private readonly record struct LabelItem(long Key, double Position, double Low, double High, double Value, double LowValue)
    {
        public double Painted { get; init; }

        public bool Dimmed { get; init; }
    }

    private readonly record struct LabelSeries(SeriesView View, bool Share, int Start, int End, int Last, int Maximum, int Minimum);

    private readonly record struct LabelBox(double Left, double Top, double Right, double Bottom);
}
