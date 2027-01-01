namespace MusselChart;

using Microsoft.AspNetCore.Components;

using MusselChart.Internal;

public abstract class ChartSeries : ComponentBase, IDisposable
{
    private SeriesOptions? options;

    [CascadingParameter]
    internal MusselChartView? Chart { get; set; }

    [Parameter]
    public string? Title { get; set; }

    [Parameter]
    public string? Color { get; set; }

    [Parameter]
    public bool IsVisible { get; set; } = true;

    [Parameter]
    public bool LegendVisible { get; set; } = true;

    [Parameter]
    public string? ValueFormat { get; set; }

    [Parameter]
    public Func<double, string>? ValueFormatter { get; set; }

    [Parameter]
    public ChartAxisTarget YAxis { get; set; }

    [Parameter]
    public IReadOnlyList<ChartThreshold>? Thresholds { get; set; }

    [Parameter]
    public ChartColorBy ColorBy { get; set; }

    [Parameter]
    public bool TrackItemChanges { get; set; } = true;

    internal abstract ChartSeriesKind Kind { get; }

    internal abstract ChartXKind XKind { get; }

    internal virtual string? StackKey => null;

    internal virtual object? Source => null;

    internal SeriesOptions Options => options ??= CreateOptions();

    internal int DataVersion { get; private set; }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            Chart?.RemoveSeries(this);
            ReleaseItems();
        }
    }

    protected override void OnInitialized()
    {
        Chart?.AddSeries(this);
    }

    protected override void OnParametersSet()
    {
        var current = CreateOptions();
        if (current.Equals(options))
        {
            return;
        }

        if (options is not null)
        {
            if (!current.Selectors.Equals(options.Selectors) || (current.XKind != options.XKind) || (current.Tracked != options.Tracked))
            {
                DataVersion++;
            }

            Chart?.InvalidateSeries(!ReferenceEquals(current.Source, options.Source) || (current.XKind != options.XKind) || (current.IsVisible != options.IsVisible) || (current.YAxis != options.YAxis) || (current.Interpolation != options.Interpolation) || (current.ConnectNulls != options.ConnectNulls) || (current.MaxGap != options.MaxGap) || !String.Equals(current.Stack, options.Stack, StringComparison.Ordinal));
        }

        options = current;
    }

    internal virtual SeriesOptions CreateOptions() => new(Title, Color, IsVisible, LegendVisible, ValueFormat, ValueFormatter, Source, XKind, 0, 0, null, false) { YAxis = YAxis, Tracked = TrackItemChanges, Thresholds = Thresholds, ColorBy = ColorBy };

    private protected void RequestRender() => Chart?.RequestDataRender();

    internal abstract ChartBufferRead ReadPoints(long afterSequence, int afterGeneration, ChartBufferMark? until, ChartSourceLog? log, TimeZoneInfo zone, List<ChartPointData> destination);

    internal abstract void ReleaseItems();

    internal abstract bool TryGetItem(long sequence, int generation, out object? item);

    internal abstract bool HasItem(object item, long sequence, out int generation);

    internal abstract long FindItem(object item, long after, out int generation);
}

public abstract class XySeries<TItem> : ChartSeries
{
    private readonly PointReader<TItem> reader;

    protected XySeries()
    {
        reader = new PointReader<TItem>(RequestRender);
    }

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<TItem>? Items { get; set; }

    [Parameter]
    public Func<TItem, DateTime>? X { get; set; }

    [Parameter]
    public Func<TItem, double>? XValue { get; set; }

    [Parameter]
    public Func<TItem, string?>? Category { get; set; }

    [Parameter]
    [EditorRequired]
    public Func<TItem, double>? Y { get; set; }

    internal override ChartXKind XKind => PointReader<TItem>.GetKind(XValue, Category);

    internal override object? Source => Items;

    internal override SeriesOptions CreateOptions() => base.CreateOptions() with { Selectors = new(X, XValue, Category) { Y = Y } };

    internal override ChartBufferRead ReadPoints(long afterSequence, int afterGeneration, ChartBufferMark? until, ChartSourceLog? log, TimeZoneInfo zone, List<ChartPointData> destination)
    {
        if ((Items is null) || (Y is null) || ((X is null) && (XValue is null) && (Category is null)))
        {
            return reader.Empty(afterSequence, afterGeneration);
        }

        var read = reader.Fill(Items, afterSequence, afterGeneration, until, log, TrackItemChanges);
        var items = reader.Items;
        for (var i = reader.Start; i < items.Count; i++)
        {
            var item = items[i];
            destination.Add(PointReader<TItem>.CreatePoint(item, X, XValue, Category, zone, Y(item), ReadColorValue(item), ReadSize(item)));
        }

        reader.Release();
        return read;
    }

