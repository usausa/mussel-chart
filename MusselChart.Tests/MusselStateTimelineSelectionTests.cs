namespace MusselChart;

using System.Collections;
using System.Reflection;

using AngleSharp.Dom;

using MusselChart.Internal;

public sealed class MusselStateTimelineSelectionTests : BunitContext
{
    private static readonly DateTime Origin = new(2026, 7, 1, 8, 0, 0, DateTimeKind.Utc);

    private static readonly StateItem[] Items =
    [
        new("A", Origin, "x"),
        new("A", Origin.AddHours(1), "x"),
        new("A", Origin.AddHours(2), "y"),
        new("B", Origin, "z"),
        new("A", Origin.AddHours(3), "x", Origin.AddHours(4)),
        new("B", Origin.AddHours(2), "z", Origin.AddHours(4))
    ];

    public MusselStateTimelineSelectionTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public async Task TappingABandSelectsItsItemAndFramesItWithoutDimmingTheOthers()
    {
        var selected = new List<StateItem?>();
        var cut = RenderItems(Items, selected);

        await Tap(cut, Middle(Band(cut, 1)));

        Assert.Equal([Items[2]], selected);
        var frame = cut.Find(".mussel-timeline-selection rect");
        Assert.Equal("mussel-mark-frame", frame.GetAttribute("class"));
        Assert.Equal(Bounds(Band(cut, 1)), Bounds(frame));
        Assert.True(frame.ParentElement!.ParentElement!.ClassList.Contains("mussel-pan"));
        Assert.Empty(cut.FindAll(".mussel-dimmed"));
    }

    [Fact]
    public async Task AMergedBandSelectsItsFirstItemWhereverItIsTapped()
    {
        var selected = new List<StateItem?>();
        var cut = RenderItems(Items, selected);
        var (x, y, width, _) = Numbers(Band(cut, 0));

        await Tap(cut, (x + width - 1, y + 1));
        var frame = Bounds(cut.Find(".mussel-timeline-selection rect"));
        await Tap(cut, (x, y));

        Assert.Equal([Items[0], null], selected);
        Assert.Equal(Bounds(Band(cut, 0)), frame);
        Assert.Empty(cut.FindAll(".mussel-timeline-selection"));
    }

    [Fact]
    public async Task ALaterItemOfAMergedBandFromTheParentFramesTheBandAndATapClearsIt()
    {
        var selected = new List<StateItem?>();
        var cut = RenderItems(Items, selected, static parameters => parameters.Add(static p => p.SelectedItem, Items[1]));

        var frame = Bounds(cut.Find(".mussel-timeline-selection rect"));
        await Tap(cut, Middle(Band(cut, 0)));

        Assert.Equal(Bounds(Band(cut, 0)), frame);
        Assert.Equal([null], selected);
        Assert.Empty(cut.FindAll(".mussel-timeline-selection"));
    }

    [Fact]
    public async Task ABandWithTwoSelectedItemsHasOneFrameAndATapClearsBoth()
    {
        var lists = new List<IReadOnlyList<StateItem>>();
        var cut = RenderItems(Items, [], parameters => parameters
            .Add(static p => p.MultiSelectEnabled, true)
            .Add(static p => p.SelectedItems, [Items[1], Items[2], Items[0]])
            .Add(static p => p.SelectedItemsChanged, lists.Add));

        var frames = cut.FindAll(".mussel-timeline-selection rect").Select(Bounds).ToList();
        var added = await Tap(cut, Middle(Band(cut, 0)));

        Assert.Equal([Bounds(Band(cut, 0)), Bounds(Band(cut, 1))], frames);
        Assert.False(added);
        Assert.Equal([[Items[2]]], lists);
        Assert.Equal(Bounds(Band(cut, 1)), Bounds(Assert.Single(cut.FindAll(".mussel-timeline-selection rect"))));
    }

