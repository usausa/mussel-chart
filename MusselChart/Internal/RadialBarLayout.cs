namespace MusselChart.Internal;

using System.Globalization;

internal sealed record RadialBarLayoutOptions
{
    public double Minimum { get; init; }

    public double Maximum { get; init; } = 100;

    public double StartAngle { get; init; }

    public double SweepAngle { get; init; } = 360;

    public double InnerRadius { get; init; } = 0.4;

    public double? RingThickness { get; init; }

    public double RingSpacing { get; init; } = 4;

    public ChartCapStyle CapStyle { get; init; }

    public ChartRadialBarMode DisplayMode { get; init; }

    public ChartOverflowMode OverflowMode { get; init; }

    public int SegmentCount { get; init; } = 20;

    public double SegmentGap { get; init; } = 2;

    public bool BarGlow { get; init; }

    public bool ThresholdMarkers { get; init; }

    public IReadOnlyList<ChartThreshold>? LabeledThresholds { get; init; }

    public ChartCenterValueMode CenterValueMode { get; init; }

    public string? CenterText { get; init; }

    public string? CenterLabel { get; init; }

    public string? ValueFormat { get; init; }

    public Func<double, string>? ValueFormatter { get; init; }

    public IReadOnlyList<ChartValueMapping>? Mappings { get; init; }

    public IReadOnlyList<int> Selected { get; init; } = [];

    public CultureInfo Culture { get; init; } = CultureInfo.InvariantCulture;
}

internal sealed record RadialBarRow(int Slot, string? Label, double Ratio, double Percent, string? Color, string? PercentText, string? ValueText);

internal readonly record struct RadialBarLabel(string Text, double X, double Y);

internal sealed class RadialBarLayout
{
    private const double Padding = 8;

    private const double MaxThicknessRatio = 1d / 6;

    private const double MinExtent = 1e-6;

    private const double MinThickness = 1;

    private const double MinSegmentLength = 3;

    private const double GlowMarginRatio = 0.02;

    private const double GlowSigmaBase = 0.75;

    private const double GlowSigmaRatio = 0.08;

    private const double MarkerWidthRatio = 0.2;

    private const double MarkerWidthPower = 0.92;

    private const double MinMarkerWidth = 4;

    private const double MaxMarkerWidth = 12;

    private const double MinMarkerSpacing = 2;

    private const double MaxMarkerSpacing = 12;

    private const double LabelGap = 4;

    private const string PercentPattern = "P0";

    private readonly List<RadialBarLabel> labels = [];

    private readonly List<(string Text, double Fraction, double Width)> labelTexts = [];

    private readonly List<RadialBarRow> rows = [];

    private double valueTotal;

    private double startAngle;

    private double sweepAngle = 360;

    public const double LabelFontSize = 11;

    public IReadOnlyList<RadialBarRow> Rows => rows;

    public IReadOnlyList<RadialBarLabel> Labels => labels;

    public bool HasValues { get; private set; }

    public double CenterX { get; private set; }

    public double CenterY { get; private set; }

    public double OuterRadius { get; private set; }

    public double Thickness { get; private set; }

    public double Spacing { get; private set; }

    public double MarkerRadius { get; private set; }

    public double MarkerWidth { get; private set; }

    public ChartCenterText? Center { get; private set; }

    public double GlowSigma => GlowSigmaBase + (Thickness * GlowSigmaRatio);

    public double GetRingRadius(int slot) => OuterRadius - (Thickness / 2) - (slot * (Thickness + Spacing));

    public void Update(double width, double height, RadialBarLayoutOptions options, IReadOnlyList<ChartEntry> items)
    {
        Spacing = Math.Max(options.RingSpacing, 0);
        var sweep = options.SweepAngle > 0 ? Math.Min(options.SweepAngle, 360) : 360;
        startAngle = options.StartAngle;
        sweepAngle = sweep;
        var inner = Math.Clamp(options.InnerRadius, 0, 0.95);
        BuildRows(options, items);
        var plot = new Area(Padding, Padding, Math.Max(0, width - (Padding * 2)), Math.Max(0, height - (Padding * 2)));
        var margin = MeasureLabels(options, sweep);
        PlaceRings(new Area(plot.X + margin, plot.Y + margin, Math.Max(0, plot.Width - (margin * 2)), Math.Max(0, plot.Height - (margin * 2))), options, sweep, inner);
        PlaceLabels(sweep);
        PrepareCenter(options, plot);
    }

