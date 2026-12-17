namespace MusselChart.Internal;

using System.Collections;
using System.Collections.Specialized;

internal sealed class ChartSourceWatcher(Func<Func<Task>, Task> invoke, Action render)
{
    private Dictionary<INotifyCollectionChanged, ChartSourceLog> watched = new(ReferenceEqualityComparer.Instance);

    private Dictionary<INotifyCollectionChanged, ChartSourceLog> found = new(ReferenceEqualityComparer.Instance);

    private int pending;

    public void Add(object? source)
    {
        if ((source is INotifyCollectionChanged notifier) && !found.ContainsKey(notifier))
        {
            found.Add(notifier, watched.TryGetValue(notifier, out var log) ? log : new ChartSourceLog(Request));
        }
    }

    public void Apply()
    {
        foreach (var (notifier, log) in watched)
        {
            if (!found.ContainsKey(notifier))
            {
                notifier.CollectionChanged -= log.Handler;
            }
        }

        foreach (var (notifier, log) in found)
        {
            if (!watched.ContainsKey(notifier))
            {
                notifier.CollectionChanged += log.Handler;
            }
        }

        (watched, found) = (found, watched);
        found.Clear();
    }

    public ChartSourceLog? LogOf(object? source) =>
        (source is INotifyCollectionChanged notifier) && watched.TryGetValue(notifier, out var log) ? log : null;

    public void Clear()
    {
        found.Clear();
        Apply();
    }

    public void Rendered() => Volatile.Write(ref pending, 0);

    public void Request()
    {
        if (Interlocked.Exchange(ref pending, 1) == 0)
        {
            _ = invoke(RenderAsync);
        }
    }

    private async Task RenderAsync()
    {
        await Task.Yield();
        if (Interlocked.Exchange(ref pending, 0) == 1)
        {
            render();
        }
    }
}

internal sealed class ChartSourceLog
{
    private readonly Lock sync = new();

    private readonly Action changed;

    private ChartSourceChanges changes;

    public ChartSourceLog(Action changed)
    {
        this.changed = changed;
        Handler = OnCollectionChanged;
    }

    public NotifyCollectionChangedEventHandler Handler { get; }

    public ChartSourceChanges Changes
    {
        get
        {
            lock (sync)
            {
                return changes;
            }
        }
    }

    private void OnCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        lock (sync)
        {
            changes = changes.Record(sender, e);
        }

        changed();
    }
}

internal readonly record struct ChartSourceChanges(long Version, long Resets, long Removed, long Added, long Replaced)
{
    public ChartSourceChanges Record(object? sender, NotifyCollectionChangedEventArgs e) => e.Action switch
    {
        NotifyCollectionChangedAction.Add when (e.NewItems is { Count: > 0 } items) && (e.NewStartingIndex >= 0) && (sender is ICollection collection) && (e.NewStartingIndex + items.Count == collection.Count) =>
            this with { Version = Version + 1, Added = Added + items.Count },
        NotifyCollectionChangedAction.Remove when (e.OldItems is { Count: > 0 } items) && (e.OldStartingIndex == 0) =>
            this with { Version = Version + 1, Removed = Removed + items.Count },
        NotifyCollectionChangedAction.Replace when (e.NewItems is { Count: 1 }) && (e.OldItems is { Count: 1 }) && (e.NewStartingIndex >= 0) && (e.OldStartingIndex == e.NewStartingIndex) && (sender is ICollection collection) && (e.NewStartingIndex == collection.Count - 1) =>
            this with { Version = Version + 1, Replaced = Replaced + 1 },
        _ => this with { Version = Version + 1, Resets = Resets + 1 }
    };
}