    [Fact]
    public async Task WithoutMergingEveryItemHasItsOwnBand()
    {
        var selected = new List<StateItem?>();
        var cut = RenderItems(Items, selected, static parameters => parameters.Add(static p => p.MergeValues, false));

        await Tap(cut, Middle(Band(cut, 1)));

        Assert.Equal([Items[1]], selected);
        Assert.Equal(Bounds(Band(cut, 1)), Bounds(cut.Find(".mussel-timeline-selection rect")));
    }

    [Fact]
    public async Task TheSelectionGoesWithTheFirstItemOfItsBandEvenWhenTheBandStays()
    {
        var selected = new List<StateItem?>();
        var cut = RenderItems(Items, selected);
        await Tap(cut, Middle(Band(cut, 0)));

        cut.Render(static parameters => parameters.Add(static p => p.Items, Items[1..]));

        Assert.Equal([Items[0], null], selected);
        Assert.Equal(4, cut.FindAll(".mussel-timeline-bands rect").Count);
        Assert.Empty(cut.FindAll(".mussel-timeline-selection"));
    }

    [Fact]
    public async Task EverySelectedBandIsFramedInAnyRow()
    {
        var lists = new List<IReadOnlyList<StateItem>>();
        var cut = RenderItems(Items, [], parameters => parameters.Add(static p => p.MultiSelectEnabled, true).Add(static p => p.SelectedItemsChanged, lists.Add));

        await Tap(cut, Middle(Band(cut, 3)));
        await Tap(cut, Middle(Band(cut, 2)));

        Assert.Equal([[Items[3]], [Items[3], Items[4]]], lists);
        Assert.Equal([Bounds(Band(cut, 3)), Bounds(Band(cut, 2))], cut.FindAll(".mussel-timeline-selection rect").Select(Bounds));
    }

    [Fact]
    public async Task ATapTellsWhetherItSelectedABand()
    {
        var cut = RenderItems(Items, []);

        Assert.Equal(
            [true, true, false, true, false, false],
            new[] { await Tap(cut, Middle(Band(cut, 0))), await Tap(cut, Middle(Band(cut, 1))), await Tap(cut, Middle(Band(cut, 1))), await Tap(cut, Middle(Band(cut, 0))), await Tap(cut, (-1, -1)), await Tap(cut, (-1, -1)) });
        cut.Render(static parameters => parameters.Add(static p => p.SelectionMode, ChartSelectionMode.None));
        Assert.Null(await Tap(cut, Middle(Band(cut, 0))));
    }

    [Fact]
    public async Task ATapBesideTheBandsClearsTheSelection()
    {
        var selected = new List<StateItem?>();
        var cut = RenderItems(Items, selected, static parameters => parameters.Add(static p => p.RowHeight, 0.5).Add(static p => p.Maximum, Origin.AddHours(5)));
        var (x, y, width, height) = Numbers(Band(cut, 2));

        (double X, double Y)[] outside = [(x + width, y), (x, y + height), (x, y - 1), (Numbers(Band(cut, 0)).X - 1, y)];
        foreach (var point in outside)
        {
            await Tap(cut, Middle(Band(cut, 0)));
            await Tap(cut, point);
        }

        await Tap(cut, (x, y));

        Assert.Equal([Items[0], null, Items[0], null, Items[0], null, Items[0], null, Items[4]], selected);
    }

    [Fact]
    public async Task BandsOutOfTheRangeAreNeitherHitNorFramedButStaySelected()
    {
        var selected = new List<StateItem?>();
        var cut = RenderItems(Items, selected, static parameters => parameters
            .Add(static p => p.Minimum, Origin.AddMinutes(150))
            .Add(static p => p.Maximum, Origin.AddMinutes(170))
            .Add(static p => p.SelectedItem, Items[4]));

        var hidden = cut.FindAll(".mussel-timeline-selection").Count;
        cut.Render(static parameters => parameters.Add(static p => p.Maximum, Origin.AddHours(4)));
        var shown = Bounds(cut.Find(".mussel-timeline-selection rect"));
        await Tap(cut, Middle(Band(cut, 0)));

        Assert.Equal(0, hidden);
        Assert.Equal(Bounds(Band(cut, 1)), shown);
        Assert.Equal([Items[2]], selected);
    }

