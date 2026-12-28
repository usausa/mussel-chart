namespace MusselChart;

using AngleSharp.Dom;

using MusselChart.Internal;

public sealed class MusselPieChartSelectionTests : BunitContext
{
    private static readonly ChartEntry[] Entries = [new("A", 50), new("B", 30), new("C", 20)];

    public MusselPieChartSelectionTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public async Task TappingASliceSelectsItsEntryDimsTheOthersAndMovesItOut()
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderPie(Entries, selected);
        var before = Distance(Label(cut, 1));

        await Tap(cut, Label(cut, 1));

        Assert.Equal([Entries[1]], selected);
        Assert.Equal(["mussel-slice mussel-dimmed", "mussel-slice", "mussel-slice mussel-dimmed"], cut.FindAll("path.mussel-slice").Select(static x => x.GetAttribute("class")));
        Assert.Equal(["mussel-pie-label mussel-dimmed", "mussel-pie-label", "mussel-pie-label mussel-dimmed"], cut.FindAll("text.mussel-pie-label").Select(static x => x.GetAttribute("class")));
        var (dx, dy) = Shift(cut.FindAll("path.mussel-slice")[1]);
        Assert.Equal(6, Math.Sqrt((dx * dx) + (dy * dy)), 1);
        Assert.Equal(6, Distance(Label(cut, 1)) - before, 1);
        Assert.Equal(cut.FindAll("path.mussel-slice")[1].GetAttribute("style"), cut.FindAll("text.mussel-pie-label")[1].GetAttribute("style"));
        Assert.Equal("30", cut.Find(".mussel-pie-center").TextContent);
        Assert.Equal("B 30%", cut.Find(".mussel-pie-caption").TextContent);
    }

    [Fact]
    public async Task TappingTheSelectedSliceAgainClearsIt()
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderPie(Entries, selected);

        await Tap(cut, Label(cut, 1));
        await Tap(cut, Label(cut, 1));

        Assert.Equal([Entries[1], null], selected);
        Assert.Empty(cut.FindAll(".mussel-dimmed"));
        Assert.Null(cut.FindAll("path.mussel-slice")[1].GetAttribute("style"));
        Assert.Equal("100", cut.Find(".mussel-pie-center").TextContent);
    }

    [Fact]
    public async Task TappingTheHoleClearsTheSelection()
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderPie(Entries, selected);

        await Tap(cut, (320, 120));
        await Tap(cut, Label(cut, 0));
        await Tap(cut, (320, 120));

        Assert.Equal([Entries[0], null], selected);
        Assert.Empty(cut.FindAll(".mussel-dimmed"));
    }

    [Fact]
    public void TheMovedSliceIsHitWhereItIsDrawnAndNotWhereItWas()
    {
        var layout = new PieLayout();
        layout.Update(640, 240, new PieLayoutOptions { Explode = 6, Selected = [1] }, Entries);

        var slice = layout.Slices[1];
        var (x, y) = ChartGeometry.GetDirection(layout.GetAngle((slice.Start + slice.End) / 2));
        Assert.Same(slice, Assert.Single(layout.SelectedSlices));
        Assert.Same(slice, layout.HitTest(layout.CenterX + (x * (layout.OuterRadius + 3)), layout.CenterY + (y * (layout.OuterRadius + 3))));
        Assert.Null(layout.HitTest(layout.CenterX + (x * (layout.InnerRadius + 3)), layout.CenterY + (y * (layout.InnerRadius + 3))));
        Assert.Same(layout.Slices[0], layout.HitTest(layout.CenterX + ((layout.OuterRadius + layout.InnerRadius) / 2), layout.CenterY));
    }

    [Fact]
    public async Task SeveralSlicesMoveOutAndTheCenterShowsTheirSum()
    {
        var lists = new List<IReadOnlyList<ChartEntry>>();
        var selected = new List<ChartEntry?>();
        var cut = RenderPie(Entries, selected, parameters => parameters.Add(static p => p.MultiSelectEnabled, true).Add(static p => p.SelectedItemsChanged, lists.Add));

        await Tap(cut, Label(cut, 2));
        var first = cut.FindAll("path.mussel-slice")[2].GetAttribute("style");
        await Tap(cut, Label(cut, 1));
        var center = (cut.Find(".mussel-pie-center").TextContent, cut.Find(".mussel-pie-caption").TextContent);
        var classes = cut.FindAll("path.mussel-slice").Select(static x => x.GetAttribute("class")).ToList();
        var styles = cut.FindAll("path.mussel-slice").Select(static x => x.GetAttribute("style")).ToList();
        var svg = cut.Find("svg.mussel-view-svg").GetAttribute("class");
        await Tap(cut, Label(cut, 2));

        Assert.Equal(("50", "50%"), center);
        Assert.Equal(["mussel-slice mussel-dimmed", "mussel-slice", "mussel-slice"], classes);
        Assert.Equal([null, first], [styles[0], styles[2]]);
        Assert.NotNull(styles[1]);
        Assert.Equal("mussel-view-svg", svg);
        Assert.Equal(("30", "B 30%"), (cut.Find(".mussel-pie-center").TextContent, cut.Find(".mussel-pie-caption").TextContent));
        Assert.Equal([[Entries[2]], [Entries[2], Entries[1]], [Entries[1]]], lists);
        Assert.Equal([Entries[2], Entries[1]], selected);
    }

    [Fact]
    public void TheCenterSumLeavesOutSelectedSlicesThatAreInOthers()
    {
        ChartEntry[] entries = [new("A", 40), new("B", 30), new("C", 20), new("D", 10)];
        var three = RenderPie(entries, [], parameters => parameters.Add(static p => p.MultiSelectEnabled, true).Add(static p => p.MaxSlices, 3).Add(static p => p.SelectedItems, [entries[0], entries[1], entries[3]]));
        var two = RenderPie(entries, [], parameters => parameters.Add(static p => p.MultiSelectEnabled, true).Add(static p => p.MaxSlices, 2).Add(static p => p.SelectedItems, [entries[3], entries[0]]));

        Assert.Equal(("70", "70%"), (three.Find(".mussel-pie-center").TextContent, three.Find(".mussel-pie-caption").TextContent));
        Assert.Equal(("40", "A 40%"), (two.Find(".mussel-pie-center").TextContent, two.Find(".mussel-pie-caption").TextContent));
    }

    [Fact]
    public void EveryMovedSliceIsHitWhereItIsDrawn()
    {
        var layout = new PieLayout();
        layout.Update(640, 240, new PieLayoutOptions { Explode = 6, Selected = [2, 0] }, Entries);

        foreach (var slice in new[] { layout.Slices[0], layout.Slices[2] })
        {
            var (x, y) = ChartGeometry.GetDirection(layout.GetAngle((slice.Start + slice.End) / 2));
            Assert.Same(slice, layout.HitTest(layout.CenterX + (x * (layout.OuterRadius + 3)), layout.CenterY + (y * (layout.OuterRadius + 3))));
            Assert.Null(layout.HitTest(layout.CenterX + (x * (layout.InnerRadius + 3)), layout.CenterY + (y * (layout.InnerRadius + 3))));
        }
    }

    [Fact]
    public async Task HidingASelectedSliceFromTheLegendLeavesTheOthersSelected()
    {
        var lists = new List<IReadOnlyList<ChartEntry>>();
        var cut = RenderPie(Entries, [], parameters => parameters
            .Add(static p => p.MultiSelectEnabled, true)
            .Add(static p => p.LegendToggleEnabled, true)
            .Add(static p => p.SelectedItemsChanged, lists.Add));
        await Tap(cut, Label(cut, 0));
        await Tap(cut, Label(cut, 1));

        await cut.FindAll(".mussel-view-legend-item")[0].ClickAsync(new());

        Assert.Equal([Entries[1]], lists[^1]);
        Assert.Equal(["mussel-slice", "mussel-slice mussel-dimmed"], cut.FindAll("path.mussel-slice").Select(static x => x.GetAttribute("class")));
    }

    [Fact]
    public async Task HidingASliceKeepsAnEntryOfTheSameNameThatIsNotThereYet()
    {
        var lists = new List<IReadOnlyList<ChartEntry>>();
        ChartEntry later = new("A", 99);
        var cut = RenderPie(Entries, [], parameters => parameters
            .Add(static p => p.MultiSelectEnabled, true)
            .Add(static p => p.LegendToggleEnabled, true)
            .Add(static p => p.SelectedItems, [Entries[0], later])
            .Add(static p => p.SelectedItemsChanged, lists.Add));

        await cut.FindAll(".mussel-view-legend-item")[0].ClickAsync(new());

        Assert.Equal([later], lists[^1]);
    }

    [Fact]
    public async Task ATapTellsWhetherItSelectedASlice()
    {
        var cut = RenderPie(Entries, [], static parameters => parameters.Add(static p => p.MaxSlices, 2));

        Assert.Equal(
            [true, null, false, true, false],
            new[] { await Tap(cut, Label(cut, 0)), await Tap(cut, Label(cut, 1)), await Tap(cut, Label(cut, 0)), await Tap(cut, Label(cut, 0)), await Tap(cut, (-1, -1)) });
        cut.Render(static parameters => parameters.Add(static p => p.SelectionMode, ChartSelectionMode.None));
        Assert.Null(await Tap(cut, Label(cut, 0)));
    }

    [Fact]
    public void EqualEntriesOfAListTakeDifferentSlices()
    {
        var cut = RenderPie([Entries[0], Entries[1], Entries[0]], [], static parameters => parameters.Add(static p => p.MultiSelectEnabled, true).Add(static p => p.SelectedItems, [Entries[0], Entries[0], Entries[0]]));

        Assert.Equal([true, false, true], cut.FindAll("path.mussel-slice").Select(static x => x.HasAttribute("style")));
    }

    [Fact]
    public void AnEntryThatIsNotThereYetDoesNotMoveTheOtherSlice()
    {
        var cut = RenderPie(Entries, [], static parameters => parameters.Add(static p => p.MaxSlices, 2).Add(static p => p.SelectedItem, new ChartEntry("D", 10)));

        Assert.Empty(cut.FindAll("path.mussel-slice[style], .mussel-dimmed"));
    }

    [Fact]
    public async Task EqualEntriesAreSelectedOneByOne()
    {
        var lists = new List<IReadOnlyList<ChartEntry>>();
        var cut = RenderPie([Entries[0], Entries[1], Entries[0]], [], parameters => parameters.Add(static p => p.MultiSelectEnabled, true).Add(static p => p.SelectedItemsChanged, lists.Add));

        await Tap(cut, Label(cut, 2));
        var one = cut.FindAll("path.mussel-slice").Select(static x => x.HasAttribute("style")).ToList();
        await Tap(cut, Label(cut, 0));

        Assert.Equal([false, false, true], one);
        Assert.Equal([true, false, true], cut.FindAll("path.mussel-slice").Select(static x => x.HasAttribute("style")));
        Assert.Equal([1, 2], lists.Select(static x => x.Count));
    }

    [Fact]
    public async Task TheOtherSliceCannotBeSelectedAndLeavesTheSelectionAlone()
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderPie(Entries, selected, static parameters => parameters.Add(static p => p.MaxSlices, 2));
        var before = cut.FindAll(".mussel-dimmed, path.mussel-slice[style]").Count;

        await Tap(cut, Label(cut, 0));
        await Tap(cut, Label(cut, 1));

        Assert.Equal(0, before);
        Assert.Equal([Entries[0]], selected);
        Assert.Equal(["mussel-slice", "mussel-slice mussel-dimmed"], cut.FindAll("path.mussel-slice").Select(static x => x.GetAttribute("class")));
    }

    [Fact]
    public async Task TheLegendSelectsASliceWhenItCannotHideOne()
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderPie(Entries, selected);

        await cut.FindAll(".mussel-view-legend-item")[1].ClickAsync(new());
        var picked = cut.FindAll("path.mussel-slice").Select(static x => x.GetAttribute("class")).ToList();
        await cut.FindAll(".mussel-view-legend-item")[1].ClickAsync(new());

        Assert.Equal([Entries[1], null], selected);
        Assert.Equal(["mussel-slice mussel-dimmed", "mussel-slice", "mussel-slice mussel-dimmed"], picked);
        Assert.Contains("mussel-view-toggle", cut.Find(".mussel-view").ClassName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task HidingTheSelectedSliceFromTheLegendClearsIt()
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderPie(Entries, selected, static parameters => parameters.Add(static p => p.LegendToggleEnabled, true));

        await Tap(cut, Label(cut, 1));
        await cut.FindAll(".mussel-view-legend-item")[1].ClickAsync(new());

        Assert.Equal([Entries[1], null], selected);
        Assert.Equal(2, cut.FindAll("path.mussel-slice").Count);
        Assert.Empty(cut.FindAll(".mussel-dimmed"));
    }

    [Fact]
    public async Task HidingAnotherSliceKeepsTheSelection()
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderPie(Entries, selected, static parameters => parameters.Add(static p => p.LegendToggleEnabled, true));
        await Tap(cut, Label(cut, 1));

        await cut.FindAll(".mussel-view-legend-item")[2].ClickAsync(new());

        Assert.Equal([Entries[1]], selected);
        Assert.Equal(["mussel-slice mussel-dimmed", "mussel-slice"], cut.FindAll("path.mussel-slice").Select(static x => x.GetAttribute("class")));
    }

    [Fact]
    public async Task OutsideLabelsAndLeadersDimWithTheirSlices()
    {
        var selected = new List<ChartEntry?>();
        var cut = Render<MusselPieChartView>(parameters => parameters
            .Add(static p => p.Items, Entries)
            .Add(static p => p.LabelsMode, ChartPieLabelsMode.Outside)
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItemChanged, selected.Add));
        var labels = cut.FindAll("text.mussel-pie-outside").Count;

        await cut.FindAll(".mussel-view-legend-item")[1].ClickAsync(new());

        Assert.Equal(3, labels);
        Assert.Equal([Entries[1]], selected);
        Assert.Equal(2, cut.FindAll("text.mussel-pie-outside.mussel-dimmed").Count);
        Assert.Equal(2, cut.FindAll("polyline.mussel-pie-leader.mussel-dimmed").Count);
    }

    [Fact]
    public async Task TheSelectedCenterIsEmptyUntilASliceIsPicked()
    {
        var cut = RenderPie(Entries, [], static parameters => parameters.Add(static p => p.CenterValueMode, ChartCenterValueMode.Selected));
        var before = cut.FindAll(".mussel-pie-center").Count;

        await Tap(cut, Label(cut, 0));

        Assert.Equal(0, before);
        Assert.Equal("50", cut.Find(".mussel-pie-center").TextContent);
        Assert.Equal("A 50%", cut.Find(".mussel-pie-caption").TextContent);
    }

    [Fact]
    public async Task TheTotalCenterStaysWhenASliceIsSelected()
    {
        var cut = RenderPie(Entries, [], static parameters => parameters.Add(static p => p.CenterValueMode, ChartCenterValueMode.Total));

        await Tap(cut, Label(cut, 1));

        Assert.Equal("100", cut.Find(".mussel-pie-center").TextContent);
        Assert.Equal(2, cut.FindAll("path.mussel-dimmed").Count);
    }

    [Fact]
    public async Task ASelectedSliceTakesTheCenterFromTheGivenValue()
    {
        var cut = RenderPie(Entries, [], static parameters => parameters.Add(static p => p.CenterValue, 42d));
        var before = cut.Find(".mussel-pie-center").TextContent;

        await Tap(cut, Label(cut, 1));

        Assert.Equal("42", before);
        Assert.Equal("30", cut.Find(".mussel-pie-center").TextContent);
    }

    [Fact]
    public async Task TheNoneCenterStaysEmptyWithASelection()
    {
        var cut = RenderPie(Entries, [], static parameters => parameters.Add(static p => p.CenterValueMode, ChartCenterValueMode.None));

        await Tap(cut, Label(cut, 1));

        Assert.Equal(2, cut.FindAll("path.mussel-dimmed").Count);
        Assert.Empty(cut.FindAll(".mussel-pie-center"));
    }

    [Fact]
    public async Task TheSelectionFollowsItsEntryAndClearsWhenItIsRemoved()
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderPie(Entries, selected);
        await Tap(cut, Label(cut, 1));

        cut.Render(static parameters => parameters.Add(static p => p.Items, [new ChartEntry("Z", 10), .. Entries]));
        var moved = cut.FindAll("path.mussel-slice").Select(static x => x.GetAttribute("class")).ToList();
        cut.Render(static parameters => parameters.Add(static p => p.Items, [Entries[0], Entries[2]]));

        Assert.Equal(["mussel-slice mussel-dimmed", "mussel-slice mussel-dimmed", "mussel-slice", "mussel-slice mussel-dimmed"], moved);
        Assert.Equal([Entries[1], null], selected);
        Assert.Empty(cut.FindAll(".mussel-dimmed"));
    }

    [Fact]
    public void AnEntryThatIsNotThereYetIsSelectedWhenItArrives()
    {
        var selected = new List<ChartEntry?>();
        var later = new ChartEntry("D", 10);
        var cut = RenderPie(Entries, selected, parameters => parameters.Add(static p => p.SelectedItem, later));
        var before = cut.FindAll(".mussel-dimmed").Count;

        cut.Render(parameters => parameters.Add(static p => p.Items, [.. Entries, later]));

        Assert.Equal(0, before);
        Assert.Equal(3, cut.FindAll("path.mussel-dimmed").Count);
        Assert.NotNull(cut.FindAll("path.mussel-slice")[3].GetAttribute("style"));
        Assert.Empty(selected);
    }

    [Fact]
    public async Task AnEntryFromTheParentThatIsNotThereYetWaitsAfterATap()
    {
        var selected = new List<ChartEntry?>();
        var later = new ChartEntry("D", 10);
        var cut = RenderPie(Entries, selected);
        await Tap(cut, Label(cut, 1));

        cut.Render(parameters => parameters.Add(static p => p.SelectedItem, later));
        cut.Render(parameters => parameters.Add(static p => p.Items, [.. Entries, later]));

        Assert.Equal([Entries[1]], selected);
        Assert.Equal(3, cut.FindAll("path.mussel-dimmed").Count);
        Assert.NotNull(cut.FindAll("path.mussel-slice")[3].GetAttribute("style"));
    }

    [Fact]
    public void TheWholePieShrinksBySixPixelsWhenSelectionIsOn()
    {
        var plain = RenderPie(Entries, [], mode: ChartSelectionMode.None);
        var selectable = RenderPie(Entries, []);

        Assert.Equal(0.8 * 6, Distance(Label(plain, 0)) - Distance(Label(selectable, 0)), 1);
    }

    [Fact]
    public async Task OnlyTheSelectionAnimatesTheMove()
    {
        var cut = RenderPie(Entries, []);
        await Tap(cut, Label(cut, 1));
        var tapped = cut.Find("svg.mussel-view-svg").GetAttribute("class");

        cut.Render(static parameters => parameters.Add(static p => p.Items, [new ChartEntry("A", 80), Entries[1], Entries[2]]));

        var data = cut.Find("svg.mussel-view-svg").GetAttribute("class");
        await Tap(cut, Label(cut, 2));

        Assert.Equal("mussel-view-svg", tapped);
        Assert.Equal("mussel-view-svg mussel-still", data);
        Assert.Equal("mussel-view-svg", cut.Find("svg.mussel-view-svg").GetAttribute("class"));
    }

    [Fact]
    public async Task ARenderFromTheBoundParentKeepsTheMoveAnimated()
    {
        var classes = new List<string?>();
        var cut = RenderPie(Entries, []);

        await Tap(cut, Label(cut, 1));
        cut.Render(static parameters => parameters.Add(static p => p.SelectedItem, Entries[1]));
        classes.Add(cut.Find("svg.mussel-view-svg").GetAttribute("class"));
        await Tap(cut, Label(cut, 1));
        classes.Add(cut.Find("svg.mussel-view-svg").GetAttribute("class"));
        cut.Render(static parameters => parameters.Add(static p => p.SelectedItem, null));
        classes.Add(cut.Find("svg.mussel-view-svg").GetAttribute("class"));

        Assert.Equal(["mussel-view-svg", "mussel-view-svg", "mussel-view-svg"], classes);
    }

    [Fact]
    public async Task TheParentPassingTheSameEntryAgainWithoutTheEventKeepsTheTapAndPassingTheTappedEntryFirstTakesItBack()
    {
        var cut = Render<MusselPieChartView>(static parameters => parameters
            .Add(static p => p.Items, Entries)
            .Add(static p => p.LabelsMode, ChartPieLabelsMode.Inside)
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItem, Entries[0]));

        await Tap(cut, Label(cut, 1));
        cut.Render(static parameters => parameters.Add(static p => p.SelectedItem, Entries[0]));
        var kept = cut.FindAll("path.mussel-slice").Select(static x => x.GetAttribute("class")).ToList();
        cut.Render(static parameters => parameters.Add(static p => p.SelectedItem, Entries[1]));
        cut.Render(static parameters => parameters.Add(static p => p.SelectedItem, Entries[0]));

        Assert.Equal(["mussel-slice mussel-dimmed", "mussel-slice", "mussel-slice mussel-dimmed"], kept);
        Assert.Equal(["mussel-slice", "mussel-slice mussel-dimmed", "mussel-slice mussel-dimmed"], cut.FindAll("path.mussel-slice").Select(static x => x.GetAttribute("class")));
    }

    [Fact]
    public async Task HoverDimmingRestsWhileASliceIsSelected()
    {
        var cut = RenderPie(Entries, []);
        var before = cut.FindAll(".mussel-slices-hover").Count;

        await Tap(cut, Label(cut, 0));

        Assert.Equal(1, before);
        Assert.Empty(cut.FindAll(".mussel-slices-hover"));
    }

    [Fact]
    public async Task TurningSelectionOffClearsAndTells()
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderPie(Entries, selected);
        await Tap(cut, Label(cut, 2));

        cut.Render(static parameters => parameters.Add(static p => p.SelectionMode, ChartSelectionMode.None));

        Assert.Equal([Entries[2], null], selected);
        Assert.Empty(cut.FindAll(".mussel-dimmed"));
        Assert.DoesNotContain("mussel-view-toggle", cut.Find(".mussel-view").ClassName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ARingBufferSelectsByPositionAndKeepsTheEntryWhileItStays()
    {
        var buffer = new ChartRingBuffer<ChartEntry>(3);
        foreach (var entry in Entries)
        {
            buffer.Push(entry);
        }

        var selected = new List<ChartEntry?>();
        var cut = RenderPie(buffer, selected);
        await Tap(cut, Label(cut, 2));

        buffer.Push(new ChartEntry("D", 40));
        cut.Render();

        Assert.Equal([Entries[2]], selected);
        Assert.Equal(["mussel-slice mussel-dimmed", "mussel-slice", "mussel-slice mussel-dimmed"], cut.FindAll("path.mussel-slice").Select(static x => x.GetAttribute("class")));
    }

    private static Task<bool?> Tap(IRenderedComponent<MusselPieChartView> cut, (double X, double Y) point) =>
        cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnTapAsync(point.X, point.Y));

    private static (double X, double Y) Label(IRenderedComponent<MusselPieChartView> cut, int index)
    {
        var label = cut.FindAll("text.mussel-pie-label")[index];
        var (dx, dy) = Shift(label);
        return (Number(label, "x") + dx, Number(label, "y") + dy);
    }

    private static (double X, double Y) Shift(IElement element)
    {
        if (element.GetAttribute("style") is not { } style)
        {
            return (0, 0);
        }

        var parts = style["translate:".Length..].Replace("px", string.Empty, StringComparison.Ordinal).Split(' ');
        return (Double.Parse(parts[0], CultureInfo.InvariantCulture), Double.Parse(parts[1], CultureInfo.InvariantCulture));
    }

    private static double Distance((double X, double Y) point) => Math.Sqrt(((point.X - 320) * (point.X - 320)) + ((point.Y - 120) * (point.Y - 120)));

    private static double Number(IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);

    private IRenderedComponent<MusselPieChartView> RenderPie(IReadOnlyList<ChartEntry> items, List<ChartEntry?> selected, Action<ComponentParameterCollectionBuilder<MusselPieChartView>>? configure = null, ChartSelectionMode mode = ChartSelectionMode.Item) =>
        Render<MusselPieChartView>(parameters =>
        {
            parameters
                .Add(static p => p.Items, items)
                .Add(static p => p.LabelsMode, ChartPieLabelsMode.Inside)
                .Add(static p => p.SelectionMode, mode)
                .Add(static p => p.SelectedItemChanged, selected.Add);
            configure?.Invoke(parameters);
        });
}
