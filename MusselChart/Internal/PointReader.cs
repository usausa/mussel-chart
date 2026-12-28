namespace MusselChart.Internal;

internal sealed class PointReader<TItem>
{
    private readonly ChartItemWatcher watcher;

    private IReadOnlyList<TItem>? source;

    private ChartSourceLog? log;

    private ChartSourceChanges seen;

    private bool buffered;

    private bool empty;

    private long first = 1;

    private int generation;

    public PointReader(Action changed)
    {
        watcher = new ChartItemWatcher(changed);
    }

    public List<TItem> Items { get; } = [];

    public int Start { get; private set; }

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

    public ChartBufferRead Fill(IReadOnlyList<TItem> items, long afterSequence, int afterGeneration, ChartBufferMark? until, ChartSourceLog? sourceLog, bool tracked)
    {
        if (items is ChartRingBuffer<TItem> ring)
        {
            Forget();
            buffered = true;
            Start = 0;
            return ring.Read(afterSequence, afterGeneration, until, Items);
        }

        tracked &= ChartItemWatcher.Notifies<TItem>();
        var changes = sourceLog?.Changes ?? default;
        if (!buffered
            && !empty
            && (afterSequence == first + Items.Count - 1)
            && (afterGeneration == generation)
            && ReferenceEquals(items, source)
            && ReferenceEquals(sourceLog, log)
            && (tracked == watcher.Watching)
            && TryFollow(items, changes, tracked, out var start, out var revised))
        {
            seen = changes;
            Start = start;
            return new ChartBufferRead(true, first + Items.Count - 1, generation, Items.Count) { Revised = revised };
        }

        buffered = false;
        empty = false;
        source = items;
        log = sourceLog;
        seen = changes;
        generation++;
        first = 1;
        Items.Clear();
        if (tracked)
        {
            watcher.Discard();
            Items.AddRange(items);
            watcher.Reset(Items);
        }
        else
        {
            watcher.Clear();
            Items.AddRange(items);
        }

        Start = 0;

        return new ChartBufferRead(false, Items.Count, generation, Items.Count);
    }

    public ChartBufferRead Empty(long afterSequence, int afterGeneration)
    {
        Start = 0;
        if (empty && (afterSequence == 0) && (afterGeneration == generation))
        {
            return new ChartBufferRead(true, 0, generation, 0);
        }

        Forget();
        empty = true;
        generation++;
        return new ChartBufferRead(false, 0, generation, 0);
    }

    public void Release()
    {
        if (buffered)
        {
            Items.Clear();
        }
    }

    public void Forget()
    {
        buffered = false;
        empty = false;
        source = null;
        log = null;
        first = 1;
        Items.Clear();
        watcher.Clear();
    }

    public bool TryGet(IEnumerable<TItem>? items, long sequence, int itemGeneration, out object? item)
    {
        if (items is ChartRingBuffer<TItem> ring)
        {
            var found = ring.TryGet(sequence, itemGeneration, out var value);
            item = value;
            return found;
        }

        var index = sequence - first;
        if (buffered || (itemGeneration != generation) || (index < 0) || (index >= Items.Count))
        {
            item = null;
            return false;
        }

        item = Items[(int)index];
        return true;
    }

    public bool Contains(IEnumerable<TItem>? items, object item, long sequence, out int itemGeneration)
    {
        itemGeneration = generation;
        if (item is not TItem value)
        {
            return false;
        }

        if (items is ChartRingBuffer<TItem> ring)
        {
            return ring.Contains(value, sequence, out itemGeneration);
        }

        var index = sequence - first;
        return !buffered && (index >= 0) && (index < Items.Count) && EqualityComparer<TItem>.Default.Equals(Items[(int)index], value);
    }

    public long Find(IEnumerable<TItem>? items, object item, long after, out int itemGeneration)
    {
        itemGeneration = generation;
        if (item is not TItem value)
        {
            return -1;
        }

        if (items is ChartRingBuffer<TItem> ring)
        {
            return ring.Find(value, after, out itemGeneration);
        }

        var start = Math.Max(0, after + 1 - first);
        if (buffered || (start >= Items.Count))
        {
            return -1;
        }

        var found = Items.IndexOf(value, (int)start);
        return found >= 0 ? first + found : -1;
    }

    private bool TryFollow(IReadOnlyList<TItem> items, in ChartSourceChanges changes, bool tracked, out int start, out int revised)
    {
        start = Items.Count;
        revised = 0;
        var removed = changes.Removed - seen.Removed;
        var added = changes.Added - seen.Added;
        if ((changes.Resets != seen.Resets) || (removed > Items.Count) || (added > items.Count) || (items.Count != Items.Count - removed + added))
        {
            return false;
        }

        var kept = Items.Count - (int)removed;
        var replaced = (changes.Replaced != seen.Replaced) && (kept > 0) && !IsSame(Items[^1], items[kept - 1]);
        if (tracked)
        {
            foreach (var item in watcher.Take())
            {
                var count = watcher.CountOf(item);
                for (var i = 0; (i < removed) && (count > 0); i++)
                {
                    count -= ReferenceEquals(Items[i], item) ? 1 : 0;
                }

                if (count == 0)
                {
                    continue;
                }

                if ((count > 1) || !ReferenceEquals(Items[^1], item))
                {
                    return false;
                }

                revised = 1;
            }

            for (var i = 0; i < removed; i++)
            {
                watcher.Remove(Items[i]);
            }

            if (replaced)
            {
                watcher.Remove(Items[^1]);
                watcher.Add(items[kept - 1]);
            }
        }

        if (replaced)
        {
            Items[^1] = items[kept - 1];
            revised = 1;
        }

        Items.RemoveRange(0, (int)removed);
        first += removed;
        for (var i = items.Count - (int)added; i < items.Count; i++)
        {
            var item = items[i];
            Items.Add(item);
            if (tracked)
            {
                watcher.Add(item);
            }
        }

        start = kept - revised;
        return true;
    }

    private static bool IsSame(TItem x, TItem y) =>
        typeof(TItem).IsValueType ? EqualityComparer<TItem>.Default.Equals(x, y) : ReferenceEquals(x, y);
}
