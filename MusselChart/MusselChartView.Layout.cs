namespace MusselChart;

using System.Globalization;

using MusselChart.Internal;

public sealed partial class MusselChartView
{
    private const double LabelCharWidth = 6.6;

    private const double LabelGap = 6;

    private const double LabelFontSize = 11;

    private static readonly double LabelLineHeight = ChartText.LineHeight(LabelFontSize);

    private const double PlotPadding = 8;

    private const double LiveRadius = 10;

    private const double XLabelHeight = 20;

    private const double HorizontalEndMargin = 12;

    private const int SpacingSamples = 64;

    private const int MaxStackAllocatedSlots = 32;

    private const CompareOptions LegendNameOptions = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace | CompareOptions.NumericOrdering;

    private static readonly List<string> NoLegendValues = [];

    private static readonly (ChartLegendValues Value, ChartLegendSortKey Key, string Text)[] LegendValueHeaders =
    [
        (ChartLegendValues.Last, ChartLegendSortKey.Last, "Last *"),
        (ChartLegendValues.First, ChartLegendSortKey.First, "First *"),
        (ChartLegendValues.Min, ChartLegendSortKey.Min, "Min"),
        (ChartLegendValues.Max, ChartLegendSortKey.Max, "Max"),
        (ChartLegendValues.Mean, ChartLegendSortKey.Mean, "Mean"),
        (ChartLegendValues.Total, ChartLegendSortKey.Total, "Total"),
        (ChartLegendValues.Count, ChartLegendSortKey.Count, "Count"),
        (ChartLegendValues.Range, ChartLegendSortKey.Range, "Range"),
        (ChartLegendValues.Difference, ChartLegendSortKey.Difference, "Difference")
    ];

    private static readonly DateTime SampleTime = new(2000, 10, 20, 20, 0, 0, DateTimeKind.Unspecified);

    private const int MaxWindowShifts = 3;

    private const double MinimumBarLength = 1;

    private const double SegmentGap = 2;

    private const double MarkerOutline = 1;

    private const double MarkerClipMargin = 2;

    private const double MarkerSpacing = 2;

    private const double MarkerSpacingBase = 3;

    private const double CategoryLabelSpacing = 8;

    private const double MaxLabelWidthRatio = 1d / 3;

    private const double MaxLabelHeightRatio = 1d / 3;

    private const double HorizontalThresholdLabelX = 4;

    private const double HorizontalThresholdLabelY = 16;

    private const double TickLength = 4;

    private const double MaxOriginDistance = 1e5;

    private const double MaxPositionDistance = 1e6;

    private const double MinFarDistance = 1e6;

    private const double FarDistance = 3e6;

    private const double MaxFarDistance = 8e6;

    private const int MaxScalePasses = 3;

    private const string SecondaryName = "secondary";

    private const string AreaFadeTail = "0";

    private const string BarFadeTail = "0.4";

    private const string DashedMarkerPath = "M0 3h6v2h-6zM8 3h6v2h-6z";

    private static readonly bool[] NoLegendSections = [];

    private static readonly bool[] PrimaryLegendSections = [false];

    private static readonly bool[] SecondaryLegendSections = [true];

    private static readonly bool[] BothLegendSections = [false, true];

    private readonly ValueAxisState primary = new(null);

    private readonly ValueAxisState secondary = new(SecondaryName);

    private readonly List<AxisLabel> yLabels = [];

    private readonly List<AxisLabel> xLabels = [];

    private readonly List<AxisLabel> secondaryLabels = [];

    private readonly List<string> yGridLines = [];

    private readonly List<string> xGridLines = [];

    private readonly List<string> yMinorGridLines = [];

    private readonly List<string> xMinorGridLines = [];

    private readonly List<TickMark> tickMarks = [];

    private readonly List<SeriesMarker> bubbleOrder = [];

    private readonly List<PlotGroup> plotGroups = [];

    private readonly List<ThresholdLine> thresholdLines = [];

    private readonly List<ThresholdBand> thresholdBands = [];

    private readonly List<LivePoint> livePoints = [];

    private readonly List<LegendRow> legendRows = [];

    private readonly List<LegendColumn> legendColumns = [];

    private readonly List<SeriesView> seriesViews = [];

    private readonly List<double> ticks = [];

    private readonly List<TimeTick> zoneTicks = [];

    private readonly List<long> offsetChanges = [];

    private readonly List<SeriesState> visibleStates = [];

    private readonly List<string> categoryTexts = [];

    private readonly List<ChartThreshold> sortedThresholds = [];

    private readonly List<double> toneValues = [];

    private readonly List<double> toneLimits = [];

    private readonly List<string> toneColors = [];

    private readonly List<LegendColumn> legendValueColumns = [];

    private readonly Dictionary<(string Group, ChartAxisTarget Axis), int> barGroups = [];

    private readonly List<(double Fraction, string Text)> positionTicks = [];

    private readonly List<LabelExtent> labelExtents = [];

    private readonly List<int> selectedLabels = [];

    private bool[] legendSections = NoLegendSections;

    private string baseText = "0";

    private string clipX = string.Empty;

    private string clipY = string.Empty;

    private string clipWidth = string.Empty;

    private string clipHeight = string.Empty;

    private string plotLeftText = string.Empty;

    private string plotRightText = string.Empty;

    private string plotTopText = string.Empty;

    private string plotBottomText = string.Empty;

    private string yLabelX = string.Empty;

    private string xLabelY = string.Empty;

    private string xLabelAnchor = "middle";

    private string? xLabelBaseline;

    private LabelTurn labelTurn;

    private string secondaryLabelX = string.Empty;

    private string secondaryLabelY = string.Empty;

    private string timeFormat = string.Empty;

    private string emptyText = string.Empty;

    private string xKindText = string.Empty;

    private string? categoriesText;

    private bool legendVisible;

    private bool legendSorted;

    private bool hasSecondaryAxis;

    private double bubbleExtent;

    private double largestBubble;

    private double smallestBubble;

    private LabelBox plotBox;

    private PositionRange drawnPosition;

    private double barColumn;

    private static bool IsBarKind(ChartSeriesKind kind) => kind is ChartSeriesKind.Bar or ChartSeriesKind.RangeBar;

    private static bool IsRangeKind(ChartSeriesKind kind) => kind is ChartSeriesKind.RangeBar or ChartSeriesKind.RangeArea;

    private static bool IsLineKind(ChartSeriesKind kind) => kind is ChartSeriesKind.Line or ChartSeriesKind.Area or ChartSeriesKind.RangeArea;

    private static bool IsMarkerKind(ChartSeriesKind kind) => kind is ChartSeriesKind.Scatter or ChartSeriesKind.Bubble;

