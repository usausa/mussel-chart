namespace MusselChart;

using System.Collections;
using System.Reflection;

using AngleSharp.Dom;

using MusselChart.Internal;

public sealed class MusselHeatmapSelectionTests : BunitContext
{
    private static readonly HeatItem[] Items =
    [
        new("Mon", "0", 1),
        new("Mon", "1", 2),
        new("Tue", "0", 3)
    ];

    public MusselHeatmapSelectionTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public async Task TappingACellSelectsItsItemAndFramesItWithoutDimmingTheOthers()
    {
        var selected = new List<HeatItem?>();
        var cut = RenderMatrix(Items, selected);

        await Tap(cut, Middle(Cell(cut, 1)));

        Assert.Equal([Items[1]], selected);
        var frame = cut.Find(".mussel-heat-selection rect");
        Assert.Equal("mussel-mark-frame", frame.GetAttribute("class"));
        Assert.Equal(Bounds(Cell(cut, 1)), Bounds(frame));
        Assert.Empty(cut.FindAll(".mussel-dimmed"));
    }

    [Fact]
    public async Task EverySelectedCellIsFramedAndOnlyTheAddedFrameIsNew()
    {
        var lists = new List<IReadOnlyList<HeatItem>>();
        var cut = RenderMatrix(Items, [], parameters => parameters.Add(static p => p.MultiSelectEnabled, true).Add(static p => p.SelectedItemsChanged, lists.Add));

        await Tap(cut, Middle(Cell(cut, 2)));
        var first = FrameKeys(cut);
        await Tap(cut, Middle(Cell(cut, 0)));
        var second = FrameKeys(cut);
        var bounds = cut.FindAll(".mussel-heat-selection rect").Select(Bounds).ToList();
        var cells = new[] { Bounds(Cell(cut, 2)), Bounds(Cell(cut, 0)) };
        cut.Render(static parameters => parameters.Add(static p => p.Items, [Items[1], Items[2], Items[0]]));
        var moved = FrameKeys(cut);
        await Tap(cut, Middle(CellOf(cut, "Tue 0")));

        Assert.Equal([.. first, second[1]], second);
        Assert.NotEqual(second[0], second[1]);
        Assert.Equal(cells, bounds);
        Assert.Equal(second, moved);
        Assert.Equal([second[1]], FrameKeys(cut));
        Assert.Equal([[Items[2]], [Items[2], Items[0]], [Items[0]]], lists);
    }

    [Fact]
    public async Task ATapTellsWhetherItSelectedACell()
    {
        var cut = RenderMatrix(Items, []);

        Assert.Equal(
            [true, true, false, true, false],
            new[] { await Tap(cut, Middle(Cell(cut, 0))), await Tap(cut, Middle(Cell(cut, 1))), await Tap(cut, Middle(Cell(cut, 1))), await Tap(cut, Middle(Cell(cut, 0))), await Tap(cut, (-1, -1)) });
        cut.Render(static parameters => parameters.Add(static p => p.SelectionMode, ChartSelectionMode.None));
        Assert.Null(await Tap(cut, Middle(Cell(cut, 0))));
    }

    [Fact]
    public async Task ItemsOutOfCellOrderAreFoundByTheirCell()
    {
        var selected = new List<HeatItem?>();
        var cut = RenderMatrix([Items[2], Items[0], Items[1]], selected);
        var cell = CellOf(cut, "Mon 1");

        await Tap(cut, Middle(cell));

        Assert.Equal([Items[1]], selected);
        Assert.Equal(Bounds(cell), Bounds(cut.Find(".mussel-heat-selection rect")));
    }

    [Fact]
    public async Task ACellIsFoundInAGridWiderThanItIsTall()
    {
        var selected = new List<HeatItem?>();
        var cut = RenderMatrix([.. Items, new("Mon", "2", 4)], selected);

        await Tap(cut, Middle(CellOf(cut, "Tue 0")));

        Assert.Equal([Items[2]], selected);
    }

    [Fact]
    public async Task TheGapAfterACellBelongsToIt()
    {
        var selected = new List<HeatItem?>();
        var cut = RenderMatrix(Items, selected, static parameters => parameters.Add(static p => p.CellGap, 4));
        var cell = Cell(cut, 0);

        await Tap(cut, (Number(cell, "x") + Number(cell, "width") + 2, Number(cell, "y") + Number(cell, "height") + 2));

        Assert.Equal([Items[0]], selected);
    }

    [Fact]
    public async Task TappingTheSelectedCellAgainOrACellWithoutAValueClearsIt()
    {
        var selected = new List<HeatItem?>();
        var cut = RenderMatrix(Items, selected);

        await Tap(cut, Middle(Cell(cut, 2)));
        await Tap(cut, Middle(Cell(cut, 2)));
        await Tap(cut, Middle(Cell(cut, 0)));
        await Tap(cut, Middle(cut.Find(".mussel-heat-empty")));

        Assert.Equal([Items[2], null, Items[0], null], selected);
        Assert.Empty(cut.FindAll(".mussel-heat-selection"));
    }

    [Fact]
    public async Task AnItemWithoutAValueCannotBeSelected()
    {
        var selected = new List<HeatItem?>();
        var cut = RenderMatrix([.. Items, new("Tue", "1", Double.NaN)], selected);

        await Tap(cut, Middle(CellOf(cut, "Mon 0")));
        await Tap(cut, Middle(CellOf(cut, "Tue 1")));

        Assert.Equal([Items[0], null], selected);
    }

