namespace MusselChart.Internal;

internal sealed class PointReader<TItem>
{
    private bool buffered;

    public List<TItem> Items { get; } = [];

    public static ChartXKind GetKind(Func<TItem, double>? xValue, Func<TItem, string?>? category)
    {
        if (category is not null)
        {
            return ChartXKind.Category;
        }

        return xValue is not null ? ChartXKind.Number : ChartXKind.Time;
    }

    public static ChartPointData CreatePoint(TItem item, Func<TItem, DateTime>? x, Func<TItem, double>? xValue, Func<TItem, string?>? category, TimeZoneInfo zone, double value, double low, double size) =>
        new(x is null ? 0 : ChartTime.ToUtcTicks(x(item), zone), xValue?.Invoke(item) ?? Double.NaN, category?.Invoke(item), value, low, size);

    // ReSharper disable once ParameterTypeCanBeEnumerable.Global
    public ChartBufferRead Fill(IReadOnlyList<TItem> items, long afterSequence, int afterGeneration, ChartBufferMark? until)
    {
        Items.Clear();
        buffered = items is ChartRingBuffer<TItem>;
        if (items is ChartRingBuffer<TItem> ring)
        {
            return ring.Read(afterSequence, afterGeneration, until, Items);
        }

        Items.AddRange(items);
        return new ChartBufferRead(false, Items.Count, 0, Items.Count);
    }

    public void Release()
    {
        if (buffered)
        {
            Items.Clear();
        }
    }

    public bool TryGet(IReadOnlyList<TItem>? items, long sequence, int generation, out object? item)
    {
        if (items is ChartRingBuffer<TItem> ring)
        {
            var found = ring.TryGet(sequence, generation, out var value);
            item = value;
            return found;
        }

        if (buffered || (generation != 0) || (sequence < 1) || (sequence > Items.Count))
        {
            item = null;
            return false;
        }

        item = Items[(int)(sequence - 1)];
        return true;
    }

    public long Find(IReadOnlyList<TItem>? items, object item, long hint, out int generation)
    {
        generation = 0;
        if (item is not TItem value)
        {
            return -1;
        }

        if (items is ChartRingBuffer<TItem> ring)
        {
            return ring.Find(value, hint, out generation);
        }

        if (buffered)
        {
            return -1;
        }

        if ((hint >= 1) && (hint <= Items.Count) && EqualityComparer<TItem>.Default.Equals(Items[(int)(hint - 1)], value))
        {
            return hint;
        }

        var index = Items.IndexOf(value);
        return index >= 0 ? index + 1 : -1;
    }
}