    internal override void ReleaseItems() => reader.Forget();

    internal override bool TryGetItem(long sequence, int generation, out object? item) => reader.TryGet(Items, sequence, generation, out item);

    internal override bool HasItem(object item, long sequence, out int generation) => reader.Contains(Items, item, sequence, out generation);

    internal override long FindItem(object item, long after, out int generation) => reader.Find(Items, item, after, out generation);

    internal virtual double ReadColorValue(TItem item) => Double.NaN;

    internal virtual double ReadSize(TItem item) => Double.NaN;
}

public class LineSeries<TItem> : XySeries<TItem>
{
    [Parameter]
    public double Thickness { get; set; } = 2;

    [Parameter]
    public bool LiveIndicatorVisible { get; set; }

    [Parameter]
    public ChartLineInterpolation Interpolation { get; set; }

    [Parameter]
    public ChartVisibilityMode ShowMarkers { get; set; }

    [Parameter]
    public double MarkerSize { get; set; } = 8;

    [Parameter]
    public ChartMarkerShape MarkerShape { get; set; }

    [Parameter]
    public bool ConnectNulls { get; set; }

    [Parameter]
    public TimeSpan? MaxGap { get; set; }

    [Parameter]
    public IReadOnlyList<double>? DashPattern { get; set; }

    internal override ChartSeriesKind Kind => ChartSeriesKind.Line;

    internal override SeriesOptions CreateOptions() => base.CreateOptions() with { Thickness = Thickness, Live = LiveIndicatorVisible, Interpolation = Interpolation, ShowMarkers = ShowMarkers, MarkerSize = MarkerSize, Shape = MarkerShape, ConnectNulls = ConnectNulls, MaxGap = MaxGap, DashPattern = DashPattern };
}

public sealed class AreaSeries<TItem> : LineSeries<TItem>
{
    [Parameter]
    public double FillOpacity { get; set; } = 0.1;

    [Parameter]
    public ChartFillMode? FillMode { get; set; }

    [Parameter]
    public string? StackGroup { get; set; }

    internal override ChartSeriesKind Kind => ChartSeriesKind.Area;

    internal override string? StackKey => String.IsNullOrEmpty(StackGroup) ? null : StackGroup;

    internal override SeriesOptions CreateOptions() => base.CreateOptions() with { Opacity = FillOpacity, Stack = StackGroup, FillMode = FillMode };
}

public sealed class BarSeries<TItem> : XySeries<TItem>
{
    [Parameter]
    public Func<TItem, double>? ColorValue { get; set; }

    [Parameter]
    public double BarWidthRatio { get; set; } = 0.6;

    [Parameter]
    public double MaxBarWidth { get; set; } = 24;

    [Parameter]
    public ChartFillMode? FillMode { get; set; }

    [Parameter]
    public string? StackGroup { get; set; }

    internal override ChartSeriesKind Kind => ChartSeriesKind.Bar;

    internal override string? StackKey => String.IsNullOrEmpty(StackGroup) ? null : StackGroup;

    internal override SeriesOptions CreateOptions()
    {
        var options = base.CreateOptions();
        return options with { Thickness = MaxBarWidth, Opacity = BarWidthRatio, Stack = StackGroup, FillMode = FillMode, Selectors = options.Selectors with { ColorValue = ColorValue } };
    }

    internal override double ReadColorValue(TItem item) => ColorValue?.Invoke(item) ?? Double.NaN;
}

public abstract class RangeSeries<TItem> : ChartSeries
{
    private readonly PointReader<TItem> reader;

    protected RangeSeries()
    {
        reader = new PointReader<TItem>(RequestRender);
    }

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<TItem>? Items { get; set; }

    [Parameter]
    public Func<TItem, DateTime>? X { get; set; }

    [Parameter]
    public Func<TItem, double>? XValue { get; set; }

    [Parameter]
    public Func<TItem, string?>? Category { get; set; }

    [Parameter]
    [EditorRequired]
    public Func<TItem, double>? Low { get; set; }

    [Parameter]
    [EditorRequired]
    public Func<TItem, double>? High { get; set; }

