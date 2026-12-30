namespace MusselChart;

using System.Globalization;
using System.Runtime.InteropServices;

using Microsoft.AspNetCore.Components;

using MusselChart.Internal;

public sealed partial class MusselStateTimelineView<TItem>
{
    private const double Padding = 8;

    private const double LabelGap = 8;

    private const double LabelFontSize = 11;

    private const double TextFontSize = 11;

    private const double TextPadding = 2;

    private const double AxisHeight = 20;

    private const double LabelCharWidth = 6.6;

    private const double LabelWidthRatio = 1d / 3;

    private const int MinCharacters = 2;

    private readonly StateTimelineLayout layout = new();

    private readonly ItemSelectionTracker<TItem> selection = new();

    private readonly List<ChartLegendItem> legendItems = [];

    private readonly List<TItem> copied = [];

    private readonly List<BandView> bands = [];

    private readonly List<BandArea> bandAreas = [];

    private readonly List<BandText> bandTexts = [];

    private readonly List<FrameView> frames = [];

    private readonly HashSet<int> framed = [];

    private readonly List<ChartTipRow> tipRows = [];

    private readonly List<RowLabel> rowLabels = [];

    private readonly List<AxisLabel> axisLabels = [];

    private readonly List<string> gridLines = [];

    private readonly List<double> ticks = [];

    private readonly List<TimeTick> zoneTicks = [];

    private readonly List<long> offsetChanges = [];

    private readonly List<LabelExtent> extents = [];

    private readonly List<int> selected = [];

    private readonly List<StateTimelineEntry> entries = [];

    private readonly List<double> times = [];

    private readonly ChartReadGate gate = new();

    private readonly ChartItemWatcher watcher;

    private string emptyText = string.Empty;

    private string plotTop = string.Empty;

    private string plotBottom = string.Empty;

    private string axisY = string.Empty;

    private string fillOpacity = string.Empty;

    private string? lineWidth;

    private string rangePlot = string.Empty;

    private string panX = string.Empty;

    private string panWidth = string.Empty;

    private string panHeight = string.Empty;

    private long drawnStart;

    private long drawnEnd;

    private double drawnLeft;

    private double drawnWidth;

    public MusselStateTimelineView()
    {
        watcher = new ChartItemWatcher(RequestDataRender);
    }

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<TItem>? Items { get; set; }

    [Parameter]
    public bool TrackItemChanges { get; set; } = true;

    [Parameter]
    public Func<TItem, string?>? Row { get; set; }

    [Parameter]
    [EditorRequired]
    public Func<TItem, DateTime>? Start { get; set; }

    [Parameter]
    public Func<TItem, DateTime?>? End { get; set; }

    [Parameter]
    [EditorRequired]
    public Func<TItem, object?>? State { get; set; }

    [Parameter]
    public DateTime? Minimum { get; set; }

    [Parameter]
    public DateTime? Maximum { get; set; }

    [Parameter]
    public IReadOnlyList<ChartValueMapping>? ValueMappings { get; set; }

    [Parameter]
    public IReadOnlyList<ChartThreshold>? Thresholds { get; set; }

    [Parameter]
    public bool MergeValues { get; set; } = true;

    [Parameter]
    public ChartVisibilityMode ShowValue { get; set; }

    [Parameter]
    public ChartValueAlignment AlignValue { get; set; }

    [Parameter]
    public double RowHeight { get; set; } = 0.9;

    [Parameter]
    public double FillOpacity { get; set; } = 0.7;

    [Parameter]
    public double LineWidth { get; set; }

    [Parameter]
    public string? ValueFormat { get; set; }

    [Parameter]
    public Func<double, string>? ValueFormatter { get; set; }

    [Parameter]
    public bool? LegendVisible { get; set; }

    [Parameter]
    public ChartLegendPosition LegendPosition { get; set; } = ChartLegendPosition.Bottom;

    [Parameter]
    public TimeZoneInfo? TimeZone { get; set; }

    [Parameter]
    public ChartSelectionMode SelectionMode { get; set; }

    [Parameter]
    public bool MultiSelectEnabled { get; set; }

    [Parameter]
    public TItem? SelectedItem { get; set; }

    [Parameter]
    public EventCallback<TItem?> SelectedItemChanged { get; set; }

    [Parameter]
    public IReadOnlyList<TItem> SelectedItems { get; set; } = [];

    [Parameter]
    public EventCallback<IReadOnlyList<TItem>> SelectedItemsChanged { get; set; }

