namespace MusselChart.Internal;

using System.Globalization;
using System.Runtime.InteropServices;

internal sealed record PieLayoutOptions
{
    public double InnerRadius { get; init; } = 0.6;

    public double StartAngle { get; init; }

    public double SweepAngle { get; init; } = 360;

    public double Gap { get; init; } = 2;

    public ChartSortMode SortMode { get; init; }

    public int MaxSlices { get; init; } = 8;

    public double OthersThreshold { get; init; }

    public string OthersLabel { get; init; } = "Other";

    public ChartPieLabelsMode LabelsMode { get; init; }

    public ChartPieLabelContent LabelContent { get; init; }

    public ChartCenterValueMode CenterValueMode { get; init; }

    public double? CenterValue { get; init; }

    public string? CenterLabel { get; init; }

    public string? ValueFormat { get; init; }

    public Func<double, string>? ValueFormatter { get; init; }

    public string? CenterValueFormat { get; init; }

    public Func<double, string>? CenterValueFormatter { get; init; }

    public IReadOnlySet<string>? HiddenLabels { get; init; }

    public double Explode { get; init; }

    public IReadOnlyList<int> Selected { get; init; } = [];

    public CultureInfo Culture { get; init; } = CultureInfo.InvariantCulture;
}

internal sealed record PieSlice(int DataIndex, double Value, double Start, double End, int Rank, string? Color, string? Label, string PercentText, string ValueText, string? LabelText, double LabelWidth)
{
    public bool IsOthers => DataIndex < 0;
}

internal readonly record struct PieOutsideLabel(PieSlice Slice, double X, double Y, double EdgeX, double EdgeY, double ElbowX, double ElbowY, double EndX, bool Right);

internal sealed class PieLayout
{
    public const double DataLabelFontSize = 11;

    private const double Padding = 8;

    private const double LabelRadius = 0.62;

    private const double LabelPadding = 2;

    private const double OutsideLineLength = 8;

    private const double OutsideLineRun = 8;

    private const double OutsideTextGap = 4;

    private const double OutsideLabelGap = 2;

    private const double MinOutsideRadiusRatio = 0.5;

    private const double MinExtent = 1e-6;

    private const double Tolerance = 1e-6;

    private const string HiddenPercentText = "-";

    private readonly List<PieSlice> slices = [];

    private readonly List<PieSlice> hiddenSlices = [];

    private readonly List<PieSlice> legendSlices = [];

    private readonly List<PieSlice> selectedSlices = [];

    private readonly List<PieOutsideLabel> outsideLabels = [];

    private readonly List<PieCandidate> candidates = [];

    private readonly List<PieCandidate> hiddenCandidates = [];

    private readonly List<PieCandidate> allCandidates = [];

    private readonly List<OutsideCandidate> outsideCandidates = [];

    private int[] ranks = [];

    private PieLayoutOptions options = new();

    private (double X, double Y, double Width, double Height) area;

    public IReadOnlyList<PieSlice> Slices => slices;

    public IReadOnlyList<PieSlice> LegendSlices => legendSlices;

    public IReadOnlyList<PieOutsideLabel> OutsideLabels => outsideLabels;

    public double CenterX { get; private set; }

    public double CenterY { get; private set; }

    public double OuterRadius { get; private set; }

    public double InnerRadius { get; private set; }

    public double Total { get; private set; }

    public ChartCenterText? Center { get; private set; }

    public IReadOnlyList<PieSlice> SelectedSlices => selectedSlices;

    private double StartAngle => options.StartAngle;

    private double SweepAngle => options.SweepAngle;

    private static double LabelHeight => ChartText.LineHeight(DataLabelFontSize);

    public void Update(double width, double height, PieLayoutOptions layoutOptions, IReadOnlyList<ChartEntry> items)
    {
        options = layoutOptions with
        {
            InnerRadius = Math.Clamp(layoutOptions.InnerRadius, 0, 0.95),
            SweepAngle = layoutOptions.SweepAngle > 0 ? Math.Min(layoutOptions.SweepAngle, 360) : 360,
            MaxSlices = Math.Max(layoutOptions.MaxSlices, 1),
            Gap = Math.Max(layoutOptions.Gap, 0)
        };
        var inset = Padding + Math.Max(options.Explode, 0);
        area = (inset, inset, Math.Max(0, width - (inset * 2)), Math.Max(0, height - (inset * 2)));
        BuildSlices(items);
        BuildSelected();
        BuildLegend();
        PlacePie();
        PlaceOutsideLabels();
        PrepareCenter();
    }

