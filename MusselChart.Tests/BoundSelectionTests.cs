namespace MusselChart;

using AngleSharp.Dom;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

using MusselChart.Internal;

public sealed class BoundSelectionTests : BunitContext
{
    private static readonly ChartEntry[] Entries = [new("A", 40), new("B", 30), new("C", 20), new("D", 10)];

    public BoundSelectionTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public async Task ATapNeverDrawsTheOldItemAgainWhileTheAppTakesTheListAndTheItem()
    {
        var host = RenderHost(false);
        var view = host.FindComponent<MusselRadialBarView>();
        var drawn = new List<string>();
        view.OnMarkupUpdated += (_, _) => drawn.Add(Selected(view));

        await Tap(view, 0);
        await Tap(view, 2);
        await Tap(view, 2);

        Assert.Equal(["A", "C", string.Empty], drawn.Where((x, i) => (i == 0) || (x != drawn[i - 1])));
        Assert.Equal(["items A", "item A", "items C", "item C", "items ", "item "], host.Instance.Calls);
        Assert.Null(host.Instance.Item);
    }

    [Fact]
    public async Task ARenderBetweenTheTwoCallbacksDoesNotTakeTheOldItem()
    {
        string[] source = ["A", "B"];
        var tracker = new ItemSelectionTracker<string>();
        IReadOnlyList<string> items = ["A"];
        var item = "A";
        var drawn = new List<int>();

        void Draw()
        {
            tracker.Apply(true, false, item, items);
            tracker.Resolve(true, source);
            drawn.AddRange(tracker.Indexes);
        }

        Draw();
        tracker.Publish();
        await tracker.NotifyAsync(default, true, default, true);
        tracker.Toggle(1, "B");
        tracker.Publish();
        await tracker.NotifyAsync(
            EventCallback.Factory.Create<IReadOnlyList<string>>(this, x =>
            {
                items = x;
                Draw();
            }),
            true,
            EventCallback.Factory.Create<string?>(this, x =>
            {
                item = x;
                Draw();
            }),
            true);

        Assert.Equal([0, 1, 1], drawn);
        Assert.Equal("B", item);
        Assert.Equal(["B"], items);
    }

    [Fact]
    public async Task AListTheAppShortensIsShownAndTheNextTapStartsFromIt()
    {
        var host = RenderHost(true, static items => items.Count > 2 ? [.. items.Skip(items.Count - 2)] : items);
        var view = host.FindComponent<MusselRadialBarView>();

        await Tap(view, 0);
        await Tap(view, 1);
        await Tap(view, 2);
        var shown = Selected(view);
        await Tap(view, 3);

        Assert.Equal("BC", shown);
        Assert.Equal("CD", Selected(view));
        Assert.Equal([Entries[2], Entries[3]], host.Instance.Items);
        Assert.Equal(Entries[2], host.Instance.Item);
        Assert.Equal(["items A", "item A", "items AB", "items ABC", "item B", "items BCD", "item C"], host.Instance.Calls);
    }

    [Fact]
    public async Task ARefusedListIsNotShownAndIsNotToldAgain()
    {
        var host = RenderHost(true, static items => items.Count > 1 ? [items[0]] : items);
        var view = host.FindComponent<MusselRadialBarView>();

        await Tap(view, 0);
        await Tap(view, 1);
        view.Render();

        Assert.Equal("A", Selected(view));
        Assert.Equal(["items A", "item A", "items AB"], host.Instance.Calls);
    }

    [Fact]
    public async Task AnAppThatRefusesEverythingShowsNothingAndIsToldOncePerTap()
    {
        var host = RenderHost(true, static _ => [], static _ => null);
        var view = host.FindComponent<MusselRadialBarView>();

        await Tap(view, 0);
        await Tap(view, 1);

        Assert.Equal(string.Empty, Selected(view));
        Assert.Equal(["items A", "item A", "items B", "item B"], host.Instance.Calls);
    }

    [Fact]
    public async Task AnItemThatLeftTheDataStaysClearedWhenTheAppKeepsIt()
    {
        var host = RenderHost(true, takeItem: static x => x ?? Entries[1]);
        var view = host.FindComponent<MusselRadialBarView>();
        await Tap(view, 1);

        await host.InvokeAsync(() => host.Render(static parameters => parameters.Add(static p => p.Data, [Entries[0], Entries[2]])));
        await host.InvokeAsync(() => host.Render(static parameters => parameters.Add(static p => p.Data, Entries)));

        Assert.Equal(string.Empty, Selected(view));
        Assert.Equal(["items B", "item B", "items ", "item "], host.Instance.Calls);
    }

