namespace MusselChart;

using System.Globalization;

using MusselChart.Internal;

public sealed partial class MusselChartView
{
    private const double TitleFontSize = 11;

    private const double TitleGap = 4;

    private const double TitleMarkerSize = 8;

    private const double TitleMarkerGap = 4;

    private static readonly double TitleHeight = ChartText.LineHeight(TitleFontSize);

    private static readonly double TitleSpace = TitleHeight + TitleGap;

    private static readonly IReadOnlyList<string> NoTitleColors = [];

    private readonly List<AxisTitleView> axisTitles = [];

    private static ChartAxis? TitleOf(ChartAxis? axis, bool shown) =>
        shown && !String.IsNullOrEmpty(axis?.Title) && (axis.IsVisible ?? true) ? axis : null;

    private static bool IsRotatedTitle(ChartAxis? axis) => axis?.TitleOrientation == ChartOrientation.Vertical;

    private static bool IsRowTitle(ChartAxis? axis) => (axis is not null) && (axis.TitleOrientation != ChartOrientation.Vertical);

    private static double MarkersWidth(int count) => count * (TitleMarkerSize + TitleMarkerGap);

    private IReadOnlyList<string> TitleColors(ValueAxisState axis) => hasSecondaryAxis ? [.. axis.Visible.Select(static x => x.Color)] : NoTitleColors;

    private void PlaceAxisTitles(in TitleAxes axes, bool horizontal, double plotLeft, double plotTop, double plotRight, double plotBottom, double rowSpace)
    {
        var both = IsRowTitle(axes.Left) && IsRowTitle(axes.Right);
        var rowWidth = Width - (PlotPadding * 2);
        var rowMax = both ? (rowWidth - LabelGap) / 2 : rowWidth;
        var rowY = (PlotPadding / 2) + (TitleHeight / 2);
        var middle = (plotTop + plotBottom) / 2;
        var height = plotBottom - plotTop;
        if (axes.Left is { } left)
        {
            var colors = horizontal ? NoTitleColors : TitleColors(primary);
            if (IsRotatedTitle(left))
            {
                AddRotatedTitle(left.Title!, PlotPadding + (TitleHeight / 2), middle, -90, false, colors, height);
            }
            else
            {
                AddRowTitle(left.Title!, PlotPadding, rowY, false, colors, rowMax);
            }
        }

        if (axes.Right is { } right)
        {
            var colors = TitleColors(secondary);
            if (IsRotatedTitle(right))
            {
                AddRotatedTitle(right.Title!, Width - PlotPadding - (TitleHeight / 2), middle, 90, true, colors, height);
            }
            else
            {
                AddRowTitle(right.Title!, Width - PlotPadding, rowY, true, colors, rowMax);
            }
        }

        if (axes.Bottom is { } bottom)
        {
            AddCenteredTitle(bottom.Title!, Height - (PlotPadding / 2) - (TitleHeight / 2), horizontal ? TitleColors(primary) : NoTitleColors, plotLeft, plotRight);
        }

        if (axes.Top is { } top)
        {
            AddCenteredTitle(top.Title!, rowSpace + (PlotPadding / 2) + (TitleHeight / 2), TitleColors(secondary), plotLeft, plotRight);
        }
    }

    private void AddRowTitle(string title, double x, double y, bool end, IReadOnlyList<string> colors, double maxWidth)
    {
        var markers = MarkersWidth(colors.Count);
        var text = ChartText.Truncate(title, TitleFontSize, Math.Max(maxWidth - markers, 0));
        if (end)
        {
            var textEnd = x - markers;
            axisTitles.Add(new AxisTitleView(text, ChartFormat.Pixel(textEnd), ChartFormat.Pixel(y), "end", null, CreateTitleMarkers(colors, textEnd + TitleMarkerGap, y)));
            return;
        }

        axisTitles.Add(new AxisTitleView(text, ChartFormat.Pixel(x + markers), ChartFormat.Pixel(y), "start", null, CreateTitleMarkers(colors, x, y)));
    }

    private void AddCenteredTitle(string title, double y, IReadOnlyList<string> colors, double left, double right)
    {
        var markers = MarkersWidth(colors.Count);
        var text = ChartText.Truncate(title, TitleFontSize, Math.Max(right - left - markers, 0));
        var total = markers + ChartText.Measure(text, TitleFontSize);
        var start = Math.Max(left, Math.Min(((left + right) / 2) - (total / 2), right - total));
        axisTitles.Add(new AxisTitleView(text, ChartFormat.Pixel(start + markers), ChartFormat.Pixel(y), "start", null, CreateTitleMarkers(colors, start, y)));
    }

    private void AddRotatedTitle(string title, double x, double y, double angle, bool textFirst, IReadOnlyList<string> colors, double length)
    {
        var markers = MarkersWidth(colors.Count);
        var text = ChartText.Truncate(title, TitleFontSize, Math.Max(length - markers, 0));
        var width = ChartText.Measure(text, TitleFontSize);
        var total = markers + width;
        var start = Math.Max(-length / 2, Math.Min(-total / 2, (length / 2) - total));
        var transform = String.Create(CultureInfo.InvariantCulture, $"translate({ChartFormat.Pixel(x)} {ChartFormat.Pixel(y)}) rotate({angle})");
        var textX = textFirst ? start : start + markers;
        var markerX = textFirst ? start + width + TitleMarkerGap : start;
        axisTitles.Add(new AxisTitleView(text, ChartFormat.Pixel(textX), "0", "start", transform, CreateTitleMarkers(colors, markerX, 0)));
    }

    private static List<AxisTitleMarker> CreateTitleMarkers(IReadOnlyList<string> colors, double x, double y)
    {
        var markers = new List<AxisTitleMarker>(colors.Count);
        for (var i = 0; i < colors.Count; i++)
        {
            markers.Add(new AxisTitleMarker(ChartFormat.Pixel(x + (i * (TitleMarkerSize + TitleMarkerGap)) + (TitleMarkerSize / 2)), ChartFormat.Pixel(y), colors[i]));
        }

        return markers;
    }

    private readonly record struct TitleAxes(ChartAxis? Left, ChartAxis? Right, ChartAxis? Bottom, ChartAxis? Top);
}