    public double GetAngle(double fraction) => StartAngle + (SweepAngle * fraction);

    public string GetPath(PieSlice slice)
    {
        var circle = SweepAngle >= 360;
        var full = circle && (slice.End - slice.Start >= 1 - Tolerance);
        var half = options.Gap / 2;
        var startGap = !full && ((slice.Start > Tolerance) || circle) ? half : 0;
        var endGap = !full && ((slice.End < 1 - Tolerance) || circle) ? half : 0;
        return ChartGeometry.Slice(CenterX, CenterY, OuterRadius, InnerRadius, GetAngle(slice.Start), SweepAngle * (slice.End - slice.Start), startGap, endGap);
    }

    public (double X, double Y) GetOffset(PieSlice slice)
    {
        if (!(options.Explode > 0) || !IsSelected(slice))
        {
            return default;
        }

        var (x, y) = ChartGeometry.GetDirection(GetAngle((slice.Start + slice.End) / 2));
        return (x * options.Explode, y * options.Explode);
    }

    public (double X, double Y) GetAnchor(PieSlice slice)
    {
        var (x, y) = ChartGeometry.GetPoint(CenterX, CenterY, (OuterRadius + InnerRadius) / 2, GetAngle((slice.Start + slice.End) / 2));
        var (dx, dy) = GetOffset(slice);
        return (x + dx, y + dy);
    }

    public PieSlice? HitTest(double x, double y)
    {
        foreach (var selected in selectedSlices)
        {
            var (dx, dy) = GetOffset(selected);
            if (ReferenceEquals(FindSliceAt(x - dx, y - dy), selected))
            {
                return selected;
            }
        }

        var slice = FindSliceAt(x, y);
        return (slice is null) || IsSelected(slice) ? null : slice;
    }

    public (double X, double Y)? GetInsideLabel(PieSlice slice)
    {
        if ((slice.LabelText is null) || (OuterRadius <= 0))
        {
            return null;
        }

        var radius = InnerRadius > 0 ? (OuterRadius + InnerRadius) / 2 : OuterRadius * LabelRadius;
        var (x, y) = ChartGeometry.GetPoint(CenterX, CenterY, radius, GetAngle((slice.Start + slice.End) / 2));
        return FitsSlice(slice, x, y) ? (x, y) : null;
    }

    public PieSlice? FindSelected(int index)
    {
        foreach (var slice in selectedSlices)
        {
            if (slice.DataIndex == index)
            {
                return slice;
            }
        }

        return null;
    }

    private void BuildSelected()
    {
        selectedSlices.Clear();
        foreach (var index in options.Selected)
        {
            foreach (var slice in slices)
            {
                if (slice.DataIndex == index)
                {
                    selectedSlices.Add(slice);
                    break;
                }
            }
        }
    }

    private bool IsSelected(PieSlice slice)
    {
        foreach (var selected in selectedSlices)
        {
            if (ReferenceEquals(selected, slice))
            {
                return true;
            }
        }

        return false;
    }

    private PieSlice? FindSliceAt(double x, double y)
    {
        var dx = x - CenterX;
        var dy = y - CenterY;
        var distance = Math.Sqrt(Square(dx) + Square(dy));
        if ((slices.Count == 0) || (distance < InnerRadius) || (distance > OuterRadius))
        {
            return null;
        }

        var fraction = ChartGeometry.Normalize(ChartGeometry.GetClockAngle(dx, dy) - StartAngle) / SweepAngle;
        if (fraction > 1)
        {
            return null;
        }

        for (var i = 0; i < slices.Count; i++)
        {
            if ((fraction < slices[i].End) || (i == slices.Count - 1))
            {
                return fraction >= slices[i].Start ? slices[i] : null;
            }
        }

        return null;
    }

