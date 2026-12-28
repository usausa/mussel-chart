namespace MusselChart;

using System.Globalization;

using Microsoft.AspNetCore.Components;

using MusselChart.Internal;

public abstract class RadarSeriesBase : ComponentBase, IDisposable
{
    private static long keys;

    private SeriesOptions? options;

    [CascadingParameter]
    internal MusselRadarChartView? Chart { get; set; }

    internal string LegendKey { get; } = Interlocked.Increment(ref keys).ToString(CultureInfo.InvariantCulture);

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
    public double Thickness { get; set; } = 2;

    [Parameter]
    public double FillOpacity { get; set; } = 0.15;

    [Parameter]
    public bool TrackItemChanges { get; set; } = true;

    internal abstract object? Source { get; }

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
        }
    }

    protected override void OnInitialized()
    {
        Chart?.AddSeries(this);
    }

    protected override void OnParametersSet()
    {
        var current = new SeriesOptions(Title, Color, IsVisible, LegendVisible, ValueFormat, ValueFormatter, Source, ChartXKind.Category, Thickness, FillOpacity, null, false) { Tracked = TrackItemChanges };
        if ((options is not null) && !current.Equals(options))
        {
            Chart?.InvalidateSeries();
        }

        options = current;
    }

    private protected void RequestRender() => Chart?.RequestDataRender();

    internal abstract void ReadPoints(List<RadarPoint> destination, Dictionary<object, object> copies, ChartSourceLog? log, long version, bool refresh);

    internal abstract bool TryGetItem(int source, out object? item);

    internal abstract bool HasItem(object item, int source);

    internal abstract int FindItem(object item, int after);
}

public sealed class RadarSeries<TItem> : RadarSeriesBase
{
    private readonly List<TItem> listed = [];

    private readonly List<RadarPoint> read = [];

    private readonly ChartReadGate gate = new();

    private readonly ChartItemWatcher watcher;

    private IReadOnlyList<TItem> shown = [];

    public RadarSeries()
    {
        watcher = new ChartItemWatcher(RequestRender);
    }

    [Parameter]
    [EditorRequired]
    public IReadOnlyList<TItem>? Items { get; set; }

    [Parameter]
    public Func<TItem, string?>? Category { get; set; }

    [Parameter]
    public Func<TItem, double>? Y { get; set; }

    internal override object? Source => Items;

    internal override void ReadPoints(List<RadarPoint> destination, Dictionary<object, object> copies, ChartSourceLog? log, long version, bool refresh)
    {
        var tracked = TrackItemChanges && ChartItemWatcher.Notifies<TItem>() && (Items is not ChartRingBuffer<TItem>);
        if ((watcher.Take().Count > 0) || refresh || (tracked != watcher.Watching))
        {
            gate.Invalidate();
        }

        if (gate.Check(Items, log, version, Category, Y))
        {
            Read(copies, tracked);
        }

        destination.AddRange(read);
    }

    internal override bool TryGetItem(int source, out object? item)
    {
        if ((source < 0) || (source >= shown.Count))
        {
            item = null;
            return false;
        }

        item = shown[source];
        return true;
    }

    internal override bool HasItem(object item, int source) =>
        (item is TItem value) && (source < shown.Count) && EqualityComparer<TItem>.Default.Equals(shown[source], value);

    internal override int FindItem(object item, int after)
    {
        if (item is not TItem value)
        {
            return -1;
        }

        var comparer = EqualityComparer<TItem>.Default;
        for (var i = after + 1; i < shown.Count; i++)
        {
            if (comparer.Equals(shown[i], value))
            {
                return i;
            }
        }

        return -1;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            watcher.Clear();
        }

        base.Dispose(disposing);
    }

    private void Read(Dictionary<object, object> copies, bool tracked)
    {
        listed.Clear();
        read.Clear();
        if (Items is ChartRingBuffer<TItem> buffer)
        {
            shown = CopyOf(buffer, copies);
        }
        else
        {
            if (Items is not null)
            {
                listed.AddRange(Items);
            }

            shown = listed;
        }

        if (tracked)
        {
            watcher.Reset(listed);
        }
        else
        {
            watcher.Clear();
        }

        for (var i = 0; i < shown.Count; i++)
        {
            var item = shown[i];
            if (item is ChartEntry entry)
            {
                read.Add(new RadarPoint(Category is null ? entry.Label : Category(item), Y?.Invoke(item) ?? entry.Value, i));
            }
            else if (Y is not null)
            {
                read.Add(new RadarPoint(Category?.Invoke(item), Y(item), i));
            }
        }
    }

    private static TItem[] CopyOf(ChartRingBuffer<TItem> buffer, Dictionary<object, object> copies)
    {
        if (!copies.TryGetValue(buffer, out var copy))
        {
            copy = buffer.ToArray();
            copies.Add(buffer, copy);
        }

        return (TItem[])copy;
    }
}