    private void Arrange()
    {
        yLabels.Clear();
        xLabels.Clear();
        secondaryLabels.Clear();
        yGridLines.Clear();
        xGridLines.Clear();
        yMinorGridLines.Clear();
        xMinorGridLines.Clear();
        tickMarks.Clear();
        thresholdLines.Clear();
        thresholdBands.Clear();
        livePoints.Clear();
        legendRows.Clear();
        legendColumns.Clear();
        seriesViews.Clear();
        plotGroups.Clear();
        axisTitles.Clear();

        var palette = Palette ?? ChartPalettes.DefaultLight;
        var visible = visibleStates;
        visible.Clear();
        primary.Visible.Clear();
        secondary.Visible.Clear();
        var hasData = false;
        var live = false;
        var markerMargin = 0d;
        for (var i = 0; i < seriesList.Count; i++)
        {
            var series = seriesList[i];
            var state = states[series];
            state.Color = series.Color ?? ChartColor.At(palette, i);
            if (!state.Visible)
            {
                continue;
            }

            var options = series.Options;
            state.ApplyOptions(options);
            visible.Add(state);
            AxisOf(series).Visible.Add(state);
            hasData = hasData || state.Points.Exists(static x => Double.IsFinite(x.Value));
            live = live || options.Live;
            if (series.Kind == ChartSeriesKind.Scatter)
            {
                markerMargin = Math.Max(markerMargin, (options.Thickness / 2) + MarkerOutline);
            }
        }

        var horizontal = Orientation == ChartOrientation.Horizontal;
        var positionLabelsVisible = (xAxis?.IsVisible ?? true) && (xAxis?.LabelsVisible ?? true);
        secondary.Shown = secondary.Visible.Count > 0;
        primary.Shown = !secondary.Shown || (primary.Visible.Count > 0);
        TrackValueZoom(hasData);
        var titles = horizontal
            ? new TitleAxes(TitleOf(xAxis, true), null, TitleOf(yAxis, primary.Shown), TitleOf(secondaryAxis, secondary.Shown))
            : new TitleAxes(TitleOf(yAxis, primary.Shown), TitleOf(secondaryAxis, secondary.Shown), TitleOf(xAxis, true), null);
        var rowSpace = IsRowTitle(titles.Left) || IsRowTitle(titles.Right) ? TitleSpace : 0;
        var leftSpace = IsRotatedTitle(titles.Left) ? TitleSpace : 0;
        var rightSpace = IsRotatedTitle(titles.Right) ? TitleSpace : 0;
        var bottomSpace = titles.Bottom is null ? 0 : TitleSpace;
        var topSpace = titles.Top is null ? 0 : TitleSpace;

        SizeBubbles(visible);
        var window = ResolveWindow(visible, hasData);
        primary.Percent = IsPercentAxis(primary.Visible);
        secondary.Percent = IsPercentAxis(secondary.Visible);

        double plotTop;
        double plotBottom;
        double plotLeft;
        double plotRight;
        double length;
        bool scrolls;
        PositionRange position;
        var categoryLength = MeasureCategories();
        labelTurn = default;
        if (horizontal)
        {
            plotTop = rowSpace + topSpace + (secondary.LabelsVisible ? XLabelHeight : PlotPadding);
            plotBottom = Height - bottomSpace - (primary.LabelsVisible ? XLabelHeight : PlotPadding);
            length = Math.Max(plotBottom - plotTop, 1);
            scrolls = categoryLength > length;
            length = Math.Max(length, categoryLength);
            window = ShiftWindow(window, length);
            position = ResolvePosition(visible, window, length);
            CollectPositionTicks(position, length, true);
            var labelWidth = positionLabelsVisible ? MeasurePositionLabels() : 0;
            plotLeft = PlotPadding + leftSpace + labelWidth;
            plotRight = Math.Max(Width - PlotPadding - (live ? LiveRadius : HorizontalEndMargin), plotLeft + 1);
            ResolveValueScales(window, plotRight - plotLeft, TickGenerator.HorizontalLabelSpacing);
        }
        else
        {
            plotTop = PlotPadding + rowSpace;
            plotBottom = Height - bottomSpace - (positionLabelsVisible ? MeasureLabelHeight() : PlotPadding);
            var right = Width - PlotPadding - rightSpace - (live ? LiveRadius : 0);
            (plotLeft, plotRight) = PlaceValueLabels(window, plotBottom - plotTop, PlotPadding + leftSpace, right);
            var shifted = window;
            for (var i = 0; i < MaxWindowShifts; i++)
            {
                var next = ShiftWindow(window, plotRight - plotLeft);
                if (next == shifted)
                {
                    break;
                }

                shifted = next;
                (plotLeft, plotRight) = PlaceValueLabels(shifted, plotBottom - plotTop, PlotPadding + leftSpace, right);
            }

            window = shifted;
            scrolls = categoryLength > plotRight - plotLeft;
            if (scrolls)
            {
                plotBottom -= ScrollBarSpace;
                (plotLeft, plotRight) = PlaceValueLabels(window, plotBottom - plotTop, PlotPadding + leftSpace, right);
            }

            length = Math.Max(plotRight - plotLeft, categoryLength);
            position = ResolvePosition(visible, window, length);
            labelTurn = labelTurn with { Before = plotLeft, After = Width - plotRight };
            CollectPositionTicks(position, length, false);
        }

        var view = new LabelBox(plotLeft, plotTop, plotRight, plotBottom);
        if (scrolls)
        {
            (plotRight, plotBottom) = horizontal ? (plotRight, plotTop + length) : (plotLeft + length, plotBottom);
        }

        DropLeftPoints(visible, position.Start);
        var plotWidth = plotRight - plotLeft;
        var plotHeight = Math.Max(plotBottom - plotTop, 1);
        var positionLength = horizontal ? plotHeight : plotWidth;
        var valueLength = horizontal ? plotWidth : plotHeight;
        var scaleP = positionLength / (position.End - position.Start);
        drawnLength = positionLength;
        drawnScale = scaleP;
        var offsetP = (horizontal ? plotTop : plotLeft) - (position.Start * scaleP);
        MapValueAxis(primary, horizontal, scaleP, offsetP, valueLength, horizontal ? plotLeft : plotBottom, valueBase, valueScale.Value);
        if (hasSecondaryAxis)
        {
            MapValueAxis(secondary, horizontal, scaleP, offsetP, valueLength, horizontal ? plotLeft : plotBottom, secondaryValueBase, secondaryValueScale.Value);
        }

        ArrangeTones(position);
        foreach (var state in visible)
        {
            if (ArrangePointMarks(state, scaleP, position))
            {
                markerMargin = Math.Max(markerMargin, state.MarkerExtent);
            }
        }

        var clipMargin = Math.Max(markerMargin, MarkerClipMargin);
        plotLeftText = ChartFormat.Pixel(plotLeft);
        plotRightText = ChartFormat.Pixel(plotRight);
        plotTopText = ChartFormat.Pixel(plotTop);
        plotBottomText = ChartFormat.Pixel(plotBottom);
        clipX = ChartFormat.Pixel(plotLeft - markerMargin);
        clipY = ChartFormat.Pixel(plotTop - clipMargin);
        clipWidth = ChartFormat.Pixel(plotWidth + markerMargin + (live ? LiveRadius : markerMargin));
        clipHeight = ChartFormat.Pixel(plotHeight + (clipMargin * 2));
        yLabelX = ChartFormat.Pixel(plotLeft - LabelGap);
        xLabelY = ChartFormat.Pixel(labelTurn.Angle.Equals(0d) ? Height - 6 - bottomSpace - (scrolls && !horizontal ? ScrollBarSpace : 0) : plotBottom + LabelGap + (labelTurn.Thickness / 2));
        xLabelAnchor = labelTurn.Angle > 0 ? "start" : labelTurn.Angle < 0 ? "end" : "middle";
        xLabelBaseline = labelTurn.Angle.Equals(0d) ? null : "middle";
        secondaryLabelX = ChartFormat.Pixel(view.Right + (live ? LiveRadius : 0) + LabelGap);
        secondaryLabelY = ChartFormat.Pixel(plotTop - LabelGap);
        emptyText = hasData ? string.Empty : EmptyText ?? string.Empty;
        PlaceAxisTitles(titles, horizontal, view, rowSpace);

        var box = new LabelBox(plotLeft, plotTop, plotRight, plotBottom);
        plotBox = box;
        drawnPosition = position;
        PrepareSelection();
        ArrangeValueAxes(view);
        ArrangePositionAxis(horizontal, plotLeft, plotTop, plotWidth, plotHeight, positionLabelsVisible);
        ArrangePan(box, positionLabelsVisible);
        ArrangeThresholds(box, view);
        ArrangeAnnotations(box, view, position);
        scrollFrame = null;
        if (scrolls)
        {
            var clip = new LabelBox(plotLeft - markerMargin, plotTop - clipMargin, view.Right + (live ? LiveRadius : markerMargin), view.Bottom + clipMargin);
            ArrangeScroll(view, box, clip, bottomSpace, positionLabelsVisible);
        }

        ArrangeBars(visible, position, scaleP);
        var edge = Math.Max(Math.Max(markerMargin, MarkerClipMargin), live ? LiveRadius : 0);
        foreach (var state in visible)
        {
            var reach = IsBarKind(state.Series.Kind) ? (edge / scaleP) + (barColumn / 2) : (edge + Math.Max(state.MarkerExtent, state.Series.Options.Thickness / 2)) / scaleP;
            state.Frame(position.Start - reach, position.End + reach);
        }

        ArrangeFades(position);

        foreach (var state in visible)
        {
            var series = state.Series;
            var options = series.Options;
            var kind = series.Kind;
            var axis = AxisOf(series);
            var map = axis.Map;
            var scale = axis.Scale;
            var stacked = IsBarKind(kind) && (series.StackKey is not null);
            if (state.DashText is not null)
            {
                state.PlaceDashes(map.DrawnP, map.DrawnV, new DashFrame(new DashShape(state.Generation, downsampleShift, options.Interpolation, state.ConnectsNulls, state.LongestGap), map.ScaleP, map.ScaleV));
            }

            seriesViews.Add(new SeriesView(
                state,
                kind,
                stacked ? SegmentGap / map.ScaleV : 0,
                stacked ? stacks.GetValueOrDefault((kind, series.StackKey!, series.YAxis)) : null,
                IsMarkerKind(kind) ? CreateMarkers(state, options, axis, position) : null,
                map.ValueBase,
                map.ValueScale,
                scale.Minimum,
                scale.Maximum,
                axis.Name,
                axis.MarkerTransform,
                axis.Log)
            {
                Class = SeriesClassOf(state, kind),
                Picking = picked.Count > 0,
                PickedKey = (picked.Count == 1) && ReferenceEquals(state, picked[0].State) ? picked[0].Sequence : -1,
                PickedX = picked.Count == 1 ? picked[0].X : Double.NaN,
                Picks = picked.Count > 1 ? picks : null,
                MinimumLength = MinimumBarLength / map.ScaleV
            });

            if (options.Live && !IsBarKind(kind) && !IsMarkerKind(kind))
            {
                var last = state.Points.FindLast(static x => Double.IsFinite(x.Value));
                var top = axis.Coordinate(last.Top);
                if ((last.Sequence > 0) && (last.X >= position.Start) && (last.X <= position.End) && (top >= scale.Minimum) && (top <= scale.Maximum))
                {
                    var (x, y) = map.Map(last.X, top);
                    livePoints.Add(new LivePoint(ChartFormat.Pixel(x), ChartFormat.Pixel(y), state.ColorOf(last.Top)));
                }
            }
        }

        GroupPlots();
        ArrangeSelectionMarks(position);
        ArrangeDataLabels(position, box);
        ArrangeTracking(visible, position);
        ArrangeSummary(position);
        ArrangeLegend(position);
    }