    public int FindRing(double x, double y)
    {
        if ((rows.Count == 0) || !(Thickness > 0))
        {
            return -1;
        }

        var dx = x - CenterX;
        var dy = y - CenterY;
        if ((sweepAngle < 360) && (ChartGeometry.Normalize(ChartGeometry.GetClockAngle(dx, dy) - startAngle) > sweepAngle))
        {
            return -1;
        }

        var distance = Math.Sqrt((dx * dx) + (dy * dy));
        var half = (Thickness + Spacing) / 2;
        foreach (var row in rows)
        {
            var radius = GetRingRadius(row.Slot);
            if ((radius > 0) && (Math.Abs(distance - radius) <= half))
            {
                return row.Slot;
            }
        }

        return -1;
    }

    public static int GetSegmentCount(double radius, double thickness, double sweepAngle, int segmentCount, double segmentGap)
    {
        var inner = Math.Max(0, radius - (thickness / 2));
        var length = Math.PI * 2 * inner * Math.Min(sweepAngle, 360) / 360;
        var limit = (int)Math.Floor(length / (segmentGap + MinSegmentLength));
        return Math.Max(1, Math.Min(segmentCount, limit));
    }

    private static double ResolveThickness(double radius, double innerRadius, double? ringThickness, double spacing, int count)
    {
        if (radius <= 0)
        {
            return 0;
        }

        if (ringThickness is { } thickness)
        {
            return thickness;
        }

        var limit = radius * MaxThicknessRatio;
        if (count == 0)
        {
            return limit;
        }

        var share = ((radius * (1 - innerRadius)) - (spacing * (count - 1))) / count;
        return Math.Max(MinThickness, Math.Min(limit, share));
    }