    [Fact]
    public async Task TheAppSettingTheItemGetsTheListAndTheOtherWayAround()
    {
        var host = RenderHost(true);
        var view = host.FindComponent<MusselRadialBarView>();

        await host.InvokeAsync(() => host.Instance.Set(host.Instance.Items, Entries[1]));
        var byItem = (Selected(view), host.Instance.Items);
        await host.InvokeAsync(() => host.Instance.Set([Entries[3], Entries[0]], host.Instance.Item));

        Assert.Equal("B", byItem.Item1);
        Assert.Equal([Entries[1]], byItem.Items);
        Assert.Equal("AD", Selected(view));
        Assert.Equal(Entries[3], host.Instance.Item);
        Assert.Equal(["items B", "item D"], host.Instance.Calls);
    }

    [Fact]
    public async Task TurningMultiSelectOffGivesTheAppTheShorterList()
    {
        var host = RenderHost(true);
        var view = host.FindComponent<MusselRadialBarView>();
        await Tap(view, 2);
        await Tap(view, 0);
        host.Instance.Calls.Clear();

        await host.InvokeAsync(() => host.Render(static parameters => parameters.Add(static p => p.Multiple, false)));

        Assert.Equal("C", Selected(view));
        Assert.Equal([Entries[2]], host.Instance.Items);
        Assert.Equal(["items C"], host.Instance.Calls);
    }

    [Fact]
    public void AListGivenWhileMultiSelectIsOffIsNotWrittenBack()
    {
        var host = RenderHost(false, items: [Entries[1], Entries[2]]);

        Assert.Equal("B", Selected(host.FindComponent<MusselRadialBarView>()));
        Assert.Equal([Entries[1], Entries[2]], host.Instance.Items);
        Assert.Equal(["item B"], host.Instance.Calls);
    }

    [Fact]
    public async Task ZeroIsAnItemLikeAnyOtherAndTheEmptyListIsNoSelection()
    {
        var calls = new List<string>();
        var cut = Render<MusselHeatmapView<int>>(parameters => parameters
            .Add(static p => p.Items, [0, 1, 2])
            .Add(static p => p.Row, static _ => "Row")
            .Add(static p => p.Column, static x => x.ToString(CultureInfo.InvariantCulture))
            .Add(static p => p.Value, static x => x + 1)
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItemsChanged, items => calls.Add("items " + String.Join(' ', items)))
            .Add(static p => p.SelectedItemChanged, item => calls.Add("item " + item.ToString(CultureInfo.InvariantCulture))));
        var before = Frames(cut).Length;

        await Tap(cut, 0);
        var zero = Frames(cut);
        await Tap(cut, 0);
        var cleared = Frames(cut).Length;
        await cut.InvokeAsync(() => cut.Render(static parameters => parameters.Add(static p => p.SelectedItem, 2)));
        var two = Frames(cut);
        await cut.InvokeAsync(() => cut.Render(static parameters => parameters.Add(static p => p.SelectedItem, 0)));