    private void ArrangeTones(in PositionRange position)
    {
        for (var i = 0; i < seriesList.Count; i++)
        {
            var state = states[seriesList[i]];
            var options = state.Series.Options;
            if (options.Thresholds is not { Count: > 0 } thresholds)
            {
                state.ApplyColor();
                continue;
            }

            state.Shares = state.Visible && (stackMode == ChartStackMode.Percent) && (state.Series.StackKey is not null);
            CollectTones(state, thresholds);
            if (options.ColorBy == ChartColorBy.Last)
            {
                var last = state.FindLast(position.Start, position.End);
                var index = toneValues.Count;
                while ((index > 0) && !(last >= toneValues[index - 1]))
                {
                    index--;
                }

                var color = Double.IsFinite(last) ? toneColors[index] : state.Color;
                toneValues.Clear();
                toneLimits.Clear();
                toneColors.Clear();
                toneColors.Add(color);
            }

            var tones = (state.Tones is { } current) && current.Matches(toneValues, toneLimits, toneColors) ? current : new SeriesTones([.. toneValues], [.. toneLimits], [.. toneColors]);
            tipOutdated = tipOutdated || !ReferenceEquals(tones, state.Tones);
            state.ApplyColor(tones, options.ColorBy == ChartColorBy.Last ? tones[0] : state.Color);
            if ((tones.Count > 1) && state.Visible && IsLineKind(state.Series.Kind))
            {
                var axis = AxisOf(state.Series);
                var span = axis.Scale.Maximum - axis.Scale.Minimum;
                state.ApplyGradient($"{clipId}-{i}", (axis.Scale.Minimum - span - ValueBaseOf(state)) * ValueScaleOf(state), (axis.Scale.Maximum + span - ValueBaseOf(state)) * ValueScaleOf(state));
            }
        }
    }

    private void ArrangeFades(in PositionRange position)
    {
        for (var i = 0; i < seriesList.Count; i++)
        {
            ArrangeFade(states[seriesList[i]], i, position);
        }
    }

    private void ArrangeFade(SeriesState state, int index, in PositionRange position)
    {
        if (!state.Visible || state.IsSplit || (state.Series.Kind is not (ChartSeriesKind.Area or ChartSeriesKind.Bar)) || ((state.Series.Options.FillMode ?? FillMode) != ChartFillMode.Gradient))
        {
            return;
        }

        var axis = AxisOf(state.Series);
        var scale = axis.Scale;
        var origin = Math.Clamp(axis.Log ? scale.Minimum : 0, scale.Minimum, scale.Maximum);
        var (minimum, maximum) = state.MeasureFillRange(position.Start, position.End);
        if (minimum > maximum)
        {
            return;
        }

        var low = Math.Max(Math.Min(axis.Coordinate(minimum), origin), scale.Minimum);
        var high = Math.Min(Math.Max(axis.Coordinate(maximum), origin), scale.Maximum);
        if (!(high > low))
        {
            return;
        }

        var valueOrigin = ValueBaseOf(state);
        var factor = ValueScaleOf(state);
        state.ApplyFade($"{clipId}-{index}", (low - valueOrigin) * factor, (origin - valueOrigin) * factor, (high - valueOrigin) * factor, state.Series.Kind == ChartSeriesKind.Bar ? BarFadeTail : AreaFadeTail);
    }

    private void CollectTones(SeriesState state, IReadOnlyList<ChartThreshold> thresholds)
    {
        var axis = AxisOf(state.Series);
        var origin = ValueBaseOf(state);
        var scale = ValueScaleOf(state);
        ChartFormat.SortThresholds(thresholds, sortedThresholds);
        toneValues.Clear();
        toneLimits.Clear();
        toneColors.Clear();
        toneColors.Add(state.Color);
        foreach (var threshold in sortedThresholds)
        {
            var color = ChartColor.Threshold(threshold, state.Color);
            if (Double.IsNegativeInfinity(threshold.Value))
            {
                toneColors[^1] = color;
                continue;
            }

            toneValues.Add(threshold.Value);
            toneLimits.Add((axis.Coordinate(threshold.Value) - origin) * scale);
            toneColors.Add(color);
        }
    }

    private ValueAxisState AxisOf(ChartSeries series) => series.YAxis == ChartAxisTarget.Secondary ? secondary : primary;

    private void MapValueAxis(ValueAxisState axis, bool horizontal, double scaleP, double offsetP, double valueLength, double valueStart, double origin, double valueFactor)
    {
        var scale = axis.Scale;
        var scaleV = valueLength / (scale.Maximum - scale.Minimum);
        axis.Map = horizontal
            ? new PlotMap(true, scaleP, offsetP, scaleV, valueStart - (scale.Minimum * scaleV), positionOrigin, origin, positionScale.Value, valueFactor)
            : new PlotMap(false, scaleP, offsetP, scaleV, valueStart + (scale.Minimum * scaleV), positionOrigin, origin, positionScale.Value, valueFactor);
        axis.Transform = axis.Map.Matrix;
        axis.MarkerTransform = axis.Map.Translation;
    }

    private bool Refit()
    {
        var changed = FitValueAxis(primary, valueScale, hasValueBase ? valueBase : null);
        changed = (hasSecondaryAxis && FitValueAxis(secondary, secondaryValueScale, hasSecondaryValueBase ? secondaryValueBase : null)) || changed;
        changed = ((xKind != ChartXKind.Category) && positionScale.Fit(drawnScale, MeasureReach(drawnPosition.Start, drawnPosition.End))) || changed;
        rebuildRequired = rebuildRequired || changed;
        return changed;
    }

    private static bool FitValueAxis(ValueAxisState axis, WrittenScale scale, double? origin)
    {
        var reframed = axis.Reframe(origin);
        return scale.Fit(axis.Map.ScaleV, axis.MeasureReach(axis.ResolveOrigin(origin ?? 0))) || reframed;
    }

    private double MeasureReach(double start, double end) => Math.Max(Math.Abs(start - positionOrigin), Math.Abs(end - positionOrigin));

    private void GroupPlots()
    {
        ValueAxisState? current = null;
        var start = 0;
        for (var i = 0; i < seriesViews.Count; i++)
        {
            var view = seriesViews[i];
            if (view.Markers is not null)
            {
                continue;
            }

            var axis = AxisOf(view.State.Series);
            if (ReferenceEquals(axis, current))
            {
                continue;
            }

            if (current is not null)
            {
                plotGroups.Add(CreatePlotGroup(current, start, i));
            }

            current = axis;
            start = i;
        }

        if (current is not null)
        {
            plotGroups.Add(CreatePlotGroup(current, start, seriesViews.Count));
        }

        if (!plotGroups.Exists(static x => x.Axis is null))
        {
            plotGroups.Insert(0, new PlotGroup(primary.Transform, null, 0, 0, null));
        }

        if (secondary.Shown && !plotGroups.Exists(static x => x.Axis is not null))
        {
            plotGroups.Add(new PlotGroup(secondary.Transform, secondary.Name, 0, 0, null));
        }
    }

    private PlotGroup CreatePlotGroup(ValueAxisState axis, int start, int end)
    {
        for (var i = start; i < end; i++)
        {
            if (seriesViews[i].State.ScalesMarkers)
            {
                return new PlotGroup(axis.Transform, axis.Name, start, end, axis.Map.InverseScale);
            }
        }

        return new PlotGroup(axis.Transform, axis.Name, start, end, null);
    }

    private void SizeBubbles(List<SeriesState> visible)
    {
        smallestBubble = Double.PositiveInfinity;
        largestBubble = Double.NegativeInfinity;
        bubbleExtent = 0;
        primary.BubbleExtent = 0;
        secondary.BubbleExtent = 0;
        foreach (var state in visible)
        {
            if (state.Series.Kind != ChartSeriesKind.Bubble)
            {
                continue;
            }

            foreach (var marker in state.Markers)
            {
                smallestBubble = Math.Min(smallestBubble, marker.Size);
                largestBubble = Math.Max(largestBubble, marker.Size);
            }
        }

        foreach (var state in visible)
        {
            if (state.Series.Kind != ChartSeriesKind.Bubble)
            {
                continue;
            }

            var options = state.Series.Options;
            var axis = AxisOf(state.Series);
            foreach (var marker in state.Markers)
            {
                var extent = (GetBubbleSize(marker.Size, options) / 2) + MarkerOutline;
                bubbleExtent = Math.Max(bubbleExtent, extent);
                axis.BubbleExtent = Math.Max(axis.BubbleExtent, extent);
            }
        }
    }

    private double GetBubbleSize(double value, SeriesOptions options)
    {
        var minimum = options.MinSize;
        var maximum = Math.Max(options.MaxSize, minimum);
        double ratio;
        if (options.SizeIncludesZero)
        {
            ratio = (largestBubble > 0) && (value > 0) ? Math.Min(value / largestBubble, 1) : 0;
        }
        else
        {
            var range = largestBubble - smallestBubble;
            ratio = range > 0 ? Math.Clamp((value - smallestBubble) / range, 0, 1) : 0;
        }

        return Math.Sqrt((minimum * minimum) + (((maximum * maximum) - (minimum * minimum)) * ratio));
    }

    private PositionWindow ResolveWindow(List<SeriesState> visible, bool hasData)
    {
        if (xKind == ChartXKind.Number)
        {
            var axis = xAxis as NumericAxisBase;
            var (low, high) = ChartRange.FixedEnds(axis?.Minimum, axis?.Maximum);
            return new PositionWindow(low ?? Double.NegativeInfinity, high ?? Double.PositiveInfinity);
        }

        if (xKind != ChartXKind.Time)
        {
            return new PositionWindow(Double.NegativeInfinity, Double.PositiveInfinity);
        }

        var ends = FixedTimeEnds();
        long? earliest = null;
        long? latest = null;
        if (hasData && (((ends.Size is null) && (ends.Start is null)) || (ends.End is null)))
        {
            foreach (var state in visible)
            {
                if (state.Ascending)
                {
                    var (first, last) = state.FindFinite();
                    if (first >= 0)
                    {
                        earliest = Math.Min(earliest ?? Int64.MaxValue, state.Points[first].Ticks);
                        latest = Math.Max(latest ?? Int64.MinValue, state.Points[last].Ticks);
                    }

                    continue;
                }

                foreach (var point in state.Points)
                {
                    if (Double.IsFinite(point.Value))
                    {
                        earliest = earliest is null ? point.Ticks : Math.Min(earliest.Value, point.Ticks);
                        latest = latest is null ? point.Ticks : Math.Max(latest.Value, point.Ticks);
                    }
                }
            }
        }

        return ResolveTimeWindow(ends, earliest, latest, (long)(MeasureBarSpacing(visible) * TimeSpan.TicksPerSecond / 2));
    }

