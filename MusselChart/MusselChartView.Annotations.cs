namespace MusselChart;

using System.Globalization;

using MusselChart.Internal;

public sealed partial class MusselChartView
{
    private const double AnnotationFontSize = 11;

    private const double AnnotationLabelGap = 4;

    private const double AnnotationLabelBaseline = 12;

    private const double FarAnnotationReach = 1e6;

    private const string DefaultAnnotationDash = "4 4";

    private readonly string annotationClipId = "mussel-" + Guid.NewGuid().ToString("N")[..12];

    private readonly List<(int Key, ChartAnnotation Item)> xAnnotations = [];

    private readonly List<AnnotationBand> yAnnotationBands = [];

    private readonly List<AnnotationLine> yAnnotationLines = [];

    private readonly List<AnnotationLabel> yAnnotationLabels = [];

    private readonly List<AnnotationBand> xAnnotationBands = [];

    private readonly List<AnnotationLine> xAnnotationLines = [];

    private readonly List<AnnotationLabel> xAnnotationLabels = [];

    private string xAnnotationTransform = string.Empty;

    private string? xAnnotationStyle;

    private string xAnnotationClipWidth = string.Empty;

    private string xAnnotationClipHeight = string.Empty;

    private bool HasXAnnotations => (xAnnotationBands.Count > 0) || (xAnnotationLines.Count > 0) || (xAnnotationLabels.Count > 0);

    private static (double Low, double High) ValueSpan(ChartAnnotation annotation) => annotation switch
    {
        ChartReferenceLine line => (line.Value, line.Value),
        ChartReferenceBand band => (Math.Min(band.Start, band.End), Math.Max(band.Start, band.End)),
        _ => (Double.NaN, Double.NaN)
    };

    private static void IncludeAnnotations(ValueAxisState axis, ref double minimum, ref double maximum)
    {
        foreach (var (_, annotation) in axis.Annotations)
        {
            var (low, high) = ValueSpan(annotation);
            if (Double.IsFinite(low) && Double.IsFinite(high))
            {
                axis.Include(low, ref minimum, ref maximum);
                axis.Include(high, ref minimum, ref maximum);
            }
        }
    }

    private static string? FormatDash(IReadOnlyList<double>? pattern)
    {
        if (pattern is null)
        {
            return DefaultAnnotationDash;
        }

        var builder = ChartStringBuilder.Rent();
        var total = 0d;
        foreach (var item in pattern)
        {
            var value = Double.IsFinite(item) && (item > 0) ? item : 0;
            total += value;
            if (builder.Length > 0)
            {
                builder.Append(' ');
            }

            builder.Append(ChartFormat.Pixel(value));
        }

        if (!(total > 0))
        {
            ChartStringBuilder.Return(builder);
            return null;
        }

        return ChartStringBuilder.ToStringAndReturn(builder);
    }

    private static void AddAnnotationLabel(List<AnnotationLabel> labels, int key, string x, string y, string anchor, string? text, string? color, string? style)
    {
        if (!String.IsNullOrEmpty(text))
        {
            labels.Add(new AnnotationLabel(key, x, y, anchor, text, color, style));
        }
    }

    private void PrepareAnnotations()
    {
        primary.Annotations.Clear();
        secondary.Annotations.Clear();
        xAnnotations.Clear();
        if (Annotations is null)
        {
            return;
        }

        for (var i = 0; i < Annotations.Count; i++)
        {
            var annotation = Annotations[i];
            if (annotation.Axis == ChartAnnotationAxis.X)
            {
                xAnnotations.Add((i, annotation));
            }
            else
            {
                (hasSecondaryAxis && (annotation.YAxis == ChartAxisTarget.Secondary) ? secondary : primary).Annotations.Add((i, annotation));
            }
        }
    }

    private void ArrangeAnnotations(in LabelBox plot, in LabelBox view, in PositionRange position)
    {
        yAnnotationBands.Clear();
        yAnnotationLines.Clear();
        yAnnotationLabels.Clear();
        xAnnotationBands.Clear();
        xAnnotationLines.Clear();
        xAnnotationLabels.Clear();
        if (primary.Shown)
        {
            ArrangeValueAnnotations(primary, view);
        }

        if (secondary.Shown)
        {
            ArrangeValueAnnotations(secondary, view);
        }

        ArrangePositionAnnotations(plot, position);
    }

