namespace MusselChart.Internal;

using Microsoft.AspNetCore.Components;

internal readonly record struct SelectionEntry<TSeries, TItem>(int Id, TSeries? Series, TItem Item, TSeries? Owner, long Sequence, bool Found)
    where TSeries : class;

internal abstract class SelectionTracker<TSelection, TSeries, TItem>
    where TSeries : class
{
    private static readonly EqualityComparer<TSelection> SelectionComparer = EqualityComparer<TSelection>.Default;

    private static readonly EqualityComparer<TItem> ItemComparer = EqualityComparer<TItem>.Default;

    private readonly HashSet<(TSeries Owner, long Sequence)> taken = [];

    private readonly List<TSelection> given = [];

    private List<SelectionEntry<TSeries, TItem>> entries = [];

    private List<SelectionEntry<TSeries, TItem>> previous = [];

    private TSelection[] told = [];

    private TItem? givenItem;

    private TItem? toldItem;

    private int toldId;

    private int lastId;

    private bool selectable;

    private bool multiple;

    private bool shortened;

    private bool tapped;

    private bool holding;

    private bool listNotice;

    private bool itemNotice;

    public int Count => entries.Count;

    protected abstract IReadOnlyList<TSeries> SeriesList { get; }

    private TItem? SelectedItem => entries.Count > 0 ? entries[0].Item : default;

    private int SelectedId => entries.Count > 0 ? entries[0].Id : 0;

    public SelectionEntry<TSeries, TItem> this[int index] => entries[index];

    public void Apply(bool enabled, bool multiSelect, TItem? item, IReadOnlyList<TSelection> items)
    {
        if (holding)
        {
            return;
        }

        if (enabled != selectable)
        {
            selectable = enabled;
            if (!enabled)
            {
                entries.Clear();
            }
        }

        if (multiSelect != multiple)
        {
            multiple = multiSelect;
            if (!multiSelect && (entries.Count > 1))
            {
                entries.RemoveRange(1, entries.Count - 1);
            }
            else if (multiSelect && shortened)
            {
                SetItems(given);
            }
        }

        var changed = !ItemComparer.Equals(item, givenItem);
        if (changed)
        {
            givenItem = item;
            toldItem = item;
        }

        if (!IsGiven(items))
        {
            given.Clear();
            given.AddRange(items);
            if (!IsSelected(items))
            {
                SetItems(items);
            }
        }
        else if (changed && !ItemComparer.Equals(item, SelectedItem))
        {
            SetItem(item);
        }
    }

    public void Resolve(bool category)
    {
        taken.Clear();
        var several = entries.Count > 1;
        var count = 0;
        for (var i = 0; i < entries.Count; i++)
        {
            var entry = entries[i];
            var blocked = false;
            var (owner, sequence) = FindPoint(entry, category, ref blocked);
            if (owner is not null)
            {
                if (several)
                {
                    taken.Add((owner, sequence));
                }

                entries[count++] = entry with { Series = category ? null : owner, Owner = owner, Sequence = sequence, Found = true };
            }
            else if (!entry.Found && !blocked)
            {
                entries[count++] = entry;
            }
        }

        if (count < entries.Count)
        {
            entries.RemoveRange(count, entries.Count - count);
            shortened = false;
        }
    }

    public void Add(TSeries? series, TItem item, TSeries owner, long sequence)
    {
        if (!multiple)
        {
            entries.Clear();
        }

        entries.Add(new SelectionEntry<TSeries, TItem>(++lastId, series, item, owner, sequence, true));
        MarkTapped();
    }

    public void RemoveAt(int index)
    {
        entries.RemoveAt(index);
        MarkTapped();
    }

    public bool Clear()
    {
        if (entries.Count == 0)
        {
            return false;
        }

        entries.Clear();
        MarkTapped();
        return true;
    }

    public bool Publish()
    {
        listNotice |= UpdateTold() || tapped;
        itemNotice |= tapped ? SelectedId != toldId : !ItemComparer.Equals(SelectedItem, toldItem);
        toldId = SelectedId;
        toldItem = SelectedItem;
        return listNotice || itemNotice;
    }

    public async Task NotifyAsync(EventCallback<IReadOnlyList<TSelection>> itemsChanged, bool itemsBound, EventCallback<TItem?> itemChanged, bool itemBound)
    {
        var (list, single, byTap) = (listNotice, itemNotice, tapped);
        (listNotice, itemNotice, tapped) = (false, false, false);
        var items = told;
        var item = toldItem;
        if (byTap && itemsBound)
        {
            given.Clear();
            given.AddRange(items);
        }

        if (byTap && itemBound)
        {
            givenItem = item;
        }

        holding = list && single && itemsBound && itemBound;
        Task first;
        try
        {
            first = list ? itemsChanged.InvokeAsync(items) : Task.CompletedTask;
        }
        finally
        {
            holding = false;
        }

        await Task.WhenAll(first, single ? itemChanged.InvokeAsync(item) : Task.CompletedTask).ConfigureAwait(true);
    }

    protected abstract TSelection Create(TSeries? series, TItem item);

    protected abstract TSeries? SeriesOf(TSelection selection);

    protected abstract TItem ItemOf(TSelection selection);

    protected abstract bool HasSeries(TSeries series);

    protected abstract bool IsVisible(TSeries series);

    protected abstract bool HasItem(TSeries series, TItem item, long sequence);

    protected abstract long FindItem(TSeries series, TItem item, long after);

    protected bool Contains(TSeries owner, long sequence) => entries.Count switch
    {
        0 => false,
        1 => entries[0].Found && ReferenceEquals(entries[0].Owner, owner) && (entries[0].Sequence == sequence),
        _ => taken.Contains((owner, sequence))
    };

    private void MarkTapped()
    {
        tapped = true;
        shortened = false;
    }

    private void SetItem(TItem? item)
    {
        BeginSet();
        if (item is not null)
        {
            Append(null, item);
        }

        shortened = false;
    }

    private void SetItems(IReadOnlyList<TSelection> items)
    {
        BeginSet();
        var count = multiple ? items.Count : Math.Min(items.Count, 1);
        var copy = new TSelection[count];
        for (var i = 0; i < count; i++)
        {
            copy[i] = items[i];
            Append(SeriesOf(items[i]), ItemOf(items[i]));
        }

        told = copy;
        shortened = count < items.Count;
    }

    private void BeginSet()
    {
        (previous, entries) = (entries, previous);
        entries.Clear();
        taken.Clear();
    }

    private void Append(TSeries? series, TItem item)
    {
        for (var i = 0; i < previous.Count; i++)
        {
            var index = (entries.Count + i) % previous.Count;
            var entry = previous[index];
            if ((entry.Owner is not null) && ItemComparer.Equals(entry.Item, item) && ((series is null) || ReferenceEquals(series, entry.Owner)))
            {
                previous[index] = default;
                entries.Add(entry with { Series = series, Item = item, Found = false });
                return;
            }
        }

        entries.Add(new SelectionEntry<TSeries, TItem>(++lastId, series, item, null, -1, false));
    }

    private bool IsGiven(IReadOnlyList<TSelection> items)
    {
        if (items.Count != given.Count)
        {
            return false;
        }

        for (var i = 0; i < given.Count; i++)
        {
            if (!SelectionComparer.Equals(items[i], given[i]))
            {
                return false;
            }
        }

        return true;
    }

    private bool IsSelected(IReadOnlyList<TSelection> items)
    {
        if (items.Count != entries.Count)
        {
            return false;
        }

        for (var i = 0; i < entries.Count; i++)
        {
            if (!ReferenceEquals(SeriesOf(items[i]), entries[i].Series) || !ItemComparer.Equals(ItemOf(items[i]), entries[i].Item))
            {
                return false;
            }
        }

        return true;
    }

    private bool UpdateTold()
    {
        var changed = told.Length != entries.Count;
        var stale = changed;
        for (var i = 0; !changed && (i < entries.Count); i++)
        {
            var series = SeriesOf(told[i]);
            var same = ReferenceEquals(series, entries[i].Series);
            stale |= !same;
            changed = !ItemComparer.Equals(ItemOf(told[i]), entries[i].Item) || (!same && (series is not null) && (entries[i].Series is not null));
        }

        if (stale || changed)
        {
            told = new TSelection[entries.Count];
            for (var i = 0; i < told.Length; i++)
            {
                told[i] = Create(entries[i].Series, entries[i].Item);
            }
        }

        return changed;
    }

    private (TSeries? Owner, long Sequence) FindPoint(in SelectionEntry<TSeries, TItem> entry, bool category, ref bool blocked)
    {
        var requested = category ? null : entry.Series;
        var (hidden, hiddenSequence) = FindHeld(entry);
        if ((hidden is not null) && ((requested is not null) || IsVisible(hidden)))
        {
            return (hidden, hiddenSequence);
        }

        if ((requested is not null) && HasSeries(requested))
        {
            var sequence = FindFree(requested, entry.Item, ref blocked);
            return (sequence >= 0 ? requested : null, sequence);
        }

        foreach (var series in SeriesList)
        {
            var visible = IsVisible(series);
            if (!visible && (hidden is not null))
            {
                continue;
            }

            var sequence = FindFree(series, entry.Item, ref blocked);
            if (sequence < 0)
            {
                continue;
            }

            if (visible)
            {
                return (series, sequence);
            }

            hidden = series;
            hiddenSequence = sequence;
        }

        return (hidden, hiddenSequence);
    }

    private (TSeries? Owner, long Sequence) FindHeld(in SelectionEntry<TSeries, TItem> entry) =>
        (entry.Owner is { } owner) && HasSeries(owner) && !taken.Contains((owner, entry.Sequence)) && HasItem(owner, entry.Item, entry.Sequence)
            ? (owner, entry.Sequence)
            : (null, -1);

    private long FindFree(TSeries series, TItem item, ref bool blocked)
    {
        var sequence = FindItem(series, item, -1);
        while ((sequence >= 0) && taken.Contains((series, sequence)))
        {
            blocked = true;
            sequence = FindItem(series, item, sequence);
        }

        return sequence;
    }
}