    private (long? Start, long? End, TimeSpan? Size) FixedTimeEnds()
    {
        var axis = xAxis as DateTimeAxis;
        var size = axis?.WindowSize;
        var (start, end) = ChartTime.FixedEnds(size is null ? axis?.Minimum : null, axis?.Maximum, zone);
        return (start, end, size);
    }

    private PositionWindow ResolveTimeWindow(in (long? Start, long? End, TimeSpan? Size) ends, long? earliest, long? latest, long half)
    {
        var (fixedStart, fixedEnd, size) = ends;
        var end = fixedEnd ?? (latest + half) ?? DateTime.UtcNow.Ticks;
        var start = size is { } window ? end - window.Ticks : fixedStart ?? (earliest - half) ?? (end - TimeSpan.TicksPerMinute);
        if (end <= start)
        {
            if (fixedEnd is not null)
            {
                start = end - TimeSpan.TicksPerSecond;
            }
            else if (fixedStart is not null)
            {
                end = start + TimeSpan.TicksPerSecond;
            }
            else
            {
                start -= TimeSpan.TicksPerSecond;
                end += TimeSpan.TicksPerSecond;
            }
        }

        var from = Math.Max(start, 0);
        var to = Math.Min(end, DateTime.MaxValue.Ticks);
        if ((to <= from) && (end > start))
        {
            (from, to) = from == 0 ? (0, TimeSpan.TicksPerSecond) : (DateTime.MaxValue.Ticks - TimeSpan.TicksPerSecond, DateTime.MaxValue.Ticks);
        }

        return new PositionWindow(ToSeconds(from), ToSeconds(to), (size is null) && (fixedStart is null), fixedEnd is null, size is not null);
    }

    private static double MeasureBarSpacing(List<SeriesState> visible)
    {
        var spacing = 0d;
        foreach (var state in visible)
        {
            if (IsBarKind(state.Series.Kind))
            {
                spacing = Math.Max(spacing, MeasureSpacing(state));
            }
        }

        return spacing;
    }

    private double ToSeconds(long value) => (value - baseTicks) / (double)TimeSpan.TicksPerSecond;

    private long ToTicks(double seconds) => baseTicks + (long)Math.Round(seconds * TimeSpan.TicksPerSecond);

    private PositionRange ResolvePosition(List<SeriesState> visible, in PositionWindow window, double length)
    {
        switch (xKind)
        {
            case ChartXKind.Category:
                var count = Math.Max(categories.Count, 1);
                return (xAxis is CategoryAxis { LabelPlacement: ChartLabelPlacement.OnTicks }) && (count > 1)
                    ? new PositionRange(0, count - 1, default)
                    : new PositionRange(-0.5, count - 0.5, default);
            case ChartXKind.Number:
                return ResolveNumberPosition(visible, length);
            default:
                var (start, end) = PadTimeWindow(window, length);
                return new PositionRange(start, end, default);
        }
    }

    private PositionWindow ShiftWindow(in PositionWindow window, double length)
    {
        if (!window.KeepsLength || !window.PadsEnd || !(length > bubbleExtent * 2))
        {
            return window;
        }

        var shift = bubbleExtent * (window.End - window.Start) / length;
        return window with { Start = window.Start + shift, End = window.End + shift };
    }

    private (double Start, double End) PadTimeWindow(in PositionWindow window, double length)
    {
        if (window.KeepsLength)
        {
            return (window.Start, window.End);
        }

        var (start, end) = ChartRange.Pad(window.Start, window.End, bubbleExtent, length);
        return (window.PadsStart ? start : window.Start, window.PadsEnd ? end : window.End);
    }

    private PositionRange ResolveNumberPosition(List<SeriesState> visible, double length)
    {
        var minimum = Double.PositiveInfinity;
        var maximum = Double.NegativeInfinity;
        foreach (var state in visible)
        {
            if (state.Ascending)
            {
                var (first, last) = state.FindFinite();
                if (first >= 0)
                {
                    minimum = Math.Min(minimum, state.Points[first].X);
                    maximum = Math.Max(maximum, state.Points[last].X);
                }

                continue;
            }

            foreach (var point in state.Points)
            {
                if (Double.IsFinite(point.Value))
                {
                    minimum = Math.Min(minimum, point.X);
                    maximum = Math.Max(maximum, point.X);
                }
            }
        }

        var gap = MeasureBarSpacing(visible);
        if (gap > 0)
        {
            minimum -= gap / 2;
            maximum += gap / 2;
        }

        (minimum, maximum) = ChartRange.Pad(minimum, maximum, bubbleExtent, length);
        var scale = ResolveNumberScale(minimum, maximum, length);
        return new PositionRange(scale.Minimum, scale.Maximum, scale);
    }

    private AxisScale ResolveNumberScale(double minimum, double maximum, double length)
    {
        var axis = xAxis as NumericAxisBase;
        var options = new ChartRangeOptions(axis?.Minimum, axis?.Maximum, axis?.SoftMinimum, axis?.SoftMaximum, false, axis?.NiceRange ?? false);
        var divisions = TickGenerator.GetMaxDivisions(length, Orientation == ChartOrientation.Horizontal ? TickGenerator.VerticalLabelSpacing : TickGenerator.HorizontalLabelSpacing, xAxis?.MaxLabelCount);
        return ChartRange.Resolve(minimum, maximum, options, divisions);
    }

    private void ResolveValueScales(in PositionWindow window, double length, double spacing)
    {
        primary.Scale = ResolveValueScale(primary, window, length, spacing, null);
        FormatValueTicks(primary, null, length, spacing);
        if (!hasSecondaryAxis)
        {
            secondary.Texts.Clear();
            return;
        }

        var aligned = primary.Shown && !IsIndependent() ? primary : null;
        secondary.Scale = ResolveValueScale(secondary, window, length, spacing, aligned);
        FormatValueTicks(secondary, aligned, length, spacing);
    }

    private bool IsIndependent() => primary.Log || secondary.Log || (secondaryAxis?.TickAlignment == ChartTickAlignment.Independent);

    private static AxisScale ResolveValueScale(ValueAxisState axis, in PositionWindow window, double length, double spacing, ValueAxisState? aligned)
    {
        if (axis.Zoom is { } zoom)
        {
            return CreateValueScale(axis, zoom.Minimum, zoom.Maximum, default, length, spacing, aligned);
        }

        var minimum = Double.PositiveInfinity;
        var maximum = Double.NegativeInfinity;
        foreach (var state in axis.Visible)
        {
            var (low, high) = state.MeasureValueRange(window.Start, window.End, axis.Log, state.Series.Kind is not (ChartSeriesKind.Line or ChartSeriesKind.Scatter or ChartSeriesKind.Bubble));
            minimum = Math.Min(minimum, low);
            maximum = Math.Max(maximum, high);
        }

        return ResolveValueRange(axis, minimum, maximum, axis.Visible.Exists(static x => x.Series.Kind is ChartSeriesKind.Area or ChartSeriesKind.Bar), length, spacing, aligned);
    }

    private static AxisScale ResolveValueRange(ValueAxisState axis, double minimum, double maximum, bool fromZero, double length, double spacing, ValueAxisState? aligned)
    {
        IncludeAnnotations(axis, ref minimum, ref maximum);
        (minimum, maximum) = ChartRange.Pad(minimum, maximum, axis.BubbleExtent, length);
        var settings = axis.Axis;
        var includeZero = (settings?.IncludeZero ?? fromZero) || (minimum == 0);
        var options = new ChartRangeOptions(settings?.Minimum, settings?.Maximum, settings?.SoftMinimum, settings?.SoftMaximum, includeZero, settings?.NiceRange ?? true);
        return CreateValueScale(axis, minimum, maximum, options, length, spacing, aligned);
    }

    private static AxisScale CreateValueScale(ValueAxisState axis, double minimum, double maximum, in ChartRangeOptions options, double length, double spacing, ValueAxisState? aligned)
    {
        if (axis.Log)
        {
            return ChartRange.ResolveLog(minimum, maximum, options, LogScale.Step(axis.LogBase));
        }

        if (aligned is not null)
        {
            return ChartRange.ResolveAligned(minimum, maximum, options, aligned.Scale);
        }

        var divisions = TickGenerator.GetMaxDivisions(length, spacing, axis.Axis?.MaxLabelCount);
        return ChartRange.Resolve(minimum, maximum, options, divisions);
    }

    private bool IsPercentAxis(List<SeriesState> visible) =>
        (stackMode == ChartStackMode.Percent) && (visible.Count > 0) && visible.TrueForAll(static x => x.Series.StackKey is not null);

    private void CollectPositionTicks(in PositionRange position, double length, bool vertical)
    {
        positionTicks.Clear();
        switch (xKind)
        {
            case ChartXKind.Category:
                CollectCategoryTicks(position, length, vertical);
                break;
            case ChartXKind.Number:
                CollectNumberTicks(position);
                break;
            default:
                CollectTimeTicks(position, length, vertical);
                break;
        }
    }

