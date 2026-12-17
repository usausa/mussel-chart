namespace MusselChart.Internal;

using System.ComponentModel;

internal sealed class ChartItemWatcher
{
    private readonly Lock sync = new();

    private readonly Action changed;

    private readonly PropertyChangedEventHandler handler;

    private readonly HashSet<object> pending = new(ReferenceEqualityComparer.Instance);

    private readonly List<object> taken = [];

    private Dictionary<INotifyPropertyChanged, int> counts = new(ReferenceEqualityComparer.Instance);

    private Dictionary<INotifyPropertyChanged, int> next = new(ReferenceEqualityComparer.Instance);

    public ChartItemWatcher(Action changed)
    {
        this.changed = changed;
        handler = OnPropertyChanged;
    }

    public bool Watching { get; private set; }

    public static bool Notifies<T>() => ItemType<T>.Notifies;

    public void Reset<T>(List<T> items)
    {
        next.Clear();
        foreach (var item in items)
        {
            if (item is INotifyPropertyChanged notifier)
            {
                next[notifier] = next.GetValueOrDefault(notifier) + 1;
            }
        }

        foreach (var notifier in counts.Keys)
        {
            if (!next.ContainsKey(notifier))
            {
                notifier.PropertyChanged -= handler;
            }
        }

        foreach (var notifier in next.Keys)
        {
            if (!counts.ContainsKey(notifier))
            {
                notifier.PropertyChanged += handler;
            }
        }

        (counts, next) = (next, counts);
        next.Clear();
        Watching = true;
    }

    public void Add(object? item)
    {
        if (item is INotifyPropertyChanged notifier)
        {
            var count = counts.GetValueOrDefault(notifier);
            if (count == 0)
            {
                notifier.PropertyChanged += handler;
            }

            counts[notifier] = count + 1;
        }
    }

    public void Remove(object? item)
    {
        if ((item is INotifyPropertyChanged notifier) && counts.TryGetValue(notifier, out var count))
        {
            if (count > 1)
            {
                counts[notifier] = count - 1;
                return;
            }

            notifier.PropertyChanged -= handler;
            counts.Remove(notifier);
        }
    }

    public int CountOf(object item) => item is INotifyPropertyChanged notifier ? counts.GetValueOrDefault(notifier) : 0;

    public List<object> Take()
    {
        taken.Clear();
        lock (sync)
        {
            taken.AddRange(pending);
            pending.Clear();
        }

        return taken;
    }

    public void Clear()
    {
        foreach (var notifier in counts.Keys)
        {
            notifier.PropertyChanged -= handler;
        }

        counts.Clear();
        Watching = false;
        Discard();
    }

    public void Discard()
    {
        lock (sync)
        {
            pending.Clear();
        }
    }

    private void OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (sender is null)
        {
            return;
        }

        lock (sync)
        {
            pending.Add(sender);
        }

        changed();
    }

    private static class ItemType<T>
    {
        public static bool Notifies { get; } = !typeof(T).IsValueType && (!typeof(T).IsSealed || typeof(INotifyPropertyChanged).IsAssignableFrom(typeof(T)));
    }
}
