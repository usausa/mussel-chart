namespace MusselChart.Internal;

using Microsoft.AspNetCore.Components;

internal sealed class ChartItemSelection<TItem>
{
    private static readonly EqualityComparer<TItem> ItemComparer = EqualityComparer<TItem>.Default;

    private TItem? given;

    private bool enabled;

    private bool found;

    private bool notice;

    private bool followAnswer;

    public TItem? Item { get; private set; }

    public int Index { get; private set; } = -1;

    public void Apply(bool selectable, TItem? item)
    {
        if (selectable != enabled)
        {
            enabled = selectable;
            if (!selectable)
            {
                Clear();
            }
        }

        if (!ItemComparer.Equals(item, given))
        {
            given = item;
            if (!ItemComparer.Equals(item, Item))
            {
                Item = item;
                notice = false;
                found = false;
            }
        }
    }

    public void Resolve(bool selectable, IReadOnlyList<TItem> items)
    {
        if (!selectable || ItemComparer.Equals(Item, default))
        {
            Index = -1;
            found = false;
            return;
        }

        var index = (Index >= 0) && (Index < items.Count) && ItemComparer.Equals(items[Index], Item) ? Index : IndexOf(items, Item);
        if (index >= 0)
        {
            Index = index;
            found = true;
        }
        else if (found)
        {
            Clear();
        }
        else
        {
            Index = -1;
        }
    }

    public bool Toggle(int index, TItem item)
    {
        if (found && (index == Index))
        {
            return Clear();
        }

        if (!ItemComparer.Equals(item, Item))
        {
            Item = item;
            notice = true;
        }

        Index = index;
        found = true;
        return true;
    }

    public bool Clear()
    {
        var selected = !ItemComparer.Equals(Item, default);
        notice |= selected;
        Item = default;
        Index = -1;
        found = false;
        return selected;
    }

    public void FollowAnswer(bool bound) => followAnswer = bound;

    public async Task NotifyAsync(EventCallback<TItem?> changed)
    {
        var follow = followAnswer;
        followAnswer = false;
        if (notice)
        {
            notice = false;
            if (follow)
            {
                given = Item;
            }

            await changed.InvokeAsync(Item).ConfigureAwait(true);
        }
    }

    private static int IndexOf(IReadOnlyList<TItem> items, TItem? item)
    {
        for (var i = 0; i < items.Count; i++)
        {
            if (ItemComparer.Equals(items[i], item))
            {
                return i;
            }
        }

        return -1;
    }
}