    private void CollectCategoryTicks(in PositionRange position, double length, bool vertical)
    {
        if (!labelTurn.Angle.Equals(0d))
        {
            CollectTurnedTicks(position, length);
            return;
        }

        var axis = xAxis as CategoryAxis;
        var span = position.End - position.Start;
        labelExtents.Clear();
        categoryTexts.Clear();
        for (var i = 0; i < categories.Count; i++)
        {
            var text = FormatCategory(categories[i], axis);
            categoryTexts.Add(text);
            var center = (i - position.Start) / span * length;
            var half = (vertical ? ChartText.LineHeight(LabelFontSize) : ChartText.Measure(text, LabelFontSize)) / 2;
            labelExtents.Add(new LabelExtent(center - half, center + half));
        }

        LabelThinning.Select(labelExtents, CategoryLabelSpacing, axis?.MaxLabelCount ?? Int32.MaxValue, selectedLabels);
        foreach (var index in selectedLabels)
        {
            positionTicks.Add(((index - position.Start) / span, categoryTexts[index]));
        }
    }

    private void CollectTurnedTicks(in PositionRange position, double length)
    {
        var turn = labelTurn;
        var span = position.End - position.Start;
        var forward = turn.Angle > 0;
        labelExtents.Clear();
        for (var i = 0; i < categoryTexts.Count; i++)
        {
            var place = (i - position.Start) / span * length;
            var room = Math.Max(forward ? length + turn.After - place : place + turn.Before, 0) / turn.Cosine;
            var text = ChartText.Truncate(categoryTexts[i], LabelFontSize, Math.Min(turn.Limit, room));
            categoryTexts[i] = text;
            var taken = Math.Min(LabelLineHeight / turn.Sine, (ChartText.Measure(text, LabelFontSize) * turn.Cosine) + (LabelLineHeight * turn.Sine));
            labelExtents.Add(forward ? new LabelExtent(place, place + taken) : new LabelExtent(place - taken, place));
        }

        LabelThinning.Select(labelExtents, CategoryLabelSpacing * turn.Cosine, (xAxis as CategoryAxis)?.MaxLabelCount ?? Int32.MaxValue, selectedLabels);
        foreach (var index in selectedLabels)
        {
            var place = (index - position.Start) / span;
            positionTicks.Add((place, categoryTexts[index]));
            var reach = ChartText.Measure(categoryTexts[index], LabelFontSize) * turn.Cosine;
            var side = LabelLineHeight * turn.Sine / 2;
            labelExtents[index] = new LabelExtent((place * length) - side - (forward ? 0 : reach), (place * length) + side + (forward ? reach : 0));
        }
    }

    private double MeasureLabelHeight()
    {
        if ((xKind != ChartXKind.Category) || (xAxis is not CategoryAxis axis) || !Double.IsFinite(axis.LabelRotation) || axis.LabelRotation.Equals(0d))
        {
            return XLabelHeight;
        }

        var angle = Math.Clamp(axis.LabelRotation, -90, 90);
        var (sine, cosine) = Math.SinCos(Math.Abs(angle) * Math.PI / 180);
        var widest = 0d;
        categoryTexts.Clear();
        foreach (var category in categories)
        {
            var text = FormatCategory(category, axis);
            categoryTexts.Add(text);
            widest = Math.Max(widest, ChartText.Measure(text, LabelFontSize));
        }

        var thickness = LabelLineHeight * cosine;
        var limit = Math.Max((Height * MaxLabelHeightRatio) - LabelGap - thickness, 0) / sine;
        labelTurn = new LabelTurn(angle, sine, cosine, thickness, limit, 0, 0);
        return Math.Max(LabelGap + thickness + (Math.Min(widest, limit) * sine), XLabelHeight);
    }

    private string FormatCategory(string category, CategoryAxis? axis)
    {
        if (axis?.LabelFormatter is { } formatter)
        {
            return formatter(category);
        }

        var text = category;
        if ((axis?.LabelMaxLength is { } limit) && (limit > 0))
        {
            var info = new StringInfo(text);
            if (info.LengthInTextElements > limit)
            {
                text = info.SubstringByTextElements(0, limit).TrimEnd() + ChartText.Ellipsis;
            }
        }

        return (axis?.LabelFormat is { } format) && format.Contains('{', StringComparison.Ordinal) ? String.Format(culture, format, text) : text;
    }

    private void CollectNumberTicks(in PositionRange position)
    {
        var axis = xAxis as NumericAxisBase;
        TickGenerator.Numeric(position.Scale, ticks);
        var exponent = ticks.Exists(CompactNumberFormat.NeedsExponent);
        foreach (var tick in ticks)
        {
            var text = ChartFormat.AxisValue(tick, position.Scale.Interval, exponent, axis?.LabelFormat, axis?.LabelFormatter, culture);
            positionTicks.Add(((tick - position.Start) / (position.End - position.Start), text));
        }
    }

    private void CollectTimeTicks(in PositionRange position, double length, bool vertical)
    {
        var axis = xAxis as DateTimeAxis;
        var start = ToTicks(position.Start);
        var end = ToTicks(position.End);
        var span = (double)(end - start);
        var spacing = vertical ? TickGenerator.VerticalLabelSpacing : TickGenerator.HorizontalLabelSpacing;
        var divisions = TickGenerator.GetMaxDivisions(length, spacing, axis?.MaxLabelCount);
        var height = ChartText.LineHeight(LabelFontSize);
        var widths = vertical ? new TimeLabelWidths(height, height, height, height) : MeasureTimeLabels(axis);
        var interval = TickGenerator.SelectTimeInterval(span, length, divisions, LabelGap * 2, widths);
        TickGenerator.ZoneTime(start, end, zone, interval, culture.DateTimeFormat.FirstDayOfWeek, ticks, zoneTicks, offsetChanges);
        var dayFirst = ChartFormat.IsDayFirst(culture);
        foreach (var tick in zoneTicks)
        {
            var text = ChartFormat.Time(ChartDateTime.FromTicks(tick.Local), axis?.LabelFormat, axis?.LabelFormatter, interval.GetTickFormat(tick, dayFirst), timeCulture);
            positionTicks.Add(((tick.Utc - start) / span, text));
        }
    }

    private TimeLabelWidths MeasureTimeLabels(DateTimeAxis? axis)
    {
        var widths = new TimeLabelWidths(8 * LabelCharWidth, 5 * LabelCharWidth, 5 * LabelCharWidth, 7 * LabelCharWidth);
        if ((axis is null) || ((axis.LabelFormatter is null) && String.IsNullOrEmpty(axis.LabelFormat)))
        {
            return widths;
        }

        var measured = ChartText.Measure(ChartFormat.Time(SampleTime, axis.LabelFormat, axis.LabelFormatter, string.Empty, timeCulture), LabelFontSize);
        return new TimeLabelWidths(Math.Max(widths.Second, measured), Math.Max(widths.Minute, measured), Math.Max(widths.Day, measured), Math.Max(widths.Month, measured));
    }

    private double MeasurePositionLabels()
    {
        var limit = Width * MaxLabelWidthRatio;
        var widest = 0d;
        for (var i = 0; i < positionTicks.Count; i++)
        {
            var (fraction, text) = positionTicks[i];
            widest = Math.Max(widest, ChartText.Measure(text, LabelFontSize));
            positionTicks[i] = (fraction, ChartText.Truncate(text, LabelFontSize, limit));
        }

        return widest > 0 ? Math.Min(widest, limit) + LabelGap : 0;
    }

    private void FormatValueTicks(ValueAxisState axis, ValueAxisState? aligned, double length, double spacing)
    {
        axis.Texts.Clear();
        if (axis.Log)
        {
            var interval = LogScale.Ticks(axis.Scale, axis.LogBase, length, spacing, axis.Axis?.MaxLabelCount, axis.Ticks, axis.TickValues, axis.MinorTicks);
            if (axis.LabelsVisible)
            {
                var exponent = axis.TickValues.Exists(CompactNumberFormat.NeedsExponent);
                foreach (var value in axis.TickValues)
                {
                    axis.Texts.Add(FormatAxisValue(axis, value, interval > 0 ? interval : LogScale.LabelStep(value, axis.LogBase), exponent));
                }
            }

            return;
        }

        axis.MinorTicks.Clear();
        if (aligned is null)
        {
            TickGenerator.Numeric(axis.Scale, axis.Ticks);
        }
        else
        {
            TickGenerator.Aligned(aligned.Scale, aligned.Ticks, axis.Scale, axis.Ticks);
        }

        if (axis.LabelsVisible)
        {
            var exponent = axis.Ticks.Exists(CompactNumberFormat.NeedsExponent);
            foreach (var tick in axis.Ticks)
            {
                axis.Texts.Add(FormatAxisValue(axis, tick, axis.Scale.Interval, exponent));
            }
        }
    }

    private (double Left, double Right) PlaceValueLabels(in PositionWindow window, double length, double left, double right)
    {
        ResolveValueScales(window, Math.Max(length, 1), TickGenerator.VerticalLabelSpacing);
        var start = left + MeasureValueLabels(primary);
        return (start, Math.Max(right - MeasureValueLabels(secondary), start + 1));
    }

    private static double MeasureValueLabels(ValueAxisState axis)
    {
        var widest = 0d;
        foreach (var text in axis.Texts)
        {
            widest = Math.Max(widest, ChartText.Reserve(text, LabelCharWidth, LabelFontSize));
        }

        return widest > 0 ? widest + LabelGap : 0;
    }

    private void ArrangeValueAxes(in LabelBox view)
    {
        var grid = yAxis?.GridLinesVisible ?? true;
        if (primary.Shown)
        {
            ArrangeValueAxis(primary, grid, false, view);
        }

        if (secondary.Shown)
        {
            var independent = primary.Shown && IsIndependent();
            ArrangeValueAxis(secondary, secondaryAxis?.GridLinesVisible ?? (!primary.Shown && grid), independent && secondary.LabelsVisible, view);
        }
    }