    private bool FitsSlice(PieSlice slice, double x, double y)
    {
        var startAngle = GetAngle(slice.Start);
        var sweep = SweepAngle * (slice.End - slice.Start);
        var left = x - (slice.LabelWidth / 2);
        var right = x + (slice.LabelWidth / 2);
        var top = y - (LabelHeight / 2);
        var bottom = y + (LabelHeight / 2);
        var nearestX = Math.Clamp(CenterX, left, right);
        var nearestY = Math.Clamp(CenterY, top, bottom);
        if (Math.Sqrt(Square(nearestX - CenterX) + Square(nearestY - CenterY)) < InnerRadius + LabelPadding)
        {
            return false;
        }

        var clearance = (options.Gap / 2) + LabelPadding;
        return IsInside(left, top, startAngle, sweep, clearance) && IsInside(right, top, startAngle, sweep, clearance) && IsInside(left, bottom, startAngle, sweep, clearance) && IsInside(right, bottom, startAngle, sweep, clearance);
    }

    private bool IsInside(double x, double y, double startAngle, double sweep, double clearance)
    {
        var dx = x - CenterX;
        var dy = y - CenterY;
        if (Math.Sqrt(Square(dx) + Square(dy)) > OuterRadius - LabelPadding)
        {
            return false;
        }

        if (sweep >= 360 - Tolerance)
        {
            return true;
        }

        if (ChartGeometry.Normalize(ChartGeometry.GetClockAngle(dx, dy) - startAngle) > sweep)
        {
            return false;
        }

        return (GetRayDistance(dx, dy, startAngle) >= clearance) && (GetRayDistance(dx, dy, startAngle + sweep) >= clearance);
    }

    private static double GetRayDistance(double dx, double dy, double clockAngle)
    {
        var (x, y) = ChartGeometry.GetDirection(clockAngle);
        var along = (dx * x) + (dy * y);
        return along <= 0 ? Math.Sqrt(Square(dx) + Square(dy)) : Math.Abs((dx * y) - (dy * x));
    }

    private static double Square(double value) => value * value;

    private static int LargerFirst(PieCandidate x, PieCandidate y)
    {
        var value = y.Value.CompareTo(x.Value);
        return value != 0 ? value : x.Index.CompareTo(y.Index);
    }

    private static int SmallerFirst(PieCandidate x, PieCandidate y)
    {
        var value = x.Value.CompareTo(y.Value);
        return value != 0 ? value : x.Index.CompareTo(y.Index);
    }

    private static int DataOrder(PieCandidate x, PieCandidate y) => x.Index.CompareTo(y.Index);

    private int CountKept(ReadOnlySpan<PieCandidate> sorted, double total)
    {
        var small = 0;
        if (options.OthersThreshold > 0)
        {
            for (var k = sorted.Length - 1; (k >= 0) && (sorted[k].Value / total < options.OthersThreshold); k--)
            {
                small++;
            }
        }

        var kept = small >= 2 ? sorted.Length - small : sorted.Length;
        var count = kept + (kept < sorted.Length ? 1 : 0);
        return count > options.MaxSlices ? options.MaxSlices - 1 : kept;
    }

    private bool IsHidden(string? label) =>
        (options.HiddenLabels is { Count: > 0 } labels) && !String.IsNullOrEmpty(label) && labels.Contains(label);