    private void ArrangeValueAnnotations(ValueAxisState axis, in LabelBox view)
    {
        var scale = axis.Scale;
        var map = axis.Map;
        foreach (var (key, annotation) in axis.Annotations)
        {
            var (start, end) = ValueSpan(annotation);
            if (!Double.IsFinite(start) || !Double.IsFinite(end))
            {
                continue;
            }

            var low = axis.Coordinate(start);
            var high = axis.Coordinate(end);
            if (annotation is ChartReferenceLine line)
            {
                if ((low < scale.Minimum) || (low > scale.Maximum))
                {
                    continue;
                }

                var (x, y) = map.Map(0, low);
                var dash = FormatDash(line.DashPattern);
                if (map.Horizontal)
                {
                    var text = ChartFormat.Pixel(x);
                    yAnnotationLines.Add(new AnnotationLine(key, text, plotTopText, text, plotBottomText, dash, line.Color));
                    AddAnnotationLabel(yAnnotationLabels, key, ChartFormat.Pixel(x + AnnotationLabelGap), ChartFormat.Pixel(view.Top + AnnotationLabelBaseline), "start", line.Label, line.Color, null);
                }
                else
                {
                    var text = ChartFormat.Pixel(y);
                    yAnnotationLines.Add(new AnnotationLine(key, plotLeftText, text, plotRightText, text, dash, line.Color));
                    AddAnnotationLabel(yAnnotationLabels, key, ChartFormat.Pixel(view.Right), ChartFormat.Pixel(y - AnnotationLabelGap), "end", line.Label, line.Color, null);
                }

                continue;
            }

            var from = Math.Max(low, scale.Minimum);
            var to = Math.Min(high, scale.Maximum);
            if (!(to > from))
            {
                continue;
            }

            var size = (to - from) * map.ScaleV;
            if (map.Horizontal)
            {
                var left = map.Map(0, from).X;
                yAnnotationBands.Add(new AnnotationBand(key, $"M{ChartFormat.Pixel(left)},{plotTopText}h{ChartFormat.Pixel(size)}V{plotBottomText}H{ChartFormat.Pixel(left)}Z", annotation.Color));
                AddAnnotationLabel(yAnnotationLabels, key, ChartFormat.Pixel(left + AnnotationLabelGap), ChartFormat.Pixel(view.Top + AnnotationLabelBaseline), "start", Truncate(annotation.Label, size), annotation.Color, null);
            }
            else
            {
                var top = map.Map(0, to).Y;
                yAnnotationBands.Add(new AnnotationBand(key, $"M{plotLeftText},{ChartFormat.Pixel(top)}H{plotRightText}v{ChartFormat.Pixel(size)}H{plotLeftText}Z", annotation.Color));
                AddAnnotationLabel(yAnnotationLabels, key, ChartFormat.Pixel(view.Left + AnnotationLabelGap), ChartFormat.Pixel(top + AnnotationLabelBaseline), "start", Truncate(annotation.Label, view.Right - view.Left), annotation.Color, null);
            }
        }
    }