    private void BuildRows(RadialBarLayoutOptions options, IReadOnlyList<ChartEntry> items)
    {
        rows.Clear();
        valueTotal = 0;
        HasValues = false;
        var wrap = (options.OverflowMode == ChartOverflowMode.Wrap) && (options.DisplayMode != ChartRadialBarMode.Segmented);
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var maximum = (item.Maximum is { } limit) && Double.IsFinite(limit) ? limit : options.Maximum;
            var range = (maximum / 2) - (options.Minimum / 2);
            var valid = Double.IsFinite(item.Value) && (range > 0) && Double.IsFinite(range);
            if (valid)
            {
                valueTotal += item.Value;
                HasValues = true;
            }

            var raw = valid ? ((item.Value / 2) - (options.Minimum / 2)) / range : Double.NaN;
            var ratio = !valid ? 0 : wrap ? Math.Max(0, raw) : Math.Clamp(raw, 0, 1);
            var mapping = valid ? ValueMap.Find(options.Mappings, item.Value) : null;
            var percent = valid ? mapping?.Text ?? raw.ToString(PercentPattern, options.Culture) : null;
            var value = valid ? mapping?.Text ?? ChartFormat.Value(item.Value, options.ValueFormat, options.ValueFormatter, options.Culture) : null;
            rows.Add(new RadialBarRow(i, item.Label, ratio, valid ? raw * 100 : Double.NaN, item.Color, percent, value));
        }
    }

    private void PlaceRings(Area area, RadialBarLayoutOptions options, double sweep, double inner)
    {
        if (options.BarGlow)
        {
            var margin = Math.Min(area.Width, area.Height) * GlowMarginRatio;
            area = new Area(area.X + margin, area.Y + margin, Math.Max(0, area.Width - (margin * 2)), Math.Max(0, area.Height - (margin * 2)));
        }

        var count = rows.Count;
        var (left, top, right, bottom) = ChartGeometry.GetUnitBounds(options.StartAngle, sweep, inner);
        var radius = Math.Max(0, Math.Min(area.Width / Math.Max(right - left, MinExtent), area.Height / Math.Max(bottom - top, MinExtent)));
        var thickness = ResolveThickness(radius, inner, options.RingThickness, Spacing, count);
        if ((options.CapStyle == ChartCapStyle.Round) && (options.DisplayMode != ChartRadialBarMode.Segmented) && (sweep < 360))
        {
            radius = Math.Max(0, radius - (thickness / 2));
            thickness = ResolveThickness(radius, inner, options.RingThickness, Spacing, count);
        }

        CenterX = area.X + (area.Width / 2) - (radius * (left + right) / 2);
        CenterY = area.Y + (area.Height / 2) - (radius * (top + bottom) / 2);
        OuterRadius = radius;
        Thickness = thickness;
        MarkerRadius = 0;
        MarkerWidth = 0;
        if (!options.ThresholdMarkers || (count == 0) || !(thickness > 0))
        {
            return;
        }

        var width = Math.Clamp(MarkerWidthRatio * Math.Pow(thickness, MarkerWidthPower), MinMarkerWidth, MaxMarkerWidth);
        var gap = Math.Clamp(width / 2, MinMarkerSpacing, MaxMarkerSpacing);
        var ring = radius - width - gap;
        if (ring > 0)
        {
            OuterRadius = ring;
            Thickness = ResolveThickness(ring, inner, options.RingThickness, Spacing, count);
            MarkerRadius = radius - (width / 2);
            MarkerWidth = width;
        }
    }

    private double MeasureLabels(RadialBarLayoutOptions options, double sweep)
    {
        labelTexts.Clear();
        labels.Clear();
        if ((rows.Count == 0) || (options.LabeledThresholds is not { } thresholds))
        {
            return 0;
        }

        var longest = 0d;
        foreach (var threshold in thresholds)
        {
            if (threshold.Value is not (>= 0 and <= 100))
            {
                continue;
            }

            var text = threshold.Value.ToString("0.##", options.Culture) + "%";
            var width = ChartText.Measure(text, LabelFontSize);
            var fraction = threshold.Value / 100;
            labelTexts.Add((text, fraction, width));
            longest = Math.Max(longest, ReachOf(startAngle + (sweep * fraction), width) * 2);
        }

        return labelTexts.Count == 0 ? 0 : longest + LabelGap;
    }

    private void PlaceLabels(double sweep)
    {
        if (!(OuterRadius > 0) || !(Thickness > 0))
        {
            return;
        }

        var edge = (MarkerWidth > 0 ? MarkerRadius + (MarkerWidth / 2) : OuterRadius) + LabelGap;
        var height = ChartText.LineHeight(LabelFontSize);
        foreach (var (text, fraction, width) in labelTexts)
        {
            var angle = startAngle + (sweep * fraction);
            var (x, y) = ChartGeometry.GetPoint(CenterX, CenterY, edge + ReachOf(angle, width), angle);
            var covered = false;
            foreach (var label in labels)
            {
                covered = covered || ((Math.Abs(label.X - x) < (ChartText.Measure(label.Text, LabelFontSize) + width) / 2) && (Math.Abs(label.Y - y) < height));
            }

            if (!covered)
            {
                labels.Add(new RadialBarLabel(text, x, y));
            }
        }
    }

    private static double ReachOf(double angle, double width)
    {
        var (sine, cosine) = Math.SinCos(angle * Math.PI / 180);
        return ((Math.Abs(sine) * width) + (Math.Abs(cosine) * ChartText.LineHeight(LabelFontSize))) / 2;
    }

    private void PrepareCenter(RadialBarLayoutOptions options, Area plot)
    {
        Center = null;
        if (!HasValues)
        {
            return;
        }

        var edge = GetRingRadius(rows.Count - 1) - (Thickness / 2);
        var mode = options.CenterValueMode;
        for (var i = options.Selected.Count - 1; (mode is ChartCenterValueMode.Auto or ChartCenterValueMode.Selected) && (i >= 0); i--)
        {
            var row = rows[options.Selected[i]];
            if (row.PercentText is not { } selected)
            {
                continue;
            }

            Center = FitCenter(selected, row.Label, edge, plot);
            if (Center is not null)
            {
                return;
            }

            break;
        }

        if (options.CenterText is { } text)
        {
            Center = FitCenter(text, options.CenterLabel, edge, plot);
        }
        else if (mode == ChartCenterValueMode.Auto)
        {
            var first = rows[0];
            if (first.PercentText is { } percent)
            {
                Center = FitCenter(percent, options.CenterLabel ?? first.Label, edge, plot);
            }
        }
        else if ((mode == ChartCenterValueMode.Total) && Double.IsFinite(valueTotal))
        {
            Center = FitCenter(ChartFormat.Value(valueTotal, options.ValueFormat, options.ValueFormatter, options.Culture), options.CenterLabel, edge, plot);
        }
    }

    private ChartCenterText? FitCenter(string value, string? caption, double edge, Area plot) =>
        ChartCenterText.Fit(value, caption, edge, CenterX, CenterY, plot.X, plot.Y, plot.X + plot.Width, plot.Y + plot.Height);

    private readonly record struct Area(double X, double Y, double Width, double Height);
}