    [Parameter]
    public EventCallback<ChartTimeRange> TimeRangeSelected { get; set; }

    internal override bool Selectable => SelectionMode != ChartSelectionMode.None;

    internal override bool RangeSelectable => TimeRangeSelected.HasDelegate && (drawnEnd > drawnStart);

    protected override void OnParametersSet() => selection.Apply(Selectable, MultiSelectEnabled, SelectedItem, SelectedItems);

    protected override Task OnAfterRenderAsync(bool firstRender) => NotifySelectionAsync();

    private protected override bool? OnTap(double x, double y, int? series)
    {
        if (!Selectable)
        {
            return null;
        }

        var band = series is { } index ? FindDrawnBand(index) : FindBand(x, y);
        var added = (band >= 0) && ToggleBand(band);
        if ((band >= 0) || selection.Clear())
        {
            StateHasChanged();
        }

        return added;
    }

    internal override Task OnRangeAsync(double start, double end) =>
        RangeSelectable ? ReportTimeRangeAsync(TimeRangeSelected, TimeAt(Math.Min(start, end)), TimeAt(Math.Max(start, end))) : Task.CompletedTask;

    internal override Task OnPanAsync(double shift) =>
        RangeSelectable ? ReportPannedRangeAsync(TimeRangeSelected, drawnStart, drawnEnd, shift / drawnWidth * (drawnEnd - drawnStart)) : Task.CompletedTask;

    internal override Task OnDoubleTapAsync() =>
        RangeSelectable ? ReportWidenedRangeAsync(TimeRangeSelected, drawnStart, drawnEnd) : Task.CompletedTask;

    private protected override void Refresh() => gate.Invalidate();

    private protected override void ForgetItems() => watcher.Clear();

    private protected override Task NotifySelectionAsync() => selection.Publish()
        ? selection.NotifyAsync(SelectedItemsChanged, IsBound(SelectedItemsChanged, nameof(SelectedItems)), SelectedItemChanged, IsBound(SelectedItemChanged, nameof(SelectedItem)))
        : Task.CompletedTask;

    private int FindBand(double x, double y)
    {
        for (var i = bandAreas.Count - 1; i >= 0; i--)
        {
            var area = bandAreas[i];
            if ((x >= area.X) && (x < area.X + area.Width) && (y >= area.Y) && (y < area.Y + area.Height))
            {
                return i;
            }
        }

        return -1;
    }

    private int FindDrawnBand(int index)
    {
        for (var i = 0; i < bandAreas.Count; i++)
        {
            if ((bandAreas[i].Width > 0) && (index-- == 0))
            {
                return i;
            }
        }

        return -1;
    }

    private bool ToggleBand(int band)
    {
        var removed = false;
        for (var i = selection.Count - 1; i >= 0; i--)
        {
            if (selection[i].Found && (layout.FindSegment((int)selection[i].Sequence) == band))
            {
                selection.RemoveAt(i);
                removed = true;
            }
        }

        if (removed)
        {
            return false;
        }

        var index = layout.Segments[band].DataIndex;
        return selection.Toggle(index, copied[index]);
    }