    private void ArrangeValueAxis(ValueAxisState axis, bool grid, bool marked, in LabelBox view)
    {
        var map = axis.Map;
        var lines = map.Horizontal ? xGridLines : yGridLines;
        if (grid)
        {
            foreach (var tick in axis.MinorTicks)
            {
                var (x, y) = map.Map(0, tick);
                (map.Horizontal ? xMinorGridLines : yMinorGridLines).Add(ChartFormat.Pixel(map.Horizontal ? x : y));
            }
        }

        var labels = ReferenceEquals(axis, secondary) ? secondaryLabels : map.Horizontal ? xLabels : yLabels;
        for (var i = 0; i < axis.Ticks.Count; i++)
        {
            var (x, y) = map.Map(0, axis.Ticks[i]);
            var position = ChartFormat.Pixel(map.Horizontal ? x : y);
            if (grid)
            {
                lines.Add(position);
            }

            if (marked)
            {
                tickMarks.Add(map.Horizontal
                    ? new TickMark(position, plotTopText, position, ChartFormat.Pixel(view.Top + TickLength))
                    : new TickMark(ChartFormat.Pixel(view.Right - TickLength), position, ChartFormat.Pixel(view.Right), position));
            }

            if (axis.LabelsVisible)
            {
                labels.Add(new AxisLabel(position, axis.Texts[i]));
            }
        }
    }

    private void ArrangePositionAxis(bool horizontal, double plotLeft, double plotTop, double plotWidth, double plotHeight, bool labelsVisible)
    {
        var grid = xAxis?.GridLinesVisible ?? false;
        foreach (var (fraction, text) in positionTicks)
        {
            var position = ChartFormat.Pixel(horizontal ? plotTop + (fraction * plotHeight) : plotLeft + (fraction * plotWidth));
            if (grid)
            {
                (horizontal ? yGridLines : xGridLines).Add(position);
            }

            if (labelsVisible)
            {
                (horizontal ? yLabels : xLabels).Add(new AxisLabel(position, text, labelTurn.Angle.Equals(0d) ? null : String.Create(CultureInfo.InvariantCulture, $"rotate({labelTurn.Angle:0.###} {position} {xLabelY})")));
            }
        }
    }

    private void ArrangeThresholds(in LabelBox plot, in LabelBox view)
    {
        primary.Thresholds.Clear();
        secondary.Thresholds.Clear();
        if ((Thresholds is null) || (ThresholdsMode == ChartThresholdsMode.None))
        {
            return;
        }

        ChartFormat.SortThresholds(Thresholds, sortedThresholds);
        foreach (var threshold in sortedThresholds)
        {
            (hasSecondaryAxis && (threshold.YAxis == ChartAxisTarget.Secondary) ? secondary : primary).Thresholds.Add(threshold);
        }

        if (primary.Shown)
        {
            ArrangeThresholds(primary, plot, view);
        }

        if (secondary.Shown)
        {
            ArrangeThresholds(secondary, plot, view);
        }
    }

    private void ArrangeThresholds(ValueAxisState axis, in LabelBox plot, in LabelBox view)
    {
        var scale = axis.Scale;
        var map = axis.Map;
        var sorted = axis.Thresholds;
        for (var i = 0; i < sorted.Count; i++)
        {
            var threshold = sorted[i];
            var className = threshold.Color is null ? ChartFormat.LevelClass(threshold.Level) : "mussel-custom";
            if ((ThresholdsMode & ChartThresholdsMode.Bands) != 0)
            {
                var low = Math.Max(axis.Coordinate(threshold.Value), scale.Minimum);
                var high = Math.Min(i + 1 < sorted.Count ? axis.Coordinate(sorted[i + 1].Value) : scale.Maximum, scale.Maximum);
                if (high > low)
                {
                    var size = ChartFormat.Pixel((high - low) * map.ScaleV);
                    var bandClass = "mussel-band " + className;
                    thresholdBands.Add(map.Horizontal
                        ? new ThresholdBand(ChartFormat.Pixel(map.Map(0, low).X), plotTopText, size, ChartFormat.Pixel(plot.Bottom - plot.Top), bandClass, threshold.Color)
                        : new ThresholdBand(plotLeftText, ChartFormat.Pixel(map.Map(0, high).Y), ChartFormat.Pixel(plot.Right - plot.Left), size, bandClass, threshold.Color));
                }
            }

            var value = axis.Coordinate(threshold.Value);
            if (((ThresholdsMode & ChartThresholdsMode.Lines) != 0) && Double.IsFinite(threshold.Value) && (value >= scale.Minimum) && (value <= scale.Maximum))
            {
                var (x, y) = map.Map(0, value);
                thresholdLines.Add(map.Horizontal
                    ? new ThresholdLine(ChartFormat.Pixel(x), plotTopText, ChartFormat.Pixel(x), plotBottomText, ChartFormat.Pixel(x - HorizontalThresholdLabelX), ChartFormat.Pixel(plot.Top + HorizontalThresholdLabelY), className, threshold.Color, threshold.Label)
                    : new ThresholdLine(plotLeftText, ChartFormat.Pixel(y), plotRightText, ChartFormat.Pixel(y), ChartFormat.Pixel(view.Right), ChartFormat.Pixel(y), className, threshold.Color, threshold.Label));
            }
        }
    }

    private void ArrangeBars(List<SeriesState> visible, in PositionRange position, double scaleP)
    {
        barGroups.Clear();
        barColumn = 0;
        var count = 0;
        var spacing = 0d;
        var ratio = 0d;
        foreach (var state in visible)
        {
            if (!IsBarKind(state.Series.Kind))
            {
                continue;
            }

            if (count == 0)
            {
                ratio = state.Series.Options.Opacity;
            }

            if (state.Series.StackKey is not { } key)
            {
                state.BarSlot = count++;
            }
            else
            {
                var stack = (key, state.Series.YAxis);
                if (!barGroups.TryGetValue(stack, out var index))
                {
                    index = count++;
                    barGroups[stack] = index;
                }

                state.BarSlot = index;
            }

            if (xKind != ChartXKind.Category)
            {
                spacing = Math.Max(spacing, MeasureSpacing(state));
            }
        }

        if (count == 0)
        {
            return;
        }

        if (xKind == ChartXKind.Category)
        {
            spacing = 1;
        }
        else if (!(spacing > 0))
        {
            spacing = position.End - position.Start;
        }

        barColumn = spacing;
        var column = spacing * scaleP;
        var group = column * Math.Clamp(ratio, 0.05, 1);
        var gap = count > 1 ? Math.Min(SegmentGap, group / count / 3) : 0;
        var slot = Math.Max(0, (group - ((count - 1) * gap)) / count);
        var widths = count <= MaxStackAllocatedSlots ? stackalloc double[count] : new double[count];
        foreach (var state in visible)
        {
            if (IsBarKind(state.Series.Kind))
            {
                widths[state.BarSlot] = Math.Max(widths[state.BarSlot], Math.Min(slot, state.Series.Options.Thickness));
            }
        }

        var total = (count - 1) * gap;
        foreach (var width in widths)
        {
            total += width;
        }

        var drawn = scaleP / positionScale.Value;
        foreach (var state in visible)
        {
            if (!IsBarKind(state.Series.Kind))
            {
                continue;
            }

            var start = -total / 2;
            for (var k = 0; k < state.BarSlot; k++)
            {
                start += widths[k] + gap;
            }

            var width = widths[state.BarSlot];
            state.PlaceBars((start + (width / 2)) / drawn, width / drawn, positionScale.Value, xKind != ChartXKind.Time);
            state.BarHitStart = (state.BarSlot == 0 ? -column / 2 : start - (gap / 2)) / scaleP;
            state.BarHitEnd = (state.BarSlot == count - 1 ? column / 2 : start + width + (gap / 2)) / scaleP;
        }
    }

    private bool ArrangePointMarks(SeriesState state, double scaleP, in PositionRange position)
    {
        var marks = state.PointMarkViews;
        marks.Clear();
        state.MarksAll = false;
        if (state.Series.Kind == ChartSeriesKind.RangeArea)
        {
            CollectBandMarks(state, scaleP, position);
            WritePointMarks(state);
            return marks.Count > 0;
        }

        var options = state.Series.Options;
        var source = state.PointMarks;
        if ((state.Series.Kind is not (ChartSeriesKind.Line or ChartSeriesKind.Area)) || (options.ShowMarkers == ChartVisibilityMode.Never) || !(state.MarkerExtent > 0) || (source.Count == 0))
        {
            return false;
        }

        var points = state.Points;
        var all = (options.ShowMarkers == ChartVisibilityMode.Always) || IsSparse(state, options.Thickness, scaleP, position);
        if (all && (state.MarkerCap is not null))
        {
            state.MarksAll = true;
            return true;
        }

        if (!all && (state.NonFinite == 0) && !state.HasCuts && (points.Count > 1))
        {
            return false;
        }

        var reach = state.MarkerExtent / scaleP;
        var (from, to) = state.FindPoints(position.Start - reach, position.End + reach);
        var next = from < to ? state.FindPointMark(points[from].Sequence) : source.Count;
        for (var i = from; i < to; i++)
        {
            var point = points[i];
            if (!Double.IsFinite(point.Value) || (point.X < position.Start - reach) || (point.X > position.End + reach) || (!all && !IsIsolated(state, i)))
            {
                continue;
            }

            while ((next < source.Count) && (source[next].Key < point.Sequence))
            {
                next++;
            }

            if ((next == source.Count) || (source[next].Key != point.Sequence))
            {
                continue;
            }

            var mark = source[next];
            if ((state.MarkerCap is null) && (mark.Style is null))
            {
                mark = mark with { Style = String.Create(CultureInfo.InvariantCulture, $"translate:{mark.XText}px {mark.Y:G9}px") };
                source[next] = mark;
            }

            marks.Add(mark);
        }

        WritePointMarks(state);
        return marks.Count > 0;
    }