    [Fact]
    public async Task ATapRightAfterAPushPicksFromWhatIsDrawn()
    {
        var buffer = new ChartRingBuffer<HeatItem>(3);
        foreach (var item in Items)
        {
            buffer.Push(item);
        }

        var selected = new List<HeatItem?>();
        var cut = RenderMatrix(buffer, selected);
        var (x, y) = Middle(CellOf(cut, "Mon 1"));

        await cut.InvokeAsync(() =>
        {
            buffer.Push(new HeatItem("Wed", "0", 4));
            return new ChartScriptBridge(cut.Instance).OnTapAsync(x, y);
        });

        Assert.Equal([Items[1]], selected);
    }

    [Fact]
    public async Task TheFrameFollowsItsItemAndGoesWithIt()
    {
        var selected = new List<HeatItem?>();
        var cut = RenderMatrix(Items, selected);
        await Tap(cut, Middle(Cell(cut, 1)));

        var before = Bounds(cut.Find(".mussel-heat-selection rect"));

        cut.Render(static parameters => parameters.Add(static p => p.Items, [Items[1], Items[0], Items[2]]));
        var moved = Bounds(cut.Find(".mussel-heat-selection rect"));
        var tip = cut.FindAll(".mussel-heat-cells rect").Single(x => Bounds(x) == moved).GetAttribute("data-tip");
        cut.Render(static parameters => parameters.Add(static p => p.Items, [Items[0], Items[2]]));

        Assert.NotEqual(before, moved);
        Assert.Contains("Mon 1", tip, StringComparison.Ordinal);
        Assert.Equal([Items[1], null], selected);
        Assert.Empty(cut.FindAll(".mussel-heat-selection"));
    }

    [Fact]
    public void ACalendarFramesTheDayOfTheItemFromTheParent()
    {
        DayItem[] days = [new(new DateTime(2026, 3, 4, 0, 0, 0, DateTimeKind.Unspecified), 1), new(new DateTime(2026, 3, 17, 0, 0, 0, DateTimeKind.Unspecified), 2)];
        var selected = new List<DayItem?>();
        var cut = Render<MusselHeatmapView<DayItem>>(parameters => parameters
            .Add(static p => p.Items, days)
            .Add(static p => p.Date, static x => x.Date)
            .Add(static p => p.Value, static x => x.Value)
            .Add(static p => p.LayoutMode, ChartHeatmapLayoutMode.Calendar)
            .Add(static p => p.SelectionMode, ChartSelectionMode.Category)
            .Add(static p => p.SelectedItem, days[1])
            .Add(static p => p.SelectedItemChanged, selected.Add)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));

        var frame = Bounds(cut.Find(".mussel-heat-selection rect"));

        Assert.Contains("03/17/2026", cut.FindAll(".mussel-heat-cells rect").Single(x => Bounds(x) == frame).GetAttribute("data-tip"), StringComparison.Ordinal);
        Assert.Empty(selected);
    }

    private static Task<bool?> Tap<TItem>(IRenderedComponent<MusselHeatmapView<TItem>> cut, (double X, double Y) point) =>
        cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnTapAsync(point.X, point.Y));

    private static IElement Cell(IRenderedComponent<MusselHeatmapView<HeatItem>> cut, int index) =>
        cut.FindAll(".mussel-heat-cells rect:not(.mussel-heat-empty)")[index];

    private static IElement CellOf(IRenderedComponent<MusselHeatmapView<HeatItem>> cut, string text) =>
        cut.FindAll(".mussel-heat-cells rect").Single(x => x.GetAttribute("data-tip")!.Contains(text, StringComparison.Ordinal));

    private static (double X, double Y) Middle(IElement cell) =>
        (Number(cell, "x") + (Number(cell, "width") / 2), Number(cell, "y") + (Number(cell, "height") / 2));

    private static (string? X, string? Y, string? Width, string? Height) Bounds(IElement element) =>
        (element.GetAttribute("x"), element.GetAttribute("y"), element.GetAttribute("width"), element.GetAttribute("height"));

    private static object?[] FrameKeys(IRenderedComponent<MusselHeatmapView<HeatItem>> cut) =>
        [.. ((IList)typeof(MusselHeatmapView<HeatItem>).GetField("frames", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(cut.Instance)!).Cast<object>().Select(static x => x.GetType().GetProperty("Id")!.GetValue(x))];

    private static double Number(IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);

    private IRenderedComponent<MusselHeatmapView<HeatItem>> RenderMatrix(IReadOnlyList<HeatItem> items, List<HeatItem?> selected, Action<ComponentParameterCollectionBuilder<MusselHeatmapView<HeatItem>>>? configure = null) =>
        Render<MusselHeatmapView<HeatItem>>(parameters =>
        {
            parameters
                .Add(static p => p.Items, items)
                .Add(static p => p.Row, static x => x.Row)
                .Add(static p => p.Column, static x => x.Column)
                .Add(static p => p.Value, static x => x.Value)
                .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
                .Add(static p => p.SelectedItemChanged, selected.Add);
            configure?.Invoke(parameters);
        });
}