    [Fact]
    public async Task AnItemWithoutABandHasNoFrameAndStaysSelected()
    {
        StateItem[] items = [new("A", Origin, "x"), new("A", Origin.AddHours(1), null), new("A", Origin.AddHours(2), "y", Origin.AddHours(3))];
        var selected = new List<StateItem?>();
        var cut = RenderItems(items, selected, parameters => parameters.Add(static p => p.SelectedItem, items[1]));

        var frames = cut.FindAll(".mussel-timeline-selection").Count;
        cut.Render();
        var before = selected.Count;
        await Tap(cut, Middle(Band(cut, 1)));

        Assert.Equal(0, frames);
        Assert.Equal(0, before);
        Assert.Equal([items[2]], selected);
    }

    [Fact]
    public async Task AnItemThatIsNotThereYetHasNoFrameAndATapAddsToIt()
    {
        var lists = new List<IReadOnlyList<StateItem>>();
        var later = new StateItem("C", Origin, "w", Origin.AddHours(1));
        var cut = RenderItems(Items, [], parameters => parameters
            .Add(static p => p.MultiSelectEnabled, true)
            .Add(static p => p.SelectedItems, [later])
            .Add(static p => p.SelectedItemsChanged, lists.Add));

        var before = cut.FindAll(".mussel-timeline-selection").Count;
        await Tap(cut, Middle(Band(cut, 1)));
        cut.Render(parameters => parameters.Add(static p => p.Items, [.. Items, later]).Add(static p => p.SelectedItems, lists[0]));

        Assert.Equal(0, before);
        Assert.Equal([[later, Items[2]]], lists);
        Assert.Equal(2, cut.FindAll(".mussel-timeline-selection rect").Count);
    }

    [Fact]
    public void WithoutStatesTheSelectedItemHasNoFrame()
    {
        var cut = Render<MusselStateTimelineView<StateItem>>(static parameters => parameters
            .Add(static p => p.Items, Items)
            .Add(static p => p.Start, static x => x.Start)
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItem, Items[0]));

