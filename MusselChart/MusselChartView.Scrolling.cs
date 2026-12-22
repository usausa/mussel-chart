namespace MusselChart;

using System.Globalization;

using MusselChart.Internal;

public sealed partial class MusselChartView
{
    private const double ScrollBarSpace = 12;

    private const double ScrollLabelGap = 4;

    private ScrollFrame? scrollFrame;

    private double scrollLength;

    private bool scrollStarted;

    private string? scrollStart;

    private string ScrollClass => Measured ? "mussel-wide" : Prerendering ? "mussel-wide mussel-prerendering" : "mussel-wide mussel-unmeasured";

    private double MeasureCategories()
    {
        var length = categories.Count * ((xAxis as CategoryAxis)?.CategoryWidth ?? 0);
        return Double.IsFinite(length) ? length : 0;
    }

    private void ArrangeScroll(in LabelBox view, in LabelBox plot, in LabelBox clip, double bottomSpace, bool labelsVisible)
    {
        var horizontal = Orientation == ChartOrientation.Horizontal;
        scrollLength = horizontal ? plot.Bottom - view.Bottom : plot.Right - view.Right;
        var labelled = labelsVisible && (selectedLabels.Count > 0);
        var before = labelled ? Math.Max(-labelExtents[selectedLabels[0]].Start, 0) + ScrollLabelGap : 0;
        var after = labelled ? Math.Max(labelExtents[selectedLabels[^1]].End - drawnLength, 0) + ScrollLabelGap : 0;
        var data = String.Create(CultureInfo.InvariantCulture, $"{ChartFormat.Pixel(view.Left)} {ChartFormat.Pixel(view.Top)} {ChartFormat.Pixel(view.Right)} {ChartFormat.Pixel(view.Bottom)}");
        if (horizontal)
        {
            var top = Math.Floor(Math.Min(clip.Top, view.Top - before));
            var bottom = Math.Ceiling(Math.Max(clip.Bottom, view.Bottom + after));
            var width = Width - ScrollBarSpace;
            var path = ScrollPath(clip.Left, clip.Top - top, clip.Right, clip.Bottom - top)
                + ScrollPath(0, view.Top - before - top, view.Left - ScrollLabelGap, view.Bottom + after - top)
                + ScrollPath(width, 0, Width, bottom - top);
            scrollFrame = CreateScrollFrame(top, bottom - top, path, data, width, bottom - top + scrollLength);
            return;
        }

        var height = Height - bottomSpace;
        var end = height - ScrollBarSpace;
        var outline = ScrollPath(clip.Left, 0, clip.Right, clip.Bottom)
            + ScrollPath(Math.Max(view.Left - before, 0), view.Bottom + ScrollLabelGap, Math.Min(view.Right + after, Width), end)
            + ScrollPath(0, end, Width, height);
        scrollFrame = CreateScrollFrame(0, height, outline, data, Width + scrollLength, end);
    }

    private ScrollFrame CreateScrollFrame(double top, double height, string clip, string view, double drawingWidth, double drawingHeight) => new(
        $"top:{ChartFormat.Pixel(top)}px;width:{ChartFormat.Pixel(Width)}px;height:{ChartFormat.Pixel(height)}px;clip-path:path('{clip}')",
        view,
        ChartFormat.Pixel(drawingWidth),
        ChartFormat.Pixel(drawingHeight),
        $"0 {ChartFormat.Pixel(top)} {ChartFormat.Pixel(drawingWidth)} {ChartFormat.Pixel(drawingHeight)}");

    private static string ScrollPath(double left, double top, double right, double bottom) =>
        $"M{ChartFormat.Pixel(left)} {ChartFormat.Pixel(top)}H{ChartFormat.Pixel(right)}V{ChartFormat.Pixel(bottom)}H{ChartFormat.Pixel(left)}Z";

    private string? PlaceClass(string? css, ScrollAnchor place)
    {
        if ((scrollFrame is null) || (place == ScrollAnchor.Start))
        {
            return css;
        }

        var name = place == ScrollAnchor.End ? "mussel-at-end" : "mussel-at-middle";
        return css is null ? name : css + " " + name;
    }

    private void TrackScroll()
    {
        if (scrollStarted || !Measured || (scrollFrame is null) || !(scrollLength > 0))
        {
            return;
        }

        scrollStarted = true;
        scrollStart = xAxis is CategoryAxis { InitialScrollPosition: ChartInitialScrollPosition.End } ? "end" : null;
    }

    private readonly record struct ScrollFrame(string Style, string View, string Width, string Height, string ViewBox);
}