    private void Prepare()
    {
        var culture = Culture ?? CultureInfo.CurrentCulture;
        WatchSource(Items);
        BeginRender();
        var zone = ZoneOf(TimeZone);
        layout.Update(new StateTimelineLayoutOptions
        {
            Mappings = ValueMappings,
            Thresholds = Thresholds,
            MergeValues = MergeValues,
            Selectable = Selectable,
            ValueFormat = ValueFormat,
            ValueFormatter = ValueFormatter,
            Culture = culture
        }, ReadEntries(zone));

        fillOpacity = Math.Clamp(FillOpacity, 0, 1).ToString("0.###", CultureInfo.InvariantCulture);
        lineWidth = LineWidth > 0 ? ChartFormat.Pixel(LineWidth) : null;

        bands.Clear();
        bandAreas.Clear();
        bandTexts.Clear();
        rowLabels.Clear();
        axisLabels.Clear();
        gridLines.Clear();
        legendItems.Clear();

        var (start, end) = ResolveRange(zone);
        emptyText = layout.Segments.Count > 0 ? string.Empty : EmptyText ?? string.Empty;
        var bottom = Height - AxisHeight;
        var labelWidth = MeasureRowLabels();
        var left = Padding + (labelWidth > 0 ? labelWidth + LabelGap : 0);
        var plotWidth = Math.Max(Width - Padding - left, 1);
        var plotHeight = Math.Max(bottom - Padding, 1);
        plotTop = ChartFormat.Pixel(Padding);
        plotBottom = ChartFormat.Pixel(bottom);
        axisY = ChartFormat.Pixel(Height - 6);
        (drawnStart, drawnEnd, drawnLeft, drawnWidth) = (start, end, left, plotWidth);
        ArrangeRange(left, plotWidth, bottom);

        var rows = layout.RowNames.Count;
        var ratio = Math.Clamp(RowHeight, 0, 1);
        var rowHeight = rows > 0 ? plotHeight * ratio / rows : 0;
        var pitch = rows > 1 ? rowHeight + (plotHeight * (1 - ratio) / (rows - 1)) : rowHeight;
        if (end > start)
        {
            var dayFirst = ChartFormat.IsDayFirst(culture);
            ArrangeAxis(start, end, left, plotWidth, culture, dayFirst, zone);
            ArrangeBands(start, end, left, plotWidth, rowHeight, pitch, dayFirst, zone);
        }

        selection.Resolve(Selectable, copied);
        ArrangeSelection();
        ArrangeRowLabels(labelWidth, rowHeight, pitch);
        if (LegendVisible ?? true)
        {
            foreach (var (text, color) in layout.Legend)
            {
                legendItems.Add(new ChartLegendItem(text, text, color));
            }
        }
    }

    private void ArrangeSelection()
    {
        frames.Clear();
        framed.Clear();
        for (var i = 0; i < selection.Count; i++)
        {
            var entry = selection[i];
            var band = entry.Found ? layout.FindSegment((int)entry.Sequence) : -1;
            if ((band < 0) || !(bandAreas[band].Width > 0) || !framed.Add(band))
            {
                continue;
            }

            var area = bandAreas[band];
            frames.Add(new FrameView(entry.Id, ChartFormat.Pixel(area.X), ChartFormat.Pixel(area.Y), ChartFormat.Pixel(area.Width), ChartFormat.Pixel(area.Height)));
        }
    }

    private void ArrangeRange(double left, double plotWidth, double bottom)
    {
        TrackRange(Minimum, Maximum, null);
        if (!RangeSelectable)
        {
            return;
        }

        panX = ChartFormat.Pixel(left);
        panWidth = ChartFormat.Pixel(plotWidth);
        panHeight = ChartFormat.Pixel(Height - bottom);
        rangePlot = panX + " " + plotTop + " " + ChartFormat.Pixel(left + plotWidth) + " " + plotBottom;
    }

    private List<StateTimelineEntry> ReadEntries(TimeZoneInfo zone)
    {
        var tracked = TrackItemChanges && ChartItemWatcher.Notifies<TItem>() && (Items is not ChartRingBuffer<TItem>);
        if ((tracked != watcher.Watching) || (watcher.Take().Count > 0))
        {
            gate.Invalidate();
        }

        if (!gate.Check(Items, LogOf(Items), Row, Start, End, State, zone))
        {
            return entries;
        }

        entries.Clear();
        if (Items is ChartRingBuffer<TItem> buffer)
        {
            buffer.CopyTo(copied);
        }
        else
        {
            copied.Clear();
            if (Items is not null)
            {
                copied.AddRange(Items);
            }
        }

        if (tracked)
        {
            watcher.Reset(copied);
        }
        else
        {
            watcher.Clear();
        }

        if ((Start is null) || (State is null))
        {
            return entries;
        }

        for (var i = 0; i < copied.Count; i++)
        {
            var item = copied[i];
            var (text, number) = StateTimelineLayout.ReadState(State(item));
            long? end = End?.Invoke(item) is { } value ? ChartTime.ToUtcTicks(value, zone) : null;
            entries.Add(new StateTimelineEntry(i, Row?.Invoke(item), ChartTime.ToUtcTicks(Start(item), zone), end, text, number));
        }

        return entries;
    }

    private long TimeAt(double pixel) =>
        drawnStart + (long)Math.Round((Math.Clamp(pixel, drawnLeft, drawnLeft + drawnWidth) - drawnLeft) / drawnWidth * (drawnEnd - drawnStart));

    private static long ToLocal(long utcTicks, TimeZoneInfo zone) => ChartTime.ToZoneTicks(Math.Clamp(utcTicks, 0, DateTime.MaxValue.Ticks), zone);