    private void BuildSlices(IReadOnlyList<ChartEntry> items)
    {
        slices.Clear();
        hiddenSlices.Clear();
        candidates.Clear();
        hiddenCandidates.Clear();
        var total = 0d;
        for (var i = 0; i < items.Count; i++)
        {
            var value = items[i].Value;
            if (Double.IsFinite(value) && (value > 0))
            {
                if (IsHidden(items[i].Label))
                {
                    hiddenCandidates.Add(new PieCandidate(value, i));
                }
                else
                {
                    candidates.Add(new PieCandidate(value, i));
                    total += value;
                }
            }
        }

        if (candidates.Count == 0)
        {
            foreach (var candidate in hiddenCandidates)
            {
                candidates.Add(candidate);
                total += candidate.Value;
            }

            hiddenCandidates.Clear();
        }

        Total = Double.IsFinite(total) ? total : 0;
        if ((candidates.Count == 0) || (Total <= 0))
        {
            Total = 0;
            return;
        }

        RankByData(items.Count);
        var sorted = CollectionsMarshal.AsSpan(candidates);
        sorted.Sort(LargerFirst);
        var kept = CountKept(sorted, total);
        var drawn = sorted[..kept];
        var merged = sorted[kept..];
        var hidden = CollectionsMarshal.AsSpan(hiddenCandidates);
        drawn.Sort(DataOrder);
        hidden.Sort(DataOrder);
        Sort(drawn);
        Sort(hidden);

        foreach (var item in hidden)
        {
            var text = ChartFormat.Value(item.Value, options.ValueFormat, options.ValueFormatter, options.Culture);
            hiddenSlices.Add(new PieSlice(item.Index, item.Value, 0, 0, ranks[item.Index], items[item.Index].Color, items[item.Index].Label, HiddenPercentText, text, null, 0));
        }

        var cumulative = 0d;
        for (var k = 0; k < drawn.Length; k++)
        {
            var item = drawn[k];
            var start = cumulative / total;
            cumulative += item.Value;
            var end = (k == drawn.Length - 1) && merged.IsEmpty ? 1 : Math.Min(1, cumulative / total);
            slices.Add(CreateSlice(item.Index, item.Value, start, end, ranks[item.Index], items[item.Index].Color, items[item.Index].Label, total));
        }

        if (!merged.IsEmpty)
        {
            var others = 0d;
            foreach (var item in merged)
            {
                others += item.Value;
            }

            slices.Add(CreateSlice(-1, others, Math.Min(1, cumulative / total), 1, -1, null, options.OthersLabel, total));
        }
    }

    private void RankByData(int count)
    {
        if (ranks.Length < count)
        {
            ranks = new int[count];
        }

        Array.Fill(ranks, -1, 0, count);
        allCandidates.Clear();
        allCandidates.AddRange(candidates);
        allCandidates.AddRange(hiddenCandidates);
        var total = 0d;
        foreach (var item in allCandidates)
        {
            total += item.Value;
        }

        var all = CollectionsMarshal.AsSpan(allCandidates);
        all.Sort(LargerFirst);
        var kept = CountKept(all, total);
        all[..kept].Sort(DataOrder);
        all[kept..].Sort(DataOrder);
        for (var k = 0; k < all.Length; k++)
        {
            ranks[all[k].Index] = k;
        }
    }

    private void Sort(Span<PieCandidate> items)
    {
        if (options.SortMode == ChartSortMode.Descending)
        {
            items.Sort(LargerFirst);
        }
        else if (options.SortMode == ChartSortMode.Ascending)
        {
            items.Sort(SmallerFirst);
        }
    }

    private PieSlice CreateSlice(int index, double value, double start, double end, int rank, string? color, string? label, double total)
    {
        var percent = (value / total).ToString("P0", options.Culture);
        var text = ChartFormat.Value(value, options.ValueFormat, options.ValueFormatter, options.Culture);
        var labelText = options.LabelsMode != ChartPieLabelsMode.None ? GetLabelText(label, percent, text) : null;
        return new PieSlice(index, value, start, end, rank, color, label, percent, text, labelText, ChartText.Measure(labelText, DataLabelFontSize));
    }

    private string? GetLabelText(string? label, string percent, string value) => options.LabelContent switch
    {
        ChartPieLabelContent.Value => value,
        ChartPieLabelContent.Label => String.IsNullOrEmpty(label) ? null : label,
        ChartPieLabelContent.LabelAndPercent => String.IsNullOrEmpty(label) ? percent : label + " " + percent,
        _ => percent
    };

    private bool Precedes(PieSlice hidden, PieSlice slice) => options.SortMode switch
    {
        ChartSortMode.Descending => (hidden.Value > slice.Value) || (hidden.Value.Equals(slice.Value) && (hidden.DataIndex < slice.DataIndex)),
        ChartSortMode.Ascending => (hidden.Value < slice.Value) || (hidden.Value.Equals(slice.Value) && (hidden.DataIndex < slice.DataIndex)),
        _ => hidden.DataIndex < slice.DataIndex
    };

    private void BuildLegend()
    {
        legendSlices.Clear();
        var next = 0;
        PieSlice? others = null;
        foreach (var slice in slices)
        {
            if (slice.IsOthers)
            {
                others = slice;
                continue;
            }

            for (; (next < hiddenSlices.Count) && Precedes(hiddenSlices[next], slice); next++)
            {
                legendSlices.Add(hiddenSlices[next]);
            }

            legendSlices.Add(slice);
        }

        for (; next < hiddenSlices.Count; next++)
        {
            legendSlices.Add(hiddenSlices[next]);
        }

        if (others is not null)
        {
            legendSlices.Add(others);
        }
    }