        Assert.Empty(cut.FindAll(".mussel-timeline-selection"));
        Assert.Empty(cut.FindAll(".mussel-timeline-bands rect"));
    }

    [Fact]
    public async Task ATapRightAfterAPushPicksFromWhatIsDrawn()
    {
        var buffer = new ChartRingBuffer<StateItem>(3);
        foreach (var item in Items[..3])
        {
            buffer.Push(item);
        }

        var selected = new List<StateItem?>();
        var cut = RenderItems(buffer, selected, static parameters => parameters.Add(static p => p.Maximum, Origin.AddHours(4)));
        var (x, y) = Middle(Band(cut, 1));

        await cut.InvokeAsync(() =>
        {
            buffer.Push(Items[3]);
            return new ChartScriptBridge(cut.Instance).OnTapAsync(x, y);
        });

        Assert.Equal([Items[2]], selected);
    }

    [Fact]
    public async Task TheFrameKeepsItsKeyWhenTheItemsMove()
    {
        var cut = RenderItems(Items, []);
        await Tap(cut, Middle(Band(cut, 1)));
        var before = Bounds(cut.Find(".mussel-timeline-selection rect"));
        var key = Assert.Single(FrameKeys(cut));

        cut.Render(static parameters => parameters.Add(static p => p.Items, [Items[3], Items[0], Items[2], Items[4]]));

        var after = Bounds(cut.Find(".mussel-timeline-selection rect"));
        Assert.NotEqual(before, after);
        Assert.Equal([key], FrameKeys(cut));
        Assert.Contains(after, cut.FindAll(".mussel-timeline-bands rect").Where(static x => x.GetAttribute("data-tip")!.Contains("\"y\"", StringComparison.Ordinal)).Select(Bounds));
    }

    [Fact]
    public async Task TheRangeIsStillReportedWithASelection()
    {
        var ranges = new List<ChartTimeRange>();
        var selected = new List<StateItem?>();
        var cut = RenderItems(Items, selected, parameters => parameters.Add(static p => p.TimeRangeSelected, ranges.Add));
        var (x, _, width, _) = Numbers(Band(cut, 0));
        await Tap(cut, Middle(Band(cut, 0)));

        await cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnRangeAsync(x, x + width));

        Assert.Equal([Items[0]], selected);
        Assert.Equal(Origin, Assert.Single(ranges).Start);
        Assert.Single(cut.FindAll(".mussel-timeline-selection rect"));
    }

    [Fact]
    public void NothingIsSelectedWithoutASelectionMode()
    {
        var cut = RenderItems(Items, [], static parameters => parameters.Add(static p => p.SelectedItem, Items[2]), ChartSelectionMode.None);

        Assert.Empty(cut.FindAll(".mussel-timeline-selection"));
        Assert.False(cut.Find(".mussel-view-plot").HasAttribute("data-select"));
    }

    [Fact]
    public async Task TheItemAndTheListAreBoundLikeTheOtherViews()
    {
        var item = Items[4];
        IReadOnlyList<StateItem> list = [Items[4]];
        var cut = Render<MusselStateTimelineView<StateItem>>(parameters => Configure(parameters, Items)
            .Add(static p => p.SelectionMode, ChartSelectionMode.Category)
            .Bind(static p => p.SelectedItem, item, x => item = x)
            .Bind(static p => p.SelectedItems, list, x => list = x));

        await Tap(cut, Middle(Band(cut, 1)));
        cut.Render(parameters => parameters.Add(static p => p.SelectedItem, item).Add(static p => p.SelectedItems, list));

        Assert.Equal(Items[2], item);
        Assert.Equal([Items[2]], list);
        Assert.Equal(Bounds(Band(cut, 1)), Bounds(Assert.Single(cut.FindAll(".mussel-timeline-selection rect"))));
    }

    private static Task<bool?> Tap(IRenderedComponent<MusselStateTimelineView<StateItem>> cut, (double X, double Y) point) =>
        cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnTapAsync(point.X, point.Y));

    private static IElement Band(IRenderedComponent<MusselStateTimelineView<StateItem>> cut, int index) => cut.FindAll(".mussel-timeline-bands rect")[index];

    private static (double X, double Y, double Width, double Height) Numbers(IElement element) =>
        (Number(element, "x"), Number(element, "y"), Number(element, "width"), Number(element, "height"));

    private static (double X, double Y) Middle(IElement element)
    {
        var (x, y, width, height) = Numbers(element);
        return (x + (width / 2), y + (height / 2));
    }

    private static (string? X, string? Y, string? Width, string? Height) Bounds(IElement element) =>
        (element.GetAttribute("x"), element.GetAttribute("y"), element.GetAttribute("width"), element.GetAttribute("height"));

    private static object?[] FrameKeys(IRenderedComponent<MusselStateTimelineView<StateItem>> cut) =>
        [.. ((IList)typeof(MusselStateTimelineView<StateItem>).GetField("frames", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(cut.Instance)!).Cast<object>().Select(static x => x.GetType().GetProperty("Id")!.GetValue(x))];

    private static double Number(IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);

    private static ComponentParameterCollectionBuilder<MusselStateTimelineView<StateItem>> Configure(ComponentParameterCollectionBuilder<MusselStateTimelineView<StateItem>> parameters, IReadOnlyList<StateItem> items) =>
        parameters
            .Add(static p => p.Items, items)
            .Add(static p => p.Row, static x => x.Row)
            .Add(static p => p.Start, static x => x.Start)
            .Add(static p => p.End, static x => x.End)
            .Add(static p => p.State, static x => x.State)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc);

    private IRenderedComponent<MusselStateTimelineView<StateItem>> RenderItems(IReadOnlyList<StateItem> items, List<StateItem?> selected, Action<ComponentParameterCollectionBuilder<MusselStateTimelineView<StateItem>>>? configure = null, ChartSelectionMode mode = ChartSelectionMode.Item)
    {
        return Render<MusselStateTimelineView<StateItem>>(parameters =>
        {
            Configure(parameters, items).Add(static p => p.SelectedItemChanged, selected.Add).Add(static p => p.SelectionMode, mode);
            configure?.Invoke(parameters);
        });
    }
}