    private (long Start, long End) ResolveRange(TimeZoneInfo zone)
    {
        long? minimum = null;
        long? maximum = null;
        foreach (var segment in layout.Segments)
        {
            var last = segment.End ?? segment.Start;
            minimum = Math.Min(minimum ?? segment.Start, segment.Start);
            maximum = Math.Max(maximum ?? last, last);
        }

        var (low, high) = ChartTime.FixedEnds(Minimum, Maximum, zone);
        if ((low ?? minimum) is not { } start)
        {
            return (0, 0);
        }

        var end = high ?? maximum ?? start;
        if (end <= start)
        {
            if (high is null)
            {
                end = start + TimeSpan.TicksPerSecond;
            }
            else
            {
                start = end - TimeSpan.TicksPerSecond;
            }
        }

        return (start, end);
    }

    private double MeasureRowLabels()
    {
        if (!layout.HasRowNames)
        {
            return 0;
        }

        var widest = 0d;
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var i = 0; i < layout.RowNames.Count; i++)
        {
            widest = Math.Max(widest, ChartText.Measure(layout.RowNames[i], LabelFontSize));
        }

        return Math.Min(widest, Width * LabelWidthRatio);
    }

    private void ArrangeAxis(long start, long end, double left, double plotWidth, CultureInfo culture, bool dayFirst, TimeZoneInfo zone)
    {
        var span = (double)(end - start);
        var divisions = TickGenerator.GetMaxDivisions(plotWidth, TickGenerator.HorizontalLabelSpacing, null);
        var widths = new TimeLabelWidths(8 * LabelCharWidth, 5 * LabelCharWidth, 5 * LabelCharWidth, 7 * LabelCharWidth);
        var interval = TickGenerator.SelectTimeInterval(span, plotWidth, divisions, LabelGap, widths);
        TickGenerator.ZoneTime(Math.Clamp(start, 0, DateTime.MaxValue.Ticks), Math.Clamp(end, 0, DateTime.MaxValue.Ticks), zone, interval, culture.DateTimeFormat.FirstDayOfWeek, ticks, zoneTicks, offsetChanges);
        foreach (var tick in zoneTicks)
        {
            var x = ChartFormat.Pixel(left + ((tick.Utc - start) / span * plotWidth));
            gridLines.Add(x);
            axisLabels.Add(new AxisLabel(x, ChartDateTime.FromTicks(tick.Local).ToString(interval.GetTickFormat(tick, dayFirst), CultureInfo.InvariantCulture)));
        }
    }

    private void ArrangeBands(long start, long end, double left, double plotWidth, double rowHeight, double pitch, bool dayFirst, TimeZoneInfo zone)
    {
        var span = (double)(end - start);
        var right = left + plotWidth;
        var precision = GetTimePrecision(end, zone);
        var spansYears = ChartDateTime.YearOf(ToLocal(start, zone)) != ChartDateTime.YearOf(ToLocal(end, zone));
        var format = spansYears ? TimeInterval.GetYearTrackingFormat(precision, dayFirst) : TimeInterval.GetTrackingFormat(precision, DayOf(start, zone) != DayOf(end, zone), dayFirst);
        var dayFormat = spansYears ? format : TimeInterval.GetTrackingFormat(precision, true, dayFirst);
        var hover = TrackballMode == ChartTrackballMode.Hover;
        foreach (var segment in layout.Segments)
        {
            var segmentEnd = segment.End is { } last ? Math.Min(last, end) : end;
            var from = Math.Round(Math.Max(left + ((segment.Start - start) / span * plotWidth), left));
            var to = Math.Round(Math.Min(left + ((segmentEnd - start) / span * plotWidth), right));
            if ((to <= left) || (from >= right))
            {
                if (Selectable)
                {
                    bandAreas.Add(default);
                }

                continue;
            }

            var top = Math.Round(Padding + (segment.Row * pitch));
            var height = Math.Max(1, Math.Round(Padding + (segment.Row * pitch) + rowHeight) - top);
            var width = Math.Max(1, to - from);
            if (Selectable)
            {
                bandAreas.Add(new BandArea(from, top, width, height));
            }

            var state = layout.States[segment.State];
            string? tip = null;
            if (hover)
            {
                var bandFormat = DayOf(segment.Start, zone) != DayOf(segmentEnd, zone) ? dayFormat : format;
                var title = FormatTime(ToLocal(segment.Start, zone), bandFormat) + " – " + FormatTime(ToLocal(segmentEnd, zone), bandFormat);
                tipRows.Clear();
                tipRows.Add(new ChartTipRow(state.Color, layout.RowNames[segment.Row], state.Text));
                tipRows.Add(new ChartTipRow(null, null, StateTimelineLayout.FormatDuration(segmentEnd - segment.Start)));
                tip = ChartTip.Create(title, tipRows, key: Pinnable ? String.Create(CultureInfo.InvariantCulture, $"{segment.Start} {layout.RowNames[segment.Row]}") : null);
            }

            bands.Add(new BandView(ChartFormat.Pixel(from), ChartFormat.Pixel(top), ChartFormat.Pixel(width), ChartFormat.Pixel(height), state.Color, lineWidth is null ? null : state.Color, tip));
            AddBandText(state, from, width, top + (height / 2));
        }
    }

    private static string FormatTime(long ticks, string format) =>
        new DateTime(Math.Clamp(ticks, 0, DateTime.MaxValue.Ticks)).ToString(format, CultureInfo.InvariantCulture);

    private static long DayOf(long utcTicks, TimeZoneInfo zone) => ToLocal(utcTicks, zone) / TimeSpan.TicksPerDay;

    private TimeLabelPrecision GetTimePrecision(long end, TimeZoneInfo zone)
    {
        times.Clear();
        var daily = true;
        // ReSharper disable once ForCanBeConvertedToForeach
        for (var i = 0; i < layout.Segments.Count; i++)
        {
            var segment = layout.Segments[i];
            Add(segment.Start);
            if (segment.End is { } last)
            {
                Add(Math.Min(last, end));
            }
        }

        return TimeInterval.GetValuePrecision(CollectionsMarshal.AsSpan(times), TimeLabelPrecision.Month);

        void Add(long utcTicks)
        {
            var local = ToLocal(utcTicks, zone);
            var time = local % TimeSpan.TicksPerDay;
            if (daily && (time != 0))
            {
                daily = ChartTime.StartsDay(utcTicks, zone);
                local -= daily ? time : 0;
            }

            times.Add(local);
        }
    }

    private void AddBandText(in StateTimelineState state, double from, double width, double middle)
    {
        if ((ShowValue == ChartVisibilityMode.Never) || (state.Text.Length == 0))
        {
            return;
        }

        var inset = Math.Max(LineWidth, 0) + TextPadding;
        var available = width - (inset * 2);
        if (available <= 0)
        {
            return;
        }

        var head = state.Text[..Math.Min(MinCharacters, state.Text.Length)];
        if ((ShowValue == ChartVisibilityMode.Auto) && (ChartText.Measure(head, TextFontSize) > available))
        {
            return;
        }

        var text = ChartText.Truncate(state.Text, TextFontSize, available);
        var (x, anchor) = AlignValue switch
        {
            ChartValueAlignment.Center => (from + (width / 2), "middle"),
            ChartValueAlignment.Right => (from + width - inset, "end"),
            _ => (from + inset, "start")
        };
        bandTexts.Add(new BandText(ChartFormat.Pixel(x), ChartFormat.Pixel(middle), anchor, text, ChartColor.Contrast(state.Color)));
    }

    private void ArrangeRowLabels(double labelWidth, double rowHeight, double pitch)
    {
        if (!(labelWidth > 0))
        {
            return;
        }

        var height = ChartText.LineHeight(LabelFontSize);
        extents.Clear();
        for (var row = 0; row < layout.RowNames.Count; row++)
        {
            var center = Padding + (row * pitch) + (rowHeight / 2);
            extents.Add(new LabelExtent(center - (height / 2), center + (height / 2)));
        }

        LabelThinning.Select(extents, 0, Int32.MaxValue, selected);
        foreach (var row in selected)
        {
            var center = Padding + (row * pitch) + (rowHeight / 2);
            rowLabels.Add(new RowLabel(ChartFormat.Pixel(Padding), ChartFormat.Pixel(center), ChartText.Truncate(layout.RowNames[row] ?? string.Empty, LabelFontSize, labelWidth)));
        }
    }

    private readonly record struct BandView(string X, string Y, string Width, string Height, string Color, string? Stroke, string? Tip);

    private readonly record struct BandArea(double X, double Y, double Width, double Height);

    private readonly record struct BandText(string X, string Y, string Anchor, string Text, string Color);

    private readonly record struct FrameView(int Id, string X, string Y, string Width, string Height);

    private readonly record struct RowLabel(string X, string Y, string Text);
}
