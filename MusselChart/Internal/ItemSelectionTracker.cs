namespace MusselChart.Internal;

internal sealed class ItemSelectionTracker<TItem> : SelectionTracker<TItem, object, TItem>
{
    private static readonly EqualityComparer<TItem> ItemComparer = EqualityComparer<TItem>.Default;

    private readonly object[] owners = [new()];

    private readonly List<int> indexes = [];

    private IReadOnlyList<TItem> source = [];

    public IReadOnlyList<int> Indexes => indexes;

    protected override IReadOnlyList<object> SeriesList => owners;

    public void Resolve(bool selectable, IReadOnlyList<TItem> items)
    {
        indexes.Clear();
        if (!selectable)
        {
            return;
        }

        source = items;
        Resolve(true);
        for (var i = 0; i < Count; i++)
        {
            if (this[i].Found)
            {
                indexes.Add((int)this[i].Sequence);
            }
        }
    }

    public bool Toggle(int index, TItem item)
    {
        for (var i = 0; i < Count; i++)
        {
            if (this[i].Found && (this[i].Sequence == index))
            {
                RemoveAt(i);
                return false;
            }
        }

        Add(null, item, owners[0], index);
        return true;
    }

    public bool Contains(int index) => Contains(owners[0], index);

    protected override TItem Create(object? series, TItem item) => item;

    protected override object? SeriesOf(TItem selection) => null;

    protected override TItem ItemOf(TItem selection) => selection;

    protected override bool HasSeries(object series) => true;

    protected override bool IsVisible(object series) => true;

    protected override bool HasItem(object series, TItem item, long sequence) => (sequence < source.Count) && ItemComparer.Equals(source[(int)sequence], item);

    protected override long FindItem(object series, TItem item, long after)
    {
        for (var i = (int)after + 1; i < source.Count; i++)
        {
            if (ItemComparer.Equals(source[i], item))
            {
                return i;
            }
        }

        return -1;
    }
}