    internal override ChartXKind XKind => PointReader<TItem>.GetKind(XValue, Category);

    internal override object? Source => Items;

    internal override SeriesOptions CreateOptions() => base.CreateOptions() with { Selectors = new(X, XValue, Category) { Low = Low, High = High } };

    internal override ChartBufferRead ReadPoints(long afterSequence, int afterGeneration, ChartBufferMark? until, ChartSourceLog? log, TimeZoneInfo zone, List<ChartPointData> destination)
    {
        if ((Items is null) || (Low is null) || (High is null) || ((X is null) && (XValue is null) && (Category is null)))
        {
            return reader.Empty(afterSequence, afterGeneration);
        }

        var read = reader.Fill(Items, afterSequence, afterGeneration, until, log, TrackItemChanges);
        var items = reader.Items;
        for (var i = reader.Start; i < items.Count; i++)
        {
            var item = items[i];
            destination.Add(PointReader<TItem>.CreatePoint(item, X, XValue, Category, zone, High(item), Low(item), Double.NaN));
        }

        reader.Release();
        return read;
    }

    internal override void ReleaseItems() => reader.Forget();

    internal override bool TryGetItem(long sequence, int generation, out object? item) => reader.TryGet(Items, sequence, generation, out item);

    internal override bool HasItem(object item, long sequence, out int generation) => reader.Contains(Items, item, sequence, out generation);

    internal override long FindItem(object item, long after, out int generation) => reader.Find(Items, item, after, out generation);
}

public sealed class RangeBarSeries<TItem> : RangeSeries<TItem>
{
    [Parameter]
    public double BarWidthRatio { get; set; } = 0.6;

    [Parameter]
    public double MaxBarWidth { get; set; } = 24;

    internal override ChartSeriesKind Kind => ChartSeriesKind.RangeBar;

    internal override SeriesOptions CreateOptions() => base.CreateOptions() with { Thickness = MaxBarWidth, Opacity = BarWidthRatio };
}

public sealed class RangeAreaSeries<TItem> : RangeSeries<TItem>
{
    [Parameter]
    public double FillOpacity { get; set; } = 0.35;

    [Parameter]
    public ChartLineInterpolation Interpolation { get; set; }

    [Parameter]
    public bool ConnectNulls { get; set; }

    [Parameter]
    public TimeSpan? MaxGap { get; set; }

    internal override ChartSeriesKind Kind => ChartSeriesKind.RangeArea;

    internal override SeriesOptions CreateOptions() => base.CreateOptions() with { Opacity = FillOpacity, Interpolation = Interpolation, ConnectNulls = ConnectNulls, MaxGap = MaxGap, MarkerSize = 8 };
}

public class ScatterSeries<TItem> : XySeries<TItem>
{
    [Parameter]
    public Func<TItem, double>? ColorValue { get; set; }

    [Parameter]
    public double MarkerSize { get; set; } = 8;

    [Parameter]
    public ChartMarkerShape MarkerShape { get; set; }

    [Parameter]
    public double? FillOpacity { get; set; }

    internal override ChartSeriesKind Kind => ChartSeriesKind.Scatter;

    internal override SeriesOptions CreateOptions()
    {
        var options = base.CreateOptions();
        return options with { Thickness = MarkerSize, Opacity = FillOpacity ?? 0.5, Shape = MarkerShape, Selectors = options.Selectors with { ColorValue = ColorValue } };
    }

    internal override double ReadColorValue(TItem item) => ColorValue?.Invoke(item) ?? Double.NaN;
}

public sealed class BubbleSeries<TItem> : ScatterSeries<TItem>
{
    [Parameter]
    [EditorRequired]
    public Func<TItem, double>? Size { get; set; }

    [Parameter]
    public double MinBubbleSize { get; set; } = 8;

    [Parameter]
    public double MaxBubbleSize { get; set; } = 40;

    [Parameter]
    public bool SizeIncludesZero { get; set; } = true;

    internal override ChartSeriesKind Kind => ChartSeriesKind.Bubble;

    internal override SeriesOptions CreateOptions()
    {
        var options = base.CreateOptions();
        return options with { MinSize = MinBubbleSize, MaxSize = MaxBubbleSize, SizeIncludesZero = SizeIncludesZero, Selectors = options.Selectors with { Size = Size } };
    }

    internal override double ReadSize(TItem item) => Size?.Invoke(item) ?? Double.NaN;
}
