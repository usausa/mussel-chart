namespace MusselChart.Internal;

using System.Globalization;

internal readonly record struct HeatmapEntry(string? Row, string? Column, DateTime? Date, double Value);

internal readonly record struct HeatmapLabel(string Text, double X, double Y, string Anchor);

internal readonly record struct HeatmapRect(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;

    public double Bottom => Y + Height;
}

internal sealed record HeatmapLayoutOptions
{
    public ChartHeatmapLayoutMode LayoutMode { get; init; }

    public double? Minimum { get; init; }

    public double? Maximum { get; init; }

    public double CellGap { get; init; } = 1;

    public bool LegendVisible { get; init; } = true;

    public ChartLegendPosition LegendPosition { get; init; } = ChartLegendPosition.Bottom;

    public bool HasRows { get; init; }

    public string? ValueFormat { get; init; }

    public Func<double, string>? ValueFormatter { get; init; }

    public CultureInfo Culture { get; init; } = CultureInfo.InvariantCulture;
}

internal sealed class HeatmapLayout
{
    public const int DaysPerWeek = 7;

    public const double LabelFontSize = 11;

    private const double Padding = 8;

    private const int MaxWeeks = 1000;

    private const double LegendGap = 8;

    private const double LabelGap = 4;

    private const double LabelSpacing = 8;

    private const double ScaleThickness = 9;

    private const double ScaleLabelGap = 2;

    private const double ScaleLabelSpacing = 36;

    private const double ScaleVerticalSpacing = 20;

    private const double LabelWidthRatio = 1d / 3;

    private readonly Dictionary<string, int> rowIndexes = new(StringComparer.Ordinal);

    private readonly Dictionary<string, int> columnIndexes = new(StringComparer.Ordinal);

    private readonly List<string?> rowNames = [];

    private readonly List<string?> columnNames = [];

    private readonly List<HeatmapLabel> rowLabels = [];

    private readonly List<HeatmapLabel> columnLabels = [];

    private readonly List<HeatmapLabel> scaleLabels = [];

    private readonly List<HeatmapLabel> labelCandidates = [];

    private readonly List<LabelExtent> labelExtents = [];

    private readonly List<int> selectedLabels = [];

    private readonly List<(string Text, double X, double Width)> monthCandidates = [];

    private readonly List<string> scaleTexts = [];

    private double[] values = [];

    private bool[] present = [];

    private int[] sources = [];

    private double cellGap;

    private int scaleCount;

    private int firstDay;

    private DayOfWeek firstDayOfWeek;

    private HeatmapLayoutOptions options = new();

    private CultureInfo? monthCulture;

    private DateTimeFormatInfo monthFormat = DateTimeFormatInfo.InvariantInfo;

    private HeatmapRect bounds;

    private HeatmapRect plotBounds;

    private static double LabelHeight => ChartText.LineHeight(LabelFontSize);

    public int RowCount { get; private set; }

    public int ColumnCount { get; private set; }

    public int CellCount => RowCount * ColumnCount;

    public HeatmapRect GridBounds { get; private set; }

    public HeatmapRect ScaleBounds { get; private set; }

    public double CellWidth { get; private set; }

    public double CellHeight { get; private set; }

    public double Minimum { get; private set; }

    public double Maximum { get; private set; } = 1;

    public bool HasValues { get; private set; }

    public bool ShowsScale { get; private set; }

    public bool IsScaleVertical { get; private set; }

    public DateTime CalendarStart { get; private set; }

    public IReadOnlyList<HeatmapLabel> RowLabels => rowLabels;

    public IReadOnlyList<HeatmapLabel> ColumnLabels => columnLabels;

    public IReadOnlyList<HeatmapLabel> ScaleLabels => scaleLabels;

    public double GetValue(int cell) => values[cell];

    public bool IsPresent(int cell) => present[cell];

    public int GetRow(int cell) => cell / ColumnCount;

    public int GetColumn(int cell) => cell % ColumnCount;

    public DateTime GetDate(int cell) => CalendarStart.AddDays((GetColumn(cell) * DaysPerWeek) + GetRow(cell));

    public int FindCell(double x, double y)
    {
        if ((CellCount == 0) || !(CellWidth > 0) || !(CellHeight > 0))
        {
            return -1;
        }

        var column = Math.Floor((x - GridBounds.X) / CellWidth);
        var row = Math.Floor((y - GridBounds.Y) / CellHeight);
        if (!(column >= 0) || (column >= ColumnCount) || !(row >= 0) || (row >= RowCount))
        {
            return -1;
        }

        var cell = ((int)row * ColumnCount) + (int)column;
        return present[cell] && (sources[cell] >= 0) && Double.IsFinite(values[cell]) ? cell : -1;
    }