        Assert.Equal(0, before);
        Assert.Equal([CellX(cut, 0)], zero);
        Assert.Equal(0, cleared);
        Assert.Equal([CellX(cut, 2)], two);
        Assert.Equal([CellX(cut, 0)], Frames(cut));
        Assert.Equal(["items 0", "item 0", "items ", "item 0", "items 2", "items 0"], calls);
    }

    [Fact]
    public void AListWithZeroSelectsTheItemThatIsZero()
    {
        var cut = Render<MusselHeatmapView<int>>(static parameters => parameters
            .Add(static p => p.Items, [0, 1, 2])
            .Add(static p => p.Row, static _ => "Row")
            .Add(static p => p.Column, static x => x.ToString(CultureInfo.InvariantCulture))
            .Add(static p => p.Value, static x => x + 1)
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.MultiSelectEnabled, true)
            .Add(static p => p.SelectedItems, [2, 0]));

        Assert.Equal([CellX(cut, 2), CellX(cut, 0)], Frames(cut));
    }

    private static Task<bool?> Tap(IRenderedComponent<MusselRadialBarView> view, int ring)
    {
        var path = view.FindAll("g.mussel-ring")[ring].QuerySelector("path:not(.mussel-radial-track)")!.GetAttribute("d")!;
        var start = path[1..path.IndexOf('A', StringComparison.Ordinal)].Split(' ');
        return view.InvokeAsync(() => new ChartScriptBridge(view.Instance).OnTapAsync(Double.Parse(start[0], CultureInfo.InvariantCulture), Double.Parse(start[1], CultureInfo.InvariantCulture)));
    }

    private static Task<bool?> Tap(IRenderedComponent<MusselHeatmapView<int>> cut, int index)
    {
        var cell = cut.FindAll(".mussel-heat-cells rect")[index];
        return cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnTapAsync(Middle(cell, "x", "width"), Middle(cell, "y", "height")));
    }

    private static double Middle(IElement cell, string start, string size) =>
        Double.Parse(cell.GetAttribute(start)!, CultureInfo.InvariantCulture) + (Double.Parse(cell.GetAttribute(size)!, CultureInfo.InvariantCulture) / 2);

    private static string? CellX(IRenderedComponent<MusselHeatmapView<int>> cut, int index) => cut.FindAll(".mussel-heat-cells rect")[index].GetAttribute("x");

    private static string?[] Frames(IRenderedComponent<MusselHeatmapView<int>> cut) => [.. cut.FindAll(".mussel-heat-selection rect").Select(static x => x.GetAttribute("x"))];

    private static string Selected(IRenderedComponent<MusselRadialBarView> view)
    {
        var rings = view.FindAll("g.mussel-ring").Select(static x => x.ClassList.Contains("mussel-dimmed")).ToArray();
        return rings.Contains(true) ? String.Concat(rings.Select(static (x, i) => x ? null : Entries[i].Label)) : string.Empty;
    }

    private IRenderedComponent<SelectionHost> RenderHost(bool multiple, Func<IReadOnlyList<ChartEntry>, IReadOnlyList<ChartEntry>>? takeItems = null, Func<ChartEntry?, ChartEntry?>? takeItem = null, IReadOnlyList<ChartEntry>? items = null) =>
        Render<SelectionHost>(parameters => parameters
            .Add(static p => p.Multiple, multiple)
            .Add(static p => p.Items, items ?? [])
            .Add(static p => p.TakeItems, takeItems ?? (static x => x))
            .Add(static p => p.TakeItem, takeItem ?? (static x => x)));

    public sealed class SelectionHost : ComponentBase
    {
        [Parameter]
        public bool Multiple { get; set; }

        [Parameter]
        public IReadOnlyList<ChartEntry> Items { get; set; } = [];

        [Parameter]
        public Func<IReadOnlyList<ChartEntry>, IReadOnlyList<ChartEntry>> TakeItems { get; set; } = static x => x;

        [Parameter]
        public Func<ChartEntry?, ChartEntry?> TakeItem { get; set; } = static x => x;

        [Parameter]
        public IReadOnlyList<ChartEntry> Data { get; set; } = Entries;

        public ChartEntry? Item { get; private set; }

        public ICollection<string> Calls { get; } = [];

        public void Set(IReadOnlyList<ChartEntry> items, ChartEntry? item)
        {
            Items = items;
            Item = item;
            StateHasChanged();
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<MusselRadialBarView>(0);
            builder.AddComponentParameter(1, nameof(MusselRadialBarView.Items), Data);
            builder.AddComponentParameter(2, nameof(MusselRadialBarView.SelectionMode), ChartSelectionMode.Item);
            builder.AddComponentParameter(3, nameof(MusselRadialBarView.MultiSelectEnabled), Multiple);
            builder.AddComponentParameter(4, nameof(MusselRadialBarView.SelectedItems), Items);
            builder.AddComponentParameter(5, nameof(MusselRadialBarView.SelectedItemsChanged), EventCallback.Factory.Create<IReadOnlyList<ChartEntry>>(this, ChangeItems));
            builder.AddComponentParameter(6, nameof(MusselRadialBarView.SelectedItem), Item);
            builder.AddComponentParameter(7, nameof(MusselRadialBarView.SelectedItemChanged), EventCallback.Factory.Create<ChartEntry?>(this, ChangeItem));
            builder.CloseComponent();
        }

        private void ChangeItems(IReadOnlyList<ChartEntry> items)
        {
            Calls.Add("items " + String.Concat(items.Select(static x => x.Label)));
            Items = TakeItems(items);
        }

        private void ChangeItem(ChartEntry? item)
        {
            Calls.Add("item " + item?.Label);
            Item = TakeItem(item);
        }
    }
}