    private void CollectBandMarks(SeriesState state, double scaleP, in PositionRange position)
    {
        if ((state.NonFinite == 0) && !state.HasCuts && (state.Points.Count != 1))
        {
            return;
        }

        var log = IsLogOf(state);
        var reach = state.MarkerExtent / scaleP;
        var start = PlaceX(position.Start - reach);
        var end = PlaceX(position.End + reach);
        var (from, to) = state.FindChunks(position.Start - reach, position.End + reach);
        for (var i = from; i < to; i++)
        {
            var chunk = state.Chunks[i];
            var mark = chunk.Last;
            if (!chunk.IsAlone(state.Points[0].Sequence) || !(mark.X >= start) || !(mark.X <= end))
            {
                continue;
            }

            var index = IndexOfSequence(state.Points, mark.Sequence);
            if (!IsIsolated(state, index))
            {
                continue;
            }

            var point = state.Points[index];
            if (!log || (point.Top > 0))
            {
                state.PointMarkViews.Add(new PointMark(mark.Sequence, mark.XText, mark.Top));
            }

            if (!log || (point.Bottom > 0))
            {
                state.PointMarkViews.Add(new PointMark(mark.Sequence, mark.XText, mark.Bottom));
            }
        }
    }

    private static void WritePointMarks(SeriesState state)
    {
        var marks = state.PointMarkViews;
        if ((state.MarkerCap is null) || (marks.Count == 0))
        {
            return;
        }

        for (var i = 0; i < state.ToneCount; i++)
        {
            var builder = ChartStringBuilder.Rent();
            foreach (var mark in marks)
            {
                if ((state.Tones is not { Count: > 1 } tones) || (tones.IndexAt(mark.Y) == i))
                {
                    SeriesChunk.AppendMarker(builder, mark.XText, mark.Y);
                }
            }

            state.SetIsolatedMarkerPath(i, builder);
        }
    }

    private static bool IsSparse(SeriesState state, double thickness, double scaleP, in PositionRange position)
    {
        var count = 0;
        var low = Double.PositiveInfinity;
        var high = Double.NegativeInfinity;
        var points = state.Points;
        if (state.Ascending)
        {
            var (from, to) = state.FindPoints(position.Start, position.End);
            count = to - from;
            if (count > 0)
            {
                low = points[from].X;
                high = points[to - 1].X;
            }
        }
        else
        {
            foreach (var point in points)
            {
                if ((point.X >= position.Start) && (point.X <= position.End))
                {
                    count++;
                    low = Math.Min(low, point.X);
                    high = Math.Max(high, point.X);
                }
            }
        }

        return (count < 2) || ((high - low) * scaleP / (count - 1) >= MarkerSpacing * (MarkerSpacingBase + (MarkerSpacing * thickness)));
    }

    private static bool IsIsolated(SeriesState state, int index) =>
        (state.FindLinked(index, -1) < 0) && (state.FindLinked(index, 1) < 0);

    private static int LargerBubbleFirst(SeriesMarker x, SeriesMarker y)
    {
        var size = y.Size.CompareTo(x.Size);
        return size != 0 ? size : x.Key.CompareTo(y.Key);
    }

    private List<MarkerView> CreateMarkers(SeriesState state, SeriesOptions options, ValueAxisState axis, in PositionRange position)
    {
        var map = axis.Map;
        var bubble = state.Series.Kind == ChartSeriesKind.Bubble;
        var markers = state.MarkerViews;
        markers.Clear();
        var source = state.Markers;
        var from = 0;
        var to = source.Count;
        if (state.Ascending)
        {
            var reach = (bubble ? bubbleExtent : MarkerGeometry.Extent(options.Thickness / 2, options.Shape)) * 2 / map.ScaleP;
            (from, to) = state.FindMarkers(position.Start - reach, position.End + reach);
            if (bubble)
            {
                bubbleOrder.Clear();
                for (var i = from; i < to; i++)
                {
                    bubbleOrder.Add(source[i]);
                }

                bubbleOrder.Sort(LargerBubbleFirst);
                (source, from, to) = (bubbleOrder, 0, bubbleOrder.Count);
            }
        }
        else if (bubble && !state.MarkersSorted)
        {
            state.Markers.Sort(LargerBubbleFirst);
            state.MarkersSorted = true;
        }

        var sharedRadius = bubble ? null : ChartGeometry.Text(options.Thickness / 2);
        for (var i = from; i < to; i++)
        {
            var marker = source[i];
            var size = bubble ? GetBubbleSize(marker.Size, options) : options.Thickness;
            var radius = size / 2;
            var reach = MarkerGeometry.Extent(radius, options.Shape) / map.ScaleP;
            if ((marker.X + reach < position.Start) || (marker.X - reach > position.End))
            {
                continue;
            }

            var (x, y) = map.MapFromOrigin(marker.X, axis.Coordinate(marker.Y));
            markers.Add(new MarkerView(
                marker.Key,
                marker.X,
                marker.Size,
                marker.XText,
                marker.YText,
                ChartGeometry.Text(x),
                ChartGeometry.Text(y),
                sharedRadius ?? ChartGeometry.Text(radius),
                MarkerGeometry.Path(x, y, radius, options.Shape),
                (marker.X < position.Start) || (marker.X > position.End) ? "true" : null)
            {
                Color = state.FillOf(marker),
                Class = IsPicked(state, marker.Key, marker.X) ? "mussel-selected" : null
            });
        }

        return markers;
    }

    private void ArrangeTracking(List<SeriesState> visible, in PositionRange position)
    {
        xKindText = xKind switch
        {
            ChartXKind.Number => "number",
            ChartXKind.Category => "category",
            _ => "time"
        };
        categoriesText = xKind == ChartXKind.Category ? ChartTip.CreateStrings(categories) : null;
        timeFormat = string.Empty;
        if (xKind != ChartXKind.Time)
        {
            return;
        }

        var start = ToTicks(position.Start);
        var end = ToTicks(position.End);
        var zoneStart = ChartTime.ToZoneTicks(start, zone);
        var zoneEnd = ChartTime.ToZoneTicks(end, zone);
        var spansDays = (zoneStart / TimeSpan.TicksPerDay) != (zoneEnd / TimeSpan.TicksPerDay);
        var spansYears = ChartDateTime.YearOf(zoneStart) != ChartDateTime.YearOf(zoneEnd);
        var finest = Double.PositiveInfinity;
        foreach (var state in visible)
        {
            var spacing = MeasureSpacing(state);
            if (spacing > 0)
            {
                finest = Math.Min(finest, spacing);
            }
        }

        finest = Double.IsInfinity(finest) ? 60 : finest;
        var precision = finest < 60 ? TimeLabelPrecision.Second : finest < 86400 ? TimeLabelPrecision.Minute : TimeLabelPrecision.Day;
        var dayFirst = ChartFormat.IsDayFirst(culture);
        timeFormat = spansYears ? TimeInterval.GetYearTrackingFormat(precision, dayFirst) : TimeInterval.GetTrackingFormat(precision, spansDays, dayFirst);
    }

    private static bool IsListed(ChartSeries series) => series.LegendVisible && !String.IsNullOrEmpty(series.Title);

    private void ArrangeLegend(in PositionRange position)
    {
        legendSections = NoLegendSections;
        legendSorted = false;
        var listed = 0;
        foreach (var series in seriesList)
        {
            listed += IsListed(series) ? 1 : 0;
        }

        legendVisible = LegendVisible ?? (listed >= 2);
        if (!legendVisible)
        {
            return;
        }

        legendValueColumns.Clear();
        foreach (var (value, key, text) in LegendValueHeaders)
        {
            if ((LegendValues & value) != 0)
            {
                legendValueColumns.Add(new LegendColumn(key, text));
            }
        }

        if (LegendMode == ChartLegendMode.Table)
        {
            legendColumns.Add(new LegendColumn(ChartLegendSortKey.Name, "Name"));
            legendColumns.AddRange(legendValueColumns);
        }

        var left = false;
        var right = false;
        foreach (var series in seriesList)
        {
            if (IsListed(series))
            {
                var state = states[series];
                var secondaryRow = series.YAxis == ChartAxisTarget.Secondary;
                left |= !secondaryRow;
                right |= secondaryRow;
                var values = CreateLegendValues(state, position, LegendMode == ChartLegendMode.List, out var sortValue);
                legendRows.Add(new LegendRow(series, series.Title!, state.LegendColor, !state.Visible, !IsLineKind(series.Kind), (series.Options.DashPattern is { } pattern) && pattern.Any(static x => Double.IsFinite(x) && (x > 0)), secondaryRow, values, legendRows.Count, sortValue));
            }
        }

        legendSections = left ? (right ? BothLegendSections : PrimaryLegendSections) : (right ? SecondaryLegendSections : NoLegendSections);
        legendSorted = (legendSortMode != ChartSortMode.None) && HasLegendColumn(legendSortBy);
        if (legendSorted)
        {
            legendRows.Sort(CompareLegendRows);
        }
    }

    private bool HasLegendColumn(ChartLegendSortKey key)
    {
        foreach (var column in legendColumns)
        {
            if (column.Key == key)
            {
                return true;
            }
        }

        return false;
    }

    private int CompareLegendRows(LegendRow x, LegendRow y)
    {
        var result = legendSortBy == ChartLegendSortKey.Name
            ? culture.CompareInfo.Compare(x.Title, y.Title, LegendNameOptions)
            : SortValueOf(x).CompareTo(SortValueOf(y));
        if (legendSortMode == ChartSortMode.Descending)
        {
            result = -result;
        }

        return result != 0 ? result : x.Index.CompareTo(y.Index);
    }