    public int GetSource(int cell) => sources[cell];

    public int FindSourceCell(int source)
    {
        if (source < 0)
        {
            return -1;
        }

        for (var cell = 0; cell < CellCount; cell++)
        {
            if ((sources[cell] == source) && present[cell])
            {
                return cell;
            }
        }

        return -1;
    }

    public string FormatValue(double value) => ChartFormat.Value(value, options.ValueFormat, options.ValueFormatter, options.Culture);

    public string GetCellText(int cell)
    {
        var culture = options.Culture;
        if (options.LayoutMode == ChartHeatmapLayoutMode.Calendar)
        {
            var date = GetDate(cell);
            var format = GetMonthFormat(culture);
            return date.ToString("d", format) + " (" + format.GetAbbreviatedDayName(date.DayOfWeek) + ")";
        }

        var row = rowNames[GetRow(cell)];
        var column = columnNames[GetColumn(cell)];
        if (String.IsNullOrEmpty(row))
        {
            return column ?? string.Empty;
        }

        return String.IsNullOrEmpty(column) ? row : row + " " + column;
    }

    public HeatmapRect GetCellRect(int cell)
    {
        var column = GetColumn(cell);
        var row = GetRow(cell);
        var gap = Math.Round(cellGap);
        var left = Math.Round(GridBounds.X + (column * CellWidth));
        var top = Math.Round(GridBounds.Y + (row * CellHeight));
        var right = Math.Max(left + 1, Math.Round(GridBounds.X + ((column + 1) * CellWidth)) - gap);
        var bottom = Math.Max(top + 1, Math.Round(GridBounds.Y + ((row + 1) * CellHeight)) - gap);
        return new HeatmapRect(left, top, right - left, bottom - top);
    }

    public void Update(double width, double height, HeatmapLayoutOptions layoutOptions, List<HeatmapEntry> entries)
    {
        options = layoutOptions;
        cellGap = Math.Max(layoutOptions.CellGap, 0);
        bounds = new HeatmapRect(Padding, Padding, Math.Max(0, width - (Padding * 2)), Math.Max(0, height - (Padding * 2)));
        if (options.LayoutMode == ChartHeatmapLayoutMode.Calendar)
        {
            BuildCalendar(entries);
        }
        else
        {
            BuildMatrix(entries);
        }

        ResolveRange();
        scaleCount = 0;
        PlaceScale(MeasureScaleEnds(Math.Max(2, (int)Math.Floor(bounds.Height / (LabelHeight + ScaleVerticalSpacing)))));
        PlaceCells();
        if (ShowsScale && IsScaleVertical && (CellCount > 0) && ((Maximum / 2) - (Minimum / 2) > 0))
        {
            scaleCount = ChooseScaleCount(Math.Max(0, GridBounds.Height - cellGap));
            CreateScaleTexts(scaleCount);
            PlaceScale(MeasureScaleTexts());
            PlaceCells();
        }

        PlaceScaleLabels();
    }

    private static int GetIndex(string? name, Dictionary<string, int> indexes, List<string?> names)
    {
        var key = name ?? string.Empty;
        if (!indexes.TryGetValue(key, out var index))
        {
            index = names.Count;
            indexes.Add(key, index);
            names.Add(name);
        }

        return index;
    }

    private void Allocate(bool filled)
    {
        var size = CellCount;
        if (values.Length < size)
        {
            values = new double[size];
            present = new bool[size];
            sources = new int[size];
        }

        Array.Fill(values, Double.NaN, 0, size);
        Array.Fill(present, filled, 0, size);
        Array.Fill(sources, -1, 0, size);
    }

    private void Clear()
    {
        rowIndexes.Clear();
        columnIndexes.Clear();
        rowNames.Clear();
        columnNames.Clear();
        RowCount = 0;
        ColumnCount = 0;
    }