    private void ArrangePositionAnnotations(in LabelBox plot, in PositionRange position)
    {
        var map = primary.Map;
        var horizontal = map.Horizontal;
        var drawn = map.DrawnP;
        var positionOrigin = OriginOf(position.Start);
        var shift = xKind == ChartXKind.Time ? positionOrigin : 0;
        var far = Math.Max(FarAnnotationReach / positionScale.Value, MeasureReach(position.Start, position.End) * 2);
        foreach (var (key, annotation) in xAnnotations)
        {
            var (low, high) = PositionSpan(annotation);
            if (!Double.IsFinite(low) || !Double.IsFinite(high))
            {
                continue;
            }

            if (annotation is ChartReferenceLine line)
            {
                if ((low < position.Start) || (low > position.End))
                {
                    continue;
                }

                var text = FormatX(low - shift);
                var dash = FormatDash(line.DashPattern);
                if (horizontal)
                {
                    xAnnotationLines.Add(new AnnotationLine(key, plotLeftText, text, plotRightText, text, dash, line.Color));
                    AddAnnotationLabel(xAnnotationLabels, key, plotRightText, ChartFormat.Pixel(-AnnotationLabelGap), "end", line.Label, line.Color, $"translate:0px {text}px");
                }
                else
                {
                    xAnnotationLines.Add(new AnnotationLine(key, text, plotTopText, text, plotBottomText, dash, line.Color));
                    AddAnnotationLabel(xAnnotationLabels, key, ChartFormat.Pixel(AnnotationLabelGap), ChartFormat.Pixel(plot.Top + AnnotationLabelBaseline), "start", line.Label, line.Color, $"translate:{text}px 0px");
                }

                continue;
            }

            if (!(high > low) || !(high > position.Start) || !(low < position.End))
            {
                continue;
            }

            var start = FormatX(Math.Max(low, positionOrigin - far) - shift);
            var end = FormatX(Math.Min(high, positionOrigin + far) - shift);
            var visible = Math.Max(low, position.Start);
            var corner = FormatX(visible - shift);
            if (horizontal)
            {
                xAnnotationBands.Add(new AnnotationBand(key, $"M{plotLeftText},{start}V{end}H{plotRightText}V{start}Z", annotation.Color));
                AddAnnotationLabel(xAnnotationLabels, key, ChartFormat.Pixel(plot.Left + AnnotationLabelGap), ChartFormat.Pixel(AnnotationLabelBaseline), "start", Truncate(annotation.Label, plot.Right - plot.Left), annotation.Color, $"translate:0px {corner}px");
            }
            else
            {
                xAnnotationBands.Add(new AnnotationBand(key, $"M{start},{plotTopText}H{end}V{plotBottomText}H{start}Z", annotation.Color));
                AddAnnotationLabel(xAnnotationLabels, key, ChartFormat.Pixel(AnnotationLabelGap), ChartFormat.Pixel(plot.Top + AnnotationLabelBaseline), "start", Truncate(annotation.Label, (Math.Min(high, position.End) - visible) * map.ScaleP), annotation.Color, $"translate:{corner}px 0px");
            }
        }

        if (!HasXAnnotations)
        {
            xAnnotationTransform = string.Empty;
            xAnnotationStyle = null;
            return;
        }

        xAnnotationClipWidth = ChartFormat.Pixel(plot.Right - plot.Left);
        xAnnotationClipHeight = ChartFormat.Pixel(plot.Bottom - plot.Top);
        var origin = (horizontal ? map.OriginY : map.OriginX) + (shift * map.ScaleP);
        xAnnotationTransform = horizontal
            ? String.Create(CultureInfo.InvariantCulture, $"matrix(1 0 0 {drawn:G9} 0 {origin:0.###})")
            : String.Create(CultureInfo.InvariantCulture, $"matrix({drawn:G9} 0 0 1 {origin:0.###} 0)");
        xAnnotationStyle = horizontal
            ? String.Create(CultureInfo.InvariantCulture, $"--mussel-inverse-y:{1 / drawn:G9}")
            : String.Create(CultureInfo.InvariantCulture, $"--mussel-inverse-x:{1 / drawn:G9}");
    }

    private (double Low, double High) PositionSpan(ChartAnnotation annotation)
    {
        switch (annotation)
        {
            case ChartReferenceLine line:
                var x = PositionOf(line.Time, line.Value);
                return (x, x);
            case ChartReferenceBand band:
                var start = PositionOf(band.StartTime, band.Start);
                var end = PositionOf(band.EndTime, band.End);
                return (Math.Min(start, end), Math.Max(start, end));
            default:
                return (Double.NaN, Double.NaN);
        }
    }

    private double PositionOf(DateTime? time, double value) => xKind switch
    {
        ChartXKind.Time => time is { } moment ? ToSeconds(ChartTime.ToUtcTicks(moment, zone)) : Double.NaN,
        ChartXKind.Category when categories.Count == 0 => Double.NaN,
        _ => value
    };

    private static string? Truncate(string? text, double width) =>
        String.IsNullOrEmpty(text) ? null : ChartText.Truncate(text, AnnotationFontSize, width - (AnnotationLabelGap * 2));

    private readonly record struct AnnotationBand(int Key, string Path, string? Color);

    private readonly record struct AnnotationLine(int Key, string X1, string Y1, string X2, string Y2, string? Dash, string? Color);

    private readonly record struct AnnotationLabel(int Key, string X, string Y, string Anchor, string Text, string? Color, string? Style);
}