    private static double SortValueOf(LegendRow row) => Double.IsNaN(row.SortValue) ? Double.NegativeInfinity : row.SortValue;

    private List<string> CreateLegendValues(SeriesState state, in PositionRange position, bool named, out double sortValue)
    {
        sortValue = Double.NaN;
        if (legendValueColumns.Count == 0)
        {
            return NoLegendValues;
        }

        var statistics = state.MeasureStatistics(position.Start, position.End);
        if (statistics.Count == 0)
        {
            return named ? NoLegendValues : [.. Enumerable.Repeat(string.Empty, legendValueColumns.Count)];
        }

        sortValue = LegendValueOf(statistics, legendSortBy);
        var values = new List<string>(legendValueColumns.Count);
        var (format, formatter) = ValueFormatOf(state.Series);
        foreach (var (key, header) in legendValueColumns)
        {
            var value = LegendValueOf(statistics, key);
            var text = key == ChartLegendSortKey.Count ? value.ToString("N0", culture) : ChartFormat.Value(value, format, formatter, culture);
            values.Add(named ? $"{header}: {text}" : text);
        }

        return values;
    }

    private static double LegendValueOf(in SeriesStatistics statistics, ChartLegendSortKey key) => key switch
    {
        ChartLegendSortKey.Last => statistics.Last,
        ChartLegendSortKey.Min => statistics.Minimum,
        ChartLegendSortKey.Max => statistics.Maximum,
        ChartLegendSortKey.Mean => statistics.Sum / statistics.Count,
        ChartLegendSortKey.First => statistics.First,
        ChartLegendSortKey.Total => statistics.Sum,
        ChartLegendSortKey.Count => statistics.Count,
        ChartLegendSortKey.Range => statistics.Maximum - statistics.Minimum,
        ChartLegendSortKey.Difference => statistics.Last - statistics.First,
        _ => Double.NaN
    };

    private (string? Format, Func<double, string>? Formatter) ValueFormatOf(ChartSeries series)
    {
        var options = series.Options;
        var axis = AxisOf(series);
        return ChartFormat.Pick(options.ValueFormat, options.ValueFormatter, axis.Percent ? null : axis.Axis?.LabelFormat, axis.Percent ? null : axis.Axis?.LabelFormatter);
    }

    private string FormatAxisValue(ValueAxisState axis, double value, double step, bool exponent)
    {
        var settings = axis.Axis;
        if (axis.Percent && (settings?.LabelFormat is null) && (settings?.LabelFormatter is null))
        {
            return (value / 100).ToString("P0", culture);
        }

        return ChartFormat.AxisValue(value, step, exponent, settings?.LabelFormat, settings?.LabelFormatter, culture);
    }

    private static double MeasureSpacing(SeriesState state)
    {
        var points = state.Points;
        var count = Math.Min(points.Count - 1, SpacingSamples);
        if (count <= 0)
        {
            return 0;
        }

        Span<double> spacings = stackalloc double[count];
        var length = 0;
        for (var i = 0; i < count; i++)
        {
            var spacing = Math.Abs(points[points.Count - 1 - i].X - points[points.Count - 2 - i].X);
            if (spacing > 0)
            {
                spacings[length++] = spacing;
            }
        }

        if (length == 0)
        {
            return 0;
        }

        spacings = spacings[..length];
        spacings.Sort();
        return spacings[length / 2];
    }

    private readonly record struct PositionWindow(double Start, double End, bool PadsStart = false, bool PadsEnd = false, bool KeepsLength = false);

    private readonly record struct PositionRange(double Start, double End, AxisScale Scale);

    private readonly record struct PlotMap(bool Horizontal, double ScaleP, double OffsetP, double ScaleV, double OffsetV, double PositionBase, double ValueBase, double PositionScale, double ValueScale)
    {
        public string Matrix => Horizontal
            ? String.Create(CultureInfo.InvariantCulture, $"matrix(0 {DrawnP:G9} {DrawnV:G9} 0 {OriginX:0.###} {OriginY:0.###})")
            : String.Create(CultureInfo.InvariantCulture, $"matrix({DrawnP:G9} 0 0 {-DrawnV:G9} {OriginX:0.###} {OriginY:0.###})");

        public string Translation => String.Create(CultureInfo.InvariantCulture, $"translate({OriginX:0.###} {OriginY:0.###})");

        public string InverseScale => String.Create(CultureInfo.InvariantCulture, $"--mussel-inverse-x:{1 / DrawnP:G9};--mussel-inverse-y:{1 / DrawnV:G9}");

        public double DrawnP => ScaleP / PositionScale;

        public double DrawnV => ScaleV / ValueScale;

        public double OriginX => Horizontal ? OffsetV + (ValueBase * ScaleV) : OffsetP + (PositionBase * ScaleP);

        public double OriginY => Horizontal ? OffsetP + (PositionBase * ScaleP) : OffsetV - (ValueBase * ScaleV);

        public (double X, double Y) Map(double position, double value) => Horizontal
            ? (OffsetV + (value * ScaleV), OffsetP + (position * ScaleP))
            : (OffsetP + (position * ScaleP), OffsetV - (value * ScaleV));

        public double ToPosition(double along) => (along - OffsetP) / ScaleP;

        public double Across(double value) => Horizontal ? OffsetV + (value * ScaleV) : OffsetV - (value * ScaleV);

        public (double X, double Y) MapFromOrigin(double position, double value) => Horizontal
            ? ((value - ValueBase) * ScaleV, (position - PositionBase) * ScaleP)
            : ((position - PositionBase) * ScaleP, (ValueBase - value) * ScaleV);
    }

    private readonly record struct LabelTurn(double Angle, double Sine, double Cosine, double Thickness, double Limit, double Before, double After);

    private readonly record struct PlotGroup(string Transform, string? Axis, int Start, int End, string? Style);

    private sealed class ValueAxisState
    {
        private double readLow = Double.PositiveInfinity;

        private double readHigh = Double.NegativeInfinity;

        private double farLow = Double.NegativeInfinity;

        private double farHigh = Double.PositiveInfinity;

        private double? pinnedOrigin;

        public ValueAxisState(string? name)
        {
            Name = name;
        }

        public string? Name { get; }

        public List<SeriesState> Visible { get; } = [];

        public List<double> Ticks { get; } = [];

        public List<double> TickValues { get; } = [];

        public List<double> MinorTicks { get; } = [];

        public List<string> Texts { get; } = [];

        public List<ChartThreshold> Thresholds { get; } = [];

        public List<(int Key, ChartAnnotation Item)> Annotations { get; } = [];

        public NumericAxis? Axis { get; private set; }

        public bool Log { get; private set; }

        public int LogBase { get; private set; }

        public bool Shown { get; set; }

        public bool LabelsVisible => Shown && (Axis?.IsVisible ?? true) && (Axis?.LabelsVisible ?? true);

        public bool Percent { get; set; }

        public double BubbleExtent { get; set; }

        public (double Minimum, double Maximum)? Zoom { get; set; }

        public AxisScale Scale { get; set; }

        public PlotMap Map { get; set; }

        public string Transform { get; set; } = string.Empty;

        public string MarkerTransform { get; set; } = string.Empty;

        public void Prepare(NumericAxis? axis, bool log)
        {
            Axis = axis;
            Log = log;
            LogBase = axis?.LogBase ?? 10;
        }

        public double Coordinate(double value) => Log ? LogScale.Coordinate(value) : value;

        public void Include(double value, ref double minimum, ref double maximum) => LogScale.Include(value, Log, ref minimum, ref maximum);

        public double Fit(double coordinate)
        {
            readLow = Math.Min(readLow, coordinate);
            readHigh = Math.Max(readHigh, coordinate);
            return Math.Min(Math.Max(coordinate, farLow), farHigh);
        }

        public void ClearReads()
        {
            readLow = Double.PositiveInfinity;
            readHigh = Double.NegativeInfinity;
        }

        public void ClearFrame()
        {
            pinnedOrigin = null;
            farLow = Double.NegativeInfinity;
            farHigh = Double.PositiveInfinity;
        }

        public double ResolveOrigin(double origin) => pinnedOrigin ?? origin;

        public double MeasureReach(double origin)
        {
            var low = Math.Min(Scale.Minimum, readLow);
            var high = Math.Max(Scale.Maximum, readHigh);
            return Math.Max(Math.Abs(low - origin), Math.Abs(high - origin));
        }

        public bool Reframe(double? origin)
        {
            var scaleV = Map.ScaleV;
            if (!(scaleV > 0) || Double.IsInfinity(scaleV))
            {
                return false;
            }

            var low = Scale.Minimum;
            var high = Scale.Maximum;
            var changed = false;
            if ((origin is { } value) && (Math.Max(Math.Abs(low - value), Math.Abs(high - value)) * scaleV > MaxOriginDistance))
            {
                pinnedOrigin = low;
                changed = true;
            }

            var lowClamped = readLow < farLow;
            if (!lowClamped || !IsWithinFar((low - farLow) * scaleV))
            {
                var needed = (low - readLow) * scaleV > MaxFarDistance;
                changed = changed || lowClamped || needed;
                farLow = needed ? low - (FarDistance / scaleV) : Double.NegativeInfinity;
            }

            var highClamped = readHigh > farHigh;
            if (!highClamped || !IsWithinFar((farHigh - high) * scaleV))
            {
                var needed = (readHigh - high) * scaleV > MaxFarDistance;
                changed = changed || highClamped || needed;
                farHigh = needed ? high + (FarDistance / scaleV) : Double.PositiveInfinity;
            }

            return changed;
        }

        private static bool IsWithinFar(double distance) => (distance >= MinFarDistance) && (distance <= MaxFarDistance);
    }
}