    private void BuildMatrix(List<HeatmapEntry> entries)
    {
        Clear();
        foreach (var entry in entries)
        {
            GetIndex(entry.Column, columnIndexes, columnNames);
        }

        if (options.HasRows)
        {
            foreach (var entry in entries)
            {
                GetIndex(entry.Row, rowIndexes, rowNames);
            }
        }
        else if (columnNames.Count > 0)
        {
            rowNames.Add(null);
        }

        if ((long)rowNames.Count * columnNames.Count > Int32.MaxValue)
        {
            Clear();
        }

        RowCount = rowNames.Count;
        ColumnCount = columnNames.Count;
        Allocate(true);
        if (CellCount == 0)
        {
            return;
        }

        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            var column = GetIndex(entry.Column, columnIndexes, columnNames);
            var cell = ((options.HasRows ? GetIndex(entry.Row, rowIndexes, rowNames) : 0) * ColumnCount) + column;
            if (sources[cell] < 0)
            {
                sources[cell] = i;
                values[cell] = entry.Value;
            }
        }
    }

    private void BuildCalendar(List<HeatmapEntry> entries)
    {
        Clear();
        firstDayOfWeek = options.Culture.DateTimeFormat.FirstDayOfWeek;
        var first = DateTime.MaxValue;
        var last = DateTime.MinValue;
        foreach (var entry in entries)
        {
            if (entry.Date is { } value)
            {
                var date = value.Date;
                first = date < first ? date : first;
                last = date > last ? date : last;
            }
        }

        if ((first > last) || (last.Ticks < TimeSpan.TicksPerDay * DaysPerWeek * MaxWeeks))
        {
            Allocate(false);
            return;
        }

        var oldest = last.AddDays(-GetWeekOffset(last) - (DaysPerWeek * (MaxWeeks - 1)));
        CalendarStart = first < oldest ? oldest : first.AddDays(-GetWeekOffset(first));
        firstDay = Math.Max(0, (first - CalendarStart).Days);
        var end = (last - CalendarStart).Days;
        RowCount = DaysPerWeek;
        ColumnCount = (end / DaysPerWeek) + 1;
        Allocate(false);
        for (var day = firstDay; day <= end; day++)
        {
            present[GetCalendarCell(day)] = true;
        }

        for (var i = 0; i < entries.Count; i++)
        {
            if (entries[i].Date is not { } value)
            {
                continue;
            }

            var day = (value.Date - CalendarStart).Days;
            if (day < firstDay)
            {
                continue;
            }

            var cell = GetCalendarCell(day);
            if (sources[cell] < 0)
            {
                sources[cell] = i;
                values[cell] = entries[i].Value;
            }
        }

        for (var r = 0; r < DaysPerWeek; r++)
        {
            rowNames.Add(options.Culture.DateTimeFormat.GetAbbreviatedDayName(GetDayOfWeek(r)));
        }

        for (var c = 0; c < ColumnCount; c++)
        {
            columnNames.Add(null);
        }
    }

    private int GetWeekOffset(DateTime date) => ((int)date.DayOfWeek - (int)firstDayOfWeek + DaysPerWeek) % DaysPerWeek;

    private int GetCalendarCell(int day) => ((day % DaysPerWeek) * ColumnCount) + (day / DaysPerWeek);

    private DayOfWeek GetDayOfWeek(int row) => (DayOfWeek)(((int)firstDayOfWeek + row) % DaysPerWeek);

    private void ResolveRange()
    {
        var minimum = Double.NaN;
        var maximum = Double.NaN;
        var size = CellCount;
        for (var i = 0; i < size; i++)
        {
            var value = values[i];
            if (present[i] && Double.IsFinite(value))
            {
                minimum = Double.IsNaN(minimum) ? value : Math.Min(minimum, value);
                maximum = Double.IsNaN(maximum) ? value : Math.Max(maximum, value);
            }
        }

        HasValues = !Double.IsNaN(minimum);
        var (fixedMinimum, fixedMaximum) = ChartRange.FixedEnds(options.Minimum, options.Maximum);
        Minimum = fixedMinimum ?? (HasValues ? minimum : 0);
        Maximum = fixedMaximum ?? (HasValues ? maximum : 1);
        if ((Maximum <= Minimum) && ((fixedMinimum is null) != (fixedMaximum is null)))
        {
            if (fixedMaximum is null)
            {
                Maximum = ChartRange.Above(Minimum);
            }
            else
            {
                Minimum = ChartRange.Below(Maximum);
            }
        }
    }

    private void PlaceCells()
    {
        if (options.LayoutMode == ChartHeatmapLayoutMode.Calendar)
        {
            PlaceCalendar();
        }
        else
        {
            PlaceMatrix();
        }
    }

    private void PlaceScale(double labelWidth)
    {
        var area = bounds;
        plotBounds = area;
        ScaleBounds = default;
        IsScaleVertical = options.LegendPosition is ChartLegendPosition.Left or ChartLegendPosition.Right;
        ShowsScale = options.LegendVisible && HasValues;
        if (!ShowsScale)
        {
            return;
        }

        if (!IsScaleVertical)
        {
            var height = ScaleThickness + ScaleLabelGap + LabelHeight;
            var top = options.LegendPosition == ChartLegendPosition.Top;
            var used = Math.Min(area.Height, height + LegendGap);
            plotBounds = new HeatmapRect(area.X, top ? area.Y + used : area.Y, area.Width, area.Height - used);
            ScaleBounds = new HeatmapRect(area.X, top ? area.Y : area.Bottom - height, area.Width, ScaleThickness);
            return;
        }

        var width = ScaleThickness + LabelGap + labelWidth;
        if (area.Width - width - LegendGap < width * 2)
        {
            ShowsScale = false;
            return;
        }

        var left = options.LegendPosition == ChartLegendPosition.Left;
        plotBounds = new HeatmapRect(left ? area.X + width + LegendGap : area.X, area.Y, area.Width - width - LegendGap, area.Height);
        ScaleBounds = new HeatmapRect(left ? area.X : area.Right - width, area.Y, ScaleThickness, area.Height);
    }

    private void PlaceMatrix()
    {
        rowLabels.Clear();
        columnLabels.Clear();
        GridBounds = default;
        CellWidth = 0;
        CellHeight = 0;
        if (CellCount == 0)
        {
            return;
        }

        var area = plotBounds;
        var maxWidth = bounds.Width * LabelWidthRatio;
        var rowWidth = 0d;
        foreach (var name in rowNames)
        {
            if (name is not null)
            {
                rowWidth = Math.Max(rowWidth, Math.Min(ChartText.Measure(name, LabelFontSize), maxWidth));
            }
        }

        var named = columnNames.Exists(static x => !String.IsNullOrEmpty(x));
        var left = area.X + (rowWidth > 0 ? rowWidth + LabelGap : 0);
        var bottom = area.Bottom - (named ? LabelHeight + LabelGap : 0);
        CellWidth = Math.Max(0, area.Right - left) / ColumnCount;
        CellHeight = Math.Max(0, bottom - area.Y) / RowCount;
        GridBounds = new HeatmapRect(left, area.Y, CellWidth * ColumnCount, CellHeight * RowCount);
        if (rowWidth > 0)
        {
            PlaceRowLabels(maxWidth);
        }

        if (named)
        {
            PlaceColumnLabels();
        }
    }

    private void PlaceRowLabels(double maxWidth)
    {
        labelCandidates.Clear();
        labelExtents.Clear();
        for (var r = 0; r < RowCount; r++)
        {
            if (rowNames[r] is { } name)
            {
                var center = GridBounds.Y + (r * CellHeight) + ((CellHeight - cellGap) / 2);
                labelCandidates.Add(new HeatmapLabel(ChartText.Truncate(name, LabelFontSize, maxWidth), GridBounds.X - LabelGap, center, "end"));
                labelExtents.Add(new LabelExtent(center - (LabelHeight / 2), center + (LabelHeight / 2)));
            }
        }

        SelectLabels(rowLabels);
    }

    private void PlaceColumnLabels()
    {
        labelCandidates.Clear();
        labelExtents.Clear();
        for (var c = 0; c < ColumnCount; c++)
        {
            if (columnNames[c] is not { } name)
            {
                continue;
            }

            var labelWidth = ChartText.Measure(name, LabelFontSize);
            var center = GridBounds.X + (c * CellWidth) + ((CellWidth - cellGap) / 2);
            var x = Math.Clamp(center - (labelWidth / 2), bounds.X, Math.Max(bounds.X, bounds.Right - labelWidth));
            labelCandidates.Add(new HeatmapLabel(name, x + (labelWidth / 2), GridBounds.Bottom + LabelGap + (LabelHeight / 2), "middle"));
            labelExtents.Add(new LabelExtent(x, x + labelWidth));
        }

        SelectLabels(columnLabels);
    }

    private void SelectLabels(List<HeatmapLabel> destination)
    {
        LabelThinning.Select(labelExtents, LabelSpacing, Int32.MaxValue, selectedLabels);
        foreach (var index in selectedLabels)
        {
            destination.Add(labelCandidates[index]);
        }
    }

    private void PlaceCalendar()
    {
        rowLabels.Clear();
        columnLabels.Clear();
        GridBounds = default;
        CellWidth = 0;
        CellHeight = 0;
        if (CellCount == 0)
        {
            return;
        }

        var area = plotBounds;
        var weekdayWidth = 0d;
        for (var r = 0; r < DaysPerWeek; r++)
        {
            if (IsLabeledDay(r))
            {
                weekdayWidth = Math.Max(weekdayWidth, ChartText.Measure(rowNames[r], LabelFontSize));
            }
        }

        var labelsWidth = weekdayWidth > 0 ? weekdayWidth + LabelGap : 0;
        var monthHeight = LabelHeight + LabelGap;
        var pitch = Math.Max(0, Math.Min((area.Width - labelsWidth) / ColumnCount, (area.Height - monthHeight) / DaysPerWeek));
        var blockWidth = labelsWidth + (pitch * ColumnCount);
        var blockHeight = monthHeight + (pitch * DaysPerWeek);
        var x = area.X + Math.Max(0, (area.Width - blockWidth) / 2);
        var y = area.Y + Math.Max(0, (area.Height - blockHeight) / 2);
        if (ShowsScale && IsScaleVertical)
        {
            var reserved = bounds.Width - area.Width;
            var start = bounds.X + Math.Max(0, (bounds.Width - blockWidth - reserved) / 2);
            var left = ScaleBounds.X < area.X;
            x = left ? start + reserved : start;
            ScaleBounds = ScaleBounds with { X = left ? start : x + blockWidth + LegendGap };
        }
        else if (ShowsScale)
        {
            var reserved = bounds.Height - area.Height;
            var start = bounds.Y + Math.Max(0, (bounds.Height - blockHeight - reserved) / 2);
            var top = ScaleBounds.Y < area.Y;
            y = top ? start + reserved : start;
            ScaleBounds = ScaleBounds with { Y = top ? start : y + blockHeight + LegendGap };
        }

        CellWidth = pitch;
        CellHeight = pitch;
        GridBounds = new HeatmapRect(x + labelsWidth, y + monthHeight, pitch * ColumnCount, pitch * DaysPerWeek);
        if ((weekdayWidth > 0) && (pitch * 2 >= LabelHeight))
        {
            for (var r = 0; r < DaysPerWeek; r++)
            {
                if (IsLabeledDay(r))
                {
                    var center = GridBounds.Y + (r * pitch) + ((pitch - cellGap) / 2);
                    rowLabels.Add(new HeatmapLabel(rowNames[r]!, GridBounds.X - LabelGap, center, "end"));
                }
            }
        }

        PlaceMonthLabels(y);
    }

    private bool IsLabeledDay(int row) => GetDayOfWeek(row) is DayOfWeek.Monday or DayOfWeek.Wednesday or DayOfWeek.Friday;

    private void PlaceMonthLabels(double top)
    {
        monthCandidates.Clear();
        var previous = -1;
        for (var c = 0; c < ColumnCount; c++)
        {
            var date = CalendarStart.AddDays(Math.Max(c * DaysPerWeek, firstDay));
            var month = (date.Year * 12) + date.Month;
            if (month == previous)
            {
                continue;
            }

            previous = month;
            var text = GetMonthFormat(options.Culture).GetAbbreviatedMonthName(date.Month);
            monthCandidates.Add((text, GridBounds.X + (c * CellWidth), ChartText.Measure(text, LabelFontSize)));
        }

        for (var i = 0; i < monthCandidates.Count; i++)
        {
            var (text, x, width) = monthCandidates[i];
            var limit = i < monthCandidates.Count - 1 ? monthCandidates[i + 1].X - LabelSpacing : bounds.Right;
            if (x + width <= limit)
            {
                columnLabels.Add(new HeatmapLabel(text, x, top + (LabelHeight / 2), "start"));
            }
        }
    }

    private void PlaceScaleLabels()
    {
        scaleLabels.Clear();
        if (!ShowsScale || (CellCount == 0))
        {
            ShowsScale = false;
            return;
        }

        ScaleBounds = IsScaleVertical
            ? ScaleBounds with { Y = GridBounds.Y, Height = Math.Max(0, GridBounds.Height - cellGap) }
            : ScaleBounds with { X = GridBounds.X, Width = Math.Max(0, GridBounds.Width - cellGap) };
        var length = IsScaleVertical ? ScaleBounds.Height : ScaleBounds.Width;
        if (!(length > 0))
        {
            return;
        }

        var span = (Maximum / 2) - (Minimum / 2);
        var count = 1;
        if (span > 0)
        {
            count = scaleCount > 0 ? scaleCount : ChooseScaleCount(length);
            CreateScaleTexts(count);
        }
        else
        {
            scaleTexts.Clear();
            scaleTexts.Add(FormatValue(Minimum));
        }

        for (var i = 0; i < count; i++)
        {
            var ratio = count > 1 ? ((GetScaleValue(i, count) / 2) - (Minimum / 2)) / span : 0;
            var edge = i == 0 ? "start" : i == count - 1 ? "end" : "middle";
            scaleLabels.Add(IsScaleVertical
                ? new HeatmapLabel(scaleTexts[i], ScaleBounds.Right + LabelGap, ScaleBounds.Bottom - (ratio * length) - (i == 0 ? LabelHeight / 2 : i == count - 1 ? -LabelHeight / 2 : 0), "start")
                : new HeatmapLabel(scaleTexts[i], ScaleBounds.X + (ratio * length), ScaleBounds.Bottom + ScaleLabelGap + (LabelHeight / 2), edge));
        }
    }

    private double GetScaleValue(int index, int count)
    {
        var share = (double)index / (count - 1);
        var value = (Minimum * (1 - share)) + (Maximum * share);
        if (Double.IsInteger(Minimum) && Double.IsInteger(Maximum))
        {
            return Math.Floor(value + 0.5);
        }

        return (index > 0) && (index < count - 1) && (Math.Abs(value) <= ((Maximum / 2) - (Minimum / 2)) * NiceScale.Tolerance) ? 0 : value;
    }

    private void CreateScaleTexts(int count)
    {
        scaleTexts.Clear();
        var step = GetScaleStep(count);
        var exponent = NeedsScaleExponent(count);
        for (var i = 0; i < count; i++)
        {
            scaleTexts.Add(FormatScaleValue(GetScaleValue(i, count), step, exponent));
        }
    }

    private bool NeedsScaleExponent(int count)
    {
        for (var i = 0; i < count; i++)
        {
            if (CompactNumberFormat.NeedsExponent(GetScaleValue(i, count)))
            {
                return true;
            }
        }

        return false;
    }

    private double GetScaleStep(int count) => (Maximum - Minimum) / (count - 1);

    private string FormatScaleValue(double value, double step, bool exponent) => ChartFormat.ScaleValue(value, step, exponent, options.ValueFormat, options.ValueFormatter, options.Culture);

    private double MeasureScaleEnds(int count)
    {
        var step = GetScaleStep(count);
        var exponent = NeedsScaleExponent(count);
        return Math.Max(ChartText.Measure(FormatScaleValue(Minimum, step, exponent), LabelFontSize), ChartText.Measure(FormatScaleValue(Maximum, step, exponent), LabelFontSize));
    }

    private double MeasureScaleTexts()
    {
        var widest = 0d;
        foreach (var text in scaleTexts)
        {
            widest = Math.Max(widest, ChartText.Measure(text, LabelFontSize));
        }

        return widest;
    }

    private int ChooseScaleCount(double length)
    {
        var widest = Math.Max(ChartText.Measure(FormatValue(Minimum), LabelFontSize), ChartText.Measure(FormatValue(Maximum), LabelFontSize));
        var count = Math.Max(2, (int)Math.Floor(length / (IsScaleVertical ? LabelHeight + ScaleVerticalSpacing : widest + ScaleLabelSpacing)));
        while ((count > 2) && !FitsScale(count, length))
        {
            count--;
        }

        return count;
    }

    private bool FitsScale(int count, double length)
    {
        CreateScaleTexts(count);
        var widest = 0d;
        for (var i = 0; i < count; i++)
        {
            widest = Math.Max(widest, ChartText.Measure(scaleTexts[i], LabelFontSize));
            for (var j = 0; j < i; j++)
            {
                if (String.Equals(scaleTexts[i], scaleTexts[j], StringComparison.Ordinal))
                {
                    return false;
                }
            }
        }

        return count * (IsScaleVertical ? LabelHeight + ScaleVerticalSpacing : widest + ScaleLabelSpacing) <= length;
    }

    private DateTimeFormatInfo GetMonthFormat(CultureInfo culture)
    {
        if (ReferenceEquals(culture, monthCulture))
        {
            return monthFormat;
        }

        monthCulture = culture;
        var format = culture.DateTimeFormat;
        if ((format.Calendar is not GregorianCalendar) && (culture.OptionalCalendars.OfType<GregorianCalendar>().FirstOrDefault() is { } gregorian))
        {
            format = (DateTimeFormatInfo)format.Clone();
            format.Calendar = gregorian;
        }

        monthFormat = format;
        return format;
    }
}