    public bool IsHiddenSlice(PieSlice slice) => hiddenSlices.Contains(slice);

    private bool IsRightSide(PieSlice slice) => ChartGeometry.GetDirection(GetAngle((slice.Start + slice.End) / 2)).X >= 0;

    private void PlacePie()
    {
        var (left, top, right, bottom) = ChartGeometry.GetUnitBounds(StartAngle, SweepAngle, options.InnerRadius);
        var radius = Math.Max(0, Math.Min(area.Width / Math.Max(right - left, MinExtent), area.Height / Math.Max(bottom - top, MinExtent)));
        if ((options.LabelsMode == ChartPieLabelsMode.Outside) && TryPlaceWithOutsideLabels(left, top, right, bottom, radius))
        {
            return;
        }

        OuterRadius = radius;
        InnerRadius = radius * options.InnerRadius;
        CenterX = area.X + (area.Width / 2) - (radius * (left + right) / 2);
        CenterY = area.Y + (area.Height / 2) - (radius * (top + bottom) / 2);
    }

    private bool TryPlaceWithOutsideLabels(double unitLeft, double unitTop, double unitRight, double unitBottom, double radius)
    {
        var reach = OutsideLineLength + OutsideLineRun + OutsideTextGap;
        var vertical = OutsideLineLength + (LabelHeight / 2);
        var height = Math.Max(unitBottom - unitTop, MinExtent);
        var limit = Double.PositiveInfinity;
        while (true)
        {
            var (leftWidth, rightWidth) = MeasureOutsideLabels(limit);
            if ((leftWidth <= 0) && (rightWidth <= 0))
            {
                return false;
            }

            var leftReach = leftWidth > 0 ? reach + leftWidth : 0;
            var rightReach = rightWidth > 0 ? reach + rightWidth : 0;
            var leftUnits = leftWidth > 0 ? 1 : -unitLeft;
            var rightUnits = rightWidth > 0 ? 1 : unitRight;
            var fitted = Math.Min((area.Width - leftReach - rightReach) / Math.Max(leftUnits + rightUnits, MinExtent), (area.Height - (vertical * 2)) / height);
            if (fitted >= radius * MinOutsideRadiusRatio)
            {
                OuterRadius = fitted;
                InnerRadius = fitted * options.InnerRadius;
                CenterX = area.X + ((area.Width - (fitted * (leftUnits + rightUnits)) - leftReach - rightReach) / 2) + (fitted * leftUnits) + leftReach;
                CenterY = area.Y + ((area.Height - (fitted * height) - (vertical * 2)) / 2) + vertical - (fitted * unitTop);
                return true;
            }

            limit = Math.Max(leftWidth, rightWidth);
        }
    }

    private (double Left, double Right) MeasureOutsideLabels(double limit)
    {
        var left = 0d;
        var right = 0d;
        foreach (var slice in slices)
        {
            if ((slice.LabelText is null) || (slice.LabelWidth >= limit))
            {
                continue;
            }

            if (IsRightSide(slice))
            {
                right = Math.Max(right, slice.LabelWidth);
            }
            else
            {
                left = Math.Max(left, slice.LabelWidth);
            }
        }

        return (left, right);
    }

    private void PlaceOutsideLabels()
    {
        outsideLabels.Clear();
        if ((options.LabelsMode != ChartPieLabelsMode.Outside) || (OuterRadius <= 0))
        {
            return;
        }

        PlaceOutsideSide(true);
        PlaceOutsideSide(false);
    }

    private void PlaceOutsideSide(bool right)
    {
        var reach = OuterRadius + OutsideLineLength;
        var end = right ? CenterX + reach + OutsideLineRun : CenterX - reach - OutsideLineRun;
        var half = LabelHeight / 2;
        outsideCandidates.Clear();
        foreach (var slice in slices)
        {
            if ((slice.LabelText is null) || (IsRightSide(slice) != right))
            {
                continue;
            }

            var x = right ? end + OutsideTextGap : end - OutsideTextGap - slice.LabelWidth;
            if ((x < area.X - Tolerance) || (x + slice.LabelWidth > area.X + area.Width + Tolerance))
            {
                continue;
            }

            var (_, y) = ChartGeometry.GetDirection(GetAngle((slice.Start + slice.End) / 2));
            var desired = CenterY + (reach * y) - half;
            outsideCandidates.Add(new OutsideCandidate(slice, desired, desired));
        }

        outsideCandidates.Sort(static (x, y) =>
        {
            var value = x.Desired.CompareTo(y.Desired);
            return value != 0 ? value : x.Slice.Start.CompareTo(y.Slice.Start);
        });
        while (!SpreadOutsideLabels())
        {
            RemoveSmallestOutsideLabel();
        }

        foreach (var candidate in outsideCandidates)
        {
            var slice = candidate.Slice;
            var middle = candidate.Top + half;
            var rise = middle - CenterY;
            var spread = Math.Sqrt(Math.Max(0, (reach * reach) - (rise * rise)));
            var (edgeX, edgeY) = ChartGeometry.GetPoint(CenterX, CenterY, OuterRadius, GetAngle((slice.Start + slice.End) / 2));
            var textX = right ? end + OutsideTextGap : end - OutsideTextGap;
            outsideLabels.Add(new PieOutsideLabel(slice, textX, middle, edgeX, edgeY, right ? CenterX + spread : CenterX - spread, middle, end, right));
        }
    }

    private bool SpreadOutsideLabels()
    {
        if (outsideCandidates.Count == 0)
        {
            return true;
        }

        var outside = CollectionsMarshal.AsSpan(outsideCandidates);
        var next = area.Y;
        for (var k = 0; k < outside.Length; k++)
        {
            var top = Math.Max(outside[k].Desired, next);
            outside[k] = outside[k] with { Top = top };
            next = top + LabelHeight + OutsideLabelGap;
        }

        var limit = area.Y + area.Height;
        for (var k = outside.Length - 1; k >= 0; k--)
        {
            var top = Math.Min(outside[k].Top, limit - LabelHeight);
            outside[k] = outside[k] with { Top = top };
            limit = top - OutsideLabelGap;
        }

        return outside[0].Top >= area.Y - Tolerance;
    }

    private void RemoveSmallestOutsideLabel()
    {
        var smallest = 0;
        for (var k = 1; k < outsideCandidates.Count; k++)
        {
            if (outsideCandidates[k].Slice.Value <= outsideCandidates[smallest].Slice.Value)
            {
                smallest = k;
            }
        }

        outsideCandidates.RemoveAt(smallest);
    }

    private void PrepareCenter()
    {
        Center = null;
        var mode = options.CenterValueMode;
        if ((mode == ChartCenterValueMode.None) || (InnerRadius <= 0) || (slices.Count == 0))
        {
            return;
        }

        if (mode != ChartCenterValueMode.Total)
        {
            Center = FitSelectedCenter();
        }

        if ((Center is not null) || (mode == ChartCenterValueMode.Selected))
        {
            return;
        }

        var value = options.CenterValue ?? Total;
        Center = Double.IsFinite(value) ? FitCenter(value, options.CenterLabel) : null;
    }

    private ChartCenterText? FitSelectedCenter()
    {
        if (selectedSlices.Count == 0)
        {
            return null;
        }

        if (selectedSlices.Count == 1)
        {
            var slice = selectedSlices[0];
            return FitCenter(slice.Value, String.IsNullOrEmpty(slice.Label) ? slice.PercentText : slice.Label + " " + slice.PercentText);
        }

        var sum = 0d;
        foreach (var slice in selectedSlices)
        {
            sum += slice.Value;
        }

        return FitCenter(sum, (sum / Total).ToString("P0", options.Culture));
    }

    private ChartCenterText? FitCenter(double number, string? caption)
    {
        var (format, formatter) = ChartFormat.Pick(options.CenterValueFormat, options.CenterValueFormatter, options.ValueFormat, options.ValueFormatter);
        return ChartCenterText.Fit(ChartFormat.Value(number, format, formatter, options.Culture), caption, InnerRadius, CenterX, CenterY, area.X, area.Y, area.X + area.Width, area.Y + area.Height);
    }

    private readonly record struct PieCandidate(double Value, int Index);

    private readonly record struct OutsideCandidate(PieSlice Slice, double Desired, double Top);
}
