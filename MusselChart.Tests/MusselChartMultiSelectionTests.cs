namespace MusselChart;

using System.Reflection;

using AngleSharp.Dom;

using Microsoft.AspNetCore.Components;

using MusselChart.Internal;

public sealed class MusselChartMultiSelectionTests : BunitContext
{
    private static readonly Reading A = new("A", 0, 3);

    private static readonly Reading B = new("B", 1, 5);

    private static readonly Reading C = new("C", 2, 4);

    private static readonly Reading D = new("D", 3, 6);

    private readonly List<string> calls = [];

    public MusselChartMultiSelectionTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public async Task TapsAddAndRemoveInTheOrderOfTheTapsAndTellTheItemOnlyWhenTheFirstOneChanges()
    {
        var cut = RenderBars([A, B, C], [A, B, C], Multiple);

        await Tap(cut, BarCenter(cut, 0, 2));
        await Tap(cut, BarCenter(cut, 1, 0));
        var both = Selected(cut);
        await Tap(cut, BarCenter(cut, 0, 2));

        Assert.Equal(["First:2", "Second:0"], both);
        Assert.Equal(["Second:0"], Selected(cut));
        Assert.Equal(["list First:C", "item C", "list First:C Second:A", "list Second:A", "item A"], calls);
    }

    [Fact]
    public async Task WithoutMultiSelectATapReplacesTheSelection()
    {
        var cut = RenderBars([A, B, C], null);

        await Tap(cut, BarCenter(cut, 0, 2));
        await Tap(cut, BarCenter(cut, 0, 0));

        Assert.Equal(["First:0"], Selected(cut));
        Assert.Equal(["list First:C", "item C", "list First:A", "item A"], calls);
    }

    [Fact]
    public async Task TappingTheSameItemOfAnotherSeriesTellsAgain()
    {
        var cut = RenderBars([A, B, C], [A, B, C]);

        await Tap(cut, BarCenter(cut, 0, 1));
        await Tap(cut, BarCenter(cut, 1, 1));

        Assert.Equal(["Second:1"], Selected(cut));
        Assert.Equal(["list First:B", "item B", "list Second:B", "item B"], calls);
    }

    [Fact]
    public async Task TappingAnotherEqualItemTellsAgain()
    {
        var cut = RenderBars([A, B, A with { X = 2 }], null);

        await Tap(cut, BarCenter(cut, 0, 0));
        await Tap(cut, BarCenter(cut, 0, 2));

        Assert.Equal(["First:2"], Selected(cut));
        Assert.Equal(["list First:A", "item A", "list First:A", "item A"], calls);
    }

    [Theory]
    [InlineData(ChartSelectionMode.Item)]
    [InlineData(ChartSelectionMode.Category)]
    public async Task AnItemThatIsNotThereYetStaysWhenAnotherIsTappedAndGoesWithATapOnNothing(ChartSelectionMode mode)
    {
        var cut = RenderBars([A, B, C], null, static parameters => Multiple(parameters).Add(static p => p.SelectedItems, [new ChartSelection(null, D)]), mode);
        calls.Clear();

        await Tap(cut, BarCenter(cut, 0, 1));
        var series = mode == ChartSelectionMode.Item ? "First" : string.Empty;
        Assert.Equal([$"list :D {series}:B"], calls);

        await Update(cut, 0, [A, B, C, D]);
        Assert.Equal(["First:1", "First:3"], Selected(cut));
        Assert.Single(calls);

        await Update(cut, 0, [A, B, C]);
        cut.Render(static parameters => parameters.Add(static p => p.SelectedItems, [new ChartSelection(null, D)]));
        calls.Clear();
        await Tap(cut, (1, 1));
        await Update(cut, 0, [A, B, C, D]);

        Assert.Equal(["list ", "item "], calls);
        Assert.Empty(Selected(cut));
    }

    [Fact]
    public void AnItemWithoutASeriesIsTheFirstPointOfTheSeriesInTheirOrder()
    {
        var cut = RenderBars([A, B, C], [C, A, B], static parameters => Multiple(parameters).Add(static p => p.SelectedItems, [new ChartSelection(null, B)]));

        Assert.Equal(["First:1"], Selected(cut));
        Assert.Equal(["item B"], calls);
    }

    [Fact]
    public async Task AnItemThatOnlyAHiddenSeriesHasIsSelectedThere()
    {
        var cut = RenderBars([A, B, D], [A, B, C], static parameters => Multiple(parameters).Add(static p => p.LegendToggleEnabled, true));
        await cut.FindAll(".mussel-legend-item")[0].ClickAsync(new());

        await cut.InvokeAsync(() => cut.Render(static parameters => parameters.Add(static p => p.SelectedItems, [new ChartSelection(null, D), new ChartSelection(null, B)])));
        var hidden = Selected(cut);
        await cut.FindAll(".mussel-legend-item")[0].ClickAsync(new());

        Assert.Equal(["Second:1"], hidden);
        Assert.Equal(["First:2", "Second:1"], Selected(cut));
        Assert.Equal(["item D"], calls);
    }

    [Fact]
    public async Task AnItemWithASeriesIsFoundInThatSeriesOnlyAndIsClearedWhenItGoes()
    {
        var cut = RenderBars([A, B, C], [A, B, C], Multiple);
        var second = Series(cut, 1);
        cut.Render(parameters => parameters.Add(static p => p.SelectedItems, [new ChartSelection(second, B), new ChartSelection(second, C)]));
        var selected = Selected(cut);
        calls.Clear();

        await Update(cut, 1, [A, C]);

        Assert.Equal(["Second:1", "Second:2"], selected);
        Assert.Equal(["Second:1"], Selected(cut));
        Assert.Equal(["list Second:C", "item C"], calls);
    }

    [Fact]
    public void AnItemWithASeriesThatDoesNotHaveItWaitsForThatSeries()
    {
        var cut = RenderBars([A, B, C], [A, B], Multiple);
        var second = Series(cut, 1);

        cut.Render(parameters => parameters.Add(static p => p.SelectedItems, [new ChartSelection(second, C)]));

        Assert.Empty(Selected(cut));
        Assert.Equal(["item C"], calls);
    }

    [Fact]
    public void AnItemWithASeriesThatIsNotInTheChartIsLookedForInEverySeries()
    {
        using var gone = new BarSeries<Reading>();
        ChartSelection[] given = [new(gone, C)];

        var cut = RenderBars([A, B], [A, B, C], parameters => Multiple(parameters).Add(static p => p.SelectedItems, given));

        Assert.Equal(["Second:2"], Selected(cut));
        Assert.Equal(["list Second:C", "item C"], calls);
    }

    [Theory]
    [InlineData(ChartSelectionMode.Item, true)]
    [InlineData(ChartSelectionMode.Category, false)]
    public async Task ATapTellsWhetherItSelectedAPoint(ChartSelectionMode mode, bool second)
    {
        var cut = RenderBars([A, B, C, D], [A, B, C, D], Multiple, mode);

        Assert.True(await Tap(cut, BarCenter(cut, 0, 3)));
        Assert.True(await Tap(cut, BarCenter(cut, 0, 2)));
        Assert.Equal(second, await Tap(cut, BarCenter(cut, 1, 3)));
        Assert.False(await Tap(cut, BarCenter(cut, 0, 2)));
        Assert.False(await Tap(cut, (-1, -1)));
        cut.Render(static parameters => parameters.Add(static p => p.SelectionMode, ChartSelectionMode.None));
        Assert.Null(await Tap(cut, BarCenter(cut, 0, 3)));
    }

    [Fact]
    public async Task RemovingOneOfTheItemsLeavesTheOthersAndTells()
    {
        var cut = RenderBars([A, B, C, D], null, static parameters => Multiple(parameters).Add(static p => p.SelectedItems, [new ChartSelection(null, A), new ChartSelection(null, B), new ChartSelection(null, D)]));
        calls.Clear();

        await Update(cut, 0, [A, C, D]);

        Assert.Equal(["First:0", "First:2"], Selected(cut));
        Assert.Equal(["list First:A First:D"], calls);
    }

    [Fact]
    public async Task AnEqualItemKeepsItsPlaceAndIsLookedForFromTheStartWhenItIsNotThere()
    {
        var cut = RenderBars([A, B, A with { X = 2 }, C with { X = 3 }], null, Multiple);
        await Tap(cut, BarCenter(cut, 0, 2));
        calls.Clear();

        await Update(cut, 0, [A, C with { X = 1 }, A with { X = 2 }]);
        var kept = Selected(cut);
        await Update(cut, 0, [D with { X = 0 }, A with { X = 1 }, B with { X = 2 }, A with { X = 3 }]);

        Assert.Equal(["First:2"], kept);
        Assert.Equal(["First:1"], Selected(cut));
        Assert.Empty(calls);
    }

    [Fact]
    public async Task EqualItemsTakeDifferentPointsAndTheOnesWithoutAPointAreCleared()
    {
        var cut = RenderBars([A, B, A with { X = 2 }], null, static parameters => Multiple(parameters).Add(static p => p.SelectedItems, [new ChartSelection(null, A), new ChartSelection(null, A), new ChartSelection(null, A)]));
        Assert.Equal(["First:0", "First:2"], Selected(cut));
        Assert.Equal(["list First:A First:A", "item A"], calls);
        calls.Clear();

        await Update(cut, 0, [D with { X = 0 }, A with { X = 1 }, B with { X = 2 }, A with { X = 3 }]);

        Assert.Equal(["First:1", "First:3"], Selected(cut));
        Assert.Empty(calls);
    }

    [Fact]
    public void ACopyOfTheToldListKeepsTheEqualItemsWhereTheyAre()
    {
        var cut = RenderBars([A, B, A with { X = 2 }, A with { X = 3 }], null, Multiple);
        var first = Series(cut, 0);
        cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnTapAsync(BarCenter(cut, 0, 3).X, BarCenter(cut, 0, 3).Y));

        cut.Render(parameters => parameters.Add(static p => p.SelectedItems, [new ChartSelection(first, A), new ChartSelection(first, B)]));

        Assert.Equal(["First:1", "First:3"], Selected(cut));
    }

    [Fact]
    public async Task OnlyTheFirstOfTheListIsUsedUntilMultiSelectIsTurnedOn()
    {
        var cut = RenderBars([A, B, C], null, static parameters => parameters.Add(static p => p.SelectedItems, [new ChartSelection(null, B), new ChartSelection(null, C)]));
        var single = Selected(cut);

        await cut.InvokeAsync(() => cut.Render(static parameters => parameters.Add(static p => p.MultiSelectEnabled, true)));

        Assert.Equal(["First:1"], single);
        Assert.Equal(["First:1", "First:2"], Selected(cut));
        Assert.Equal(["item B"], calls);
    }

    [Fact]
    public async Task ATapForgetsTheRestOfTheListThatWasNotUsed()
    {
        var cut = Render<MusselChartView>(static parameters => parameters
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItems, [new ChartSelection(null, B), new ChartSelection(null, C)])
            .AddChildContent<BarSeries<Reading>>(static series => series.Add(static p => p.Items, [A, B, C]).Add(static p => p.XValue, static x => x.X).Add(static p => p.Y, static x => x.Value).Add(static p => p.Title, "First")));

        await Tap(cut, BarCenter(cut, 0, 0));
        await cut.InvokeAsync(() => cut.Render(static parameters => parameters.Add(static p => p.MultiSelectEnabled, true)));

        Assert.Equal(["First:0"], Selected(cut));
    }

    [Fact]
    public async Task TurningMultiSelectOffLeavesTheFirstItemAndTells()
    {
        var cut = RenderBars([A, B, C], null, static parameters => Multiple(parameters).Add(static p => p.SelectedItems, [new ChartSelection(null, B), new ChartSelection(null, C)]));
        calls.Clear();

        await cut.InvokeAsync(() => cut.Render(static parameters => parameters.Add(static p => p.MultiSelectEnabled, false)));

        Assert.Equal(["First:1"], Selected(cut));
        Assert.Equal(["list First:B"], calls);
    }

    [Fact]
    public async Task ACategoryTapClearsEverySelectionOfItsColumn()
    {
        var cut = RenderBars([A, B, C], [A with { Name = "a" }, B with { Name = "b" }], static parameters => Multiple(parameters)
            .Add(static p => p.SelectedItems, [new ChartSelection(null, B), new ChartSelection(null, new Reading("b", 1, 0)), new ChartSelection(null, C)]), ChartSelectionMode.Category);
        var before = Selected(cut);
        calls.Clear();

        await Tap(cut, BarCenter(cut, 0, 1));

        Assert.Equal(["First:1", "First:2", "Second:1"], before);
        Assert.Equal(["First:2"], Selected(cut));
        Assert.Equal(["list :C", "item C"], calls);
    }

    [Fact]
    public async Task ACategoryMovesToAVisibleSeriesWhenItsSeriesIsHidden()
    {
        var cut = RenderBars([A, B, C], [B with { X = 0 }, C with { X = 1 }, A with { X = 2 }], static parameters => Multiple(parameters)
            .Add(static p => p.LegendToggleEnabled, true), ChartSelectionMode.Category);
        await Tap(cut, BarCenter(cut, 0, 1));
        calls.Clear();

        await cut.FindAll(".mussel-legend-item")[0].ClickAsync(new());

        Assert.Equal(["Second:0"], Selected(cut));
        Assert.Empty(calls);
    }

    [Fact]
    public async Task ChangingTheModeKeepsThePointWithoutTelling()
    {
        var cut = RenderBars([A, B, C], [A, B, C], Multiple);
        await Tap(cut, BarCenter(cut, 1, 1));
        calls.Clear();

        await cut.InvokeAsync(() => cut.Render(static parameters => parameters.Add(static p => p.SelectionMode, ChartSelectionMode.Category)));
        var category = Selected(cut);
        await cut.InvokeAsync(() => cut.Render(static parameters => parameters.Add(static p => p.SelectionMode, ChartSelectionMode.Item)));

        Assert.Equal(["First:1", "Second:1"], category);
        Assert.Equal(["Second:1"], Selected(cut));
        Assert.Empty(calls);
    }

    [Fact]
    public void TheListIsReadAgainWhenItsContentsChange()
    {
        var list = new List<ChartSelection> { new(null, A) };
        var cut = RenderBars([A, B, C], null, parameters => Multiple(parameters).Add(p => p.SelectedItems, list));

        list.Add(new ChartSelection(null, C));
        cut.Render(parameters => parameters.Add(p => p.SelectedItems, list));

        Assert.Equal(["First:0", "First:2"], Selected(cut));
        Assert.Equal(["item A"], calls);
    }

    [Fact]
    public void AnotherListOfTheSameLengthReplacesTheSelection()
    {
        var cut = RenderBars([A, B, C], null, static parameters => Multiple(parameters).Add(static p => p.SelectedItems, [new ChartSelection(null, A)]));

        cut.Render(static parameters => parameters.Add(static p => p.SelectedItems, [new ChartSelection(null, C)]));

        Assert.Equal(["First:2"], Selected(cut));
        Assert.Equal(["item A", "item C"], calls);
    }

    [Fact]
    public void AListWithAnotherSeriesOfTheSameItemMovesTheSelection()
    {
        var cut = RenderBars([A, B, C], [A, B, C], Multiple);
        var (first, second) = (Series(cut, 0), Series(cut, 1));
        cut.Render(parameters => parameters.Add(static p => p.SelectedItems, [new ChartSelection(first, B)]));
        var before = Selected(cut);

        cut.Render(parameters => parameters.Add(static p => p.SelectedItems, [new ChartSelection(second, B)]));

        Assert.Equal(["First:1"], before);
        Assert.Equal(["Second:1"], Selected(cut));
        Assert.Equal(["item B"], calls);
    }

    [Fact]
    public async Task ATapTellsTheSeriesAfterAListWithoutOne()
    {
        var cut = RenderBars([A, B, C], [A, B, C], static parameters => parameters.Add(static p => p.SelectedItems, [new ChartSelection(null, B)]));
        calls.Clear();

        await Tap(cut, BarCenter(cut, 1, 1));

        Assert.Equal(["list Second:B", "item B"], calls);
    }

    [Fact]
    public async Task AnItemFromTheParentForgetsTheRestOfTheListThatWasNotUsed()
    {
        var cut = RenderBars([A, B, C], null, static parameters => parameters.Add(static p => p.SelectedItems, [new ChartSelection(null, B), new ChartSelection(null, C)]));
        cut.Render(static parameters => parameters.Add(static p => p.SelectedItem, A));

        await cut.InvokeAsync(() => cut.Render(static parameters => parameters.Add(static p => p.MultiSelectEnabled, true)));

        Assert.Equal(["First:0"], Selected(cut));
    }

    [Fact]
    public async Task AnEqualItemOfAHiddenSeriesKeepsItsPlace()
    {
        var cut = RenderBars([A, B, A with { X = 2 }], [B], static parameters => parameters.Add(static p => p.LegendToggleEnabled, true));
        await Tap(cut, BarCenter(cut, 0, 2));

        await cut.FindAll(".mussel-legend-item")[0].ClickAsync(new());
        await cut.FindAll(".mussel-legend-item")[0].ClickAsync(new());

        Assert.Equal(["First:2"], Selected(cut));
    }

    [Fact]
    public async Task AnItemOfTwoHiddenSeriesIsSelectedInTheFirst()
    {
        var cut = RenderBars([A, B, C], [A, B, C], static parameters => parameters
            .Add(static p => p.LegendToggleEnabled, true)
            .AddChildContent<BarSeries<Reading>>(static series => series.Add(static p => p.Items, [D]).Add(static p => p.XValue, static x => x.X).Add(static p => p.Y, static x => x.Value).Add(static p => p.Title, "Other")));
        await cut.FindAll(".mussel-legend-item")[1].ClickAsync(new());
        await cut.FindAll(".mussel-legend-item")[2].ClickAsync(new());

        await cut.InvokeAsync(() => cut.Render(static parameters => parameters.Add(static p => p.SelectedItem, B)));
        await cut.FindAll(".mussel-legend-item")[1].ClickAsync(new());
        await cut.FindAll(".mussel-legend-item")[2].ClickAsync(new());

        Assert.Equal(["First:1"], Selected(cut));
    }

    [Fact]
    public async Task TheSelectionFollowsItsItemToASeriesThatIsMadeAgain()
    {
        var cut = Render<MusselChartView>(parameters => Listen(parameters, ChartSelectionMode.Item).Add(static p => p.ChildContent, Keyed(1)));
        await Tap(cut, BarCenter(cut, 0, 1));
        var before = Series(cut, 0);
        calls.Clear();

        await cut.InvokeAsync(() => cut.Render(static parameters => parameters.Add(static p => p.ChildContent, Keyed(2))));

        Assert.NotSame(before, Series(cut, 0));
        Assert.Equal(["Bars 2:1"], Selected(cut));
        Assert.Equal(["list Bars 2:B"], calls);
    }

    [Fact]
    public async Task ATapOnAnItemThatWasPushedOutClearsTheSelection()
    {
        var buffer = new ChartRingBuffer<Reading>(3);
        foreach (var item in new[] { A, B, C })
        {
            buffer.Push(item);
        }

        var cut = RenderBars(buffer, null, Multiple);
        await Tap(cut, BarCenter(cut, 0, 1));
        var (x, y) = BarCenter(cut, 0, 0);
        calls.Clear();

        await cut.InvokeAsync(() =>
        {
            buffer.Push(D);
            return new ChartScriptBridge(cut.Instance).OnTapAsync(x, y);
        });

        Assert.Equal(["list ", "item "], calls);
        Assert.Empty(Selected(cut));
    }

    [Fact]
    public void AnItemFromTheParentSelectsOnlyIt()
    {
        var cut = RenderBars([A, B, C], null, static parameters => Multiple(parameters).Add(static p => p.SelectedItems, [new ChartSelection(null, A), new ChartSelection(null, B)]));
        calls.Clear();

        cut.Render(static parameters => parameters.Add(static p => p.SelectedItem, C));

        Assert.Equal(["First:2"], Selected(cut));
        Assert.Equal(["list First:C"], calls);
    }

    [Fact]
    public void AListAndAnItemThatChangeTogetherTakeTheList()
    {
        var cut = RenderBars([A, B, C], null, static parameters => Multiple(parameters)
            .Add(static p => p.SelectedItem, C)
            .Add(static p => p.SelectedItems, [new ChartSelection(null, A), new ChartSelection(null, B)]));

        Assert.Equal(["First:0", "First:1"], Selected(cut));
        Assert.Equal(["item A"], calls);
    }

    [Fact]
    public void AnItemThatIsNullIsNotSelected()
    {
        var cut = RenderBars([A, B, C], null, static parameters => Multiple(parameters).Add(static p => p.SelectedItems, [new ChartSelection(null, null), new ChartSelection(null, B)]));

        Assert.Equal(["First:1"], Selected(cut));
    }

    [Fact]
    public async Task OnlyTheAddedPointGetsANewMark()
    {
        var cut = RenderLines([A, B, C, D], [B, C, D]);
        await Tap(cut, Points(cut, 0)[1]);
        var first = MarkKeys(cut);

        await Tap(cut, Points(cut, 1)[2]);
        var second = MarkKeys(cut);
        await Tap(cut, Points(cut, 0)[1]);

        Assert.Single(first);
        Assert.Equal(2, second.Length);
        Assert.Contains(first[0], second);
        Assert.Equal(second.Except(first), MarkKeys(cut));
        Assert.Equal(["mussel-series mussel-dimmed", "mussel-series"], cut.FindAll(".mussel-plot .mussel-series").Select(static x => x.GetAttribute("class")));
    }

    [Fact]
    public void EqualItemsOfALineGetTheirOwnMarks()
    {
        var cut = RenderLines([A, B, A with { X = 2 }, D], [C, D]);
        cut.Render(static parameters => parameters.Add(static p => p.SelectedItems, [new ChartSelection(null, A)]));
        var one = MarkKeys(cut);

        cut.Render(static parameters => parameters.Add(static p => p.SelectedItems, [new ChartSelection(null, A), new ChartSelection(null, A)]));

        Assert.Equal(2, MarkKeys(cut).Distinct().Count());
        Assert.Equal(one, MarkKeys(cut)[..1]);
        Assert.Equal([Points(cut, 0)[0].X, Points(cut, 0)[2].X], cut.FindAll(".mussel-selection-marks > circle").Select(static x => Number(x, "cx")));
    }

    [Fact]
    public void ACategorySelectedTwiceHasOneMarkOnEachLine()
    {
        var cut = RenderLines([A, B, C], [new Reading("a", 0, 1), new Reading("b", 1, 2)], ChartSelectionMode.Category);

        cut.Render(static parameters => parameters.Add(static p => p.SelectedItems, [new ChartSelection(null, B), new ChartSelection(null, new Reading("b", 1, 2))]));

        Assert.Equal(2, cut.FindAll(".mussel-selection-marks > *").Count);
    }

    [Fact]
    public async Task NoLineIsDimmedWhenEachHasASelectedPoint()
    {
        var cut = RenderLines([A, B, C, D], [B, C, D]);

        await Tap(cut, Points(cut, 0)[1]);
        await Tap(cut, Points(cut, 1)[2]);

        Assert.Empty(cut.FindAll(".mussel-dimmed"));
        Assert.Equal(2, cut.FindAll(".mussel-selection-marks > *").Count);
    }

    [Fact]
    public async Task ARingBufferKeepsTheOthersWhenOneIsPushedOut()
    {
        var buffer = new ChartRingBuffer<Reading>(3);
        foreach (var item in new[] { D with { X = -1 }, A, B, A with { X = 2 } })
        {
            buffer.Push(item);
        }

        var cut = RenderBars(buffer, null, static parameters => Multiple(parameters).Add(static p => p.SelectedItems, [new ChartSelection(null, A), new ChartSelection(null, B), new ChartSelection(null, A)]));
        var before = Selected(cut);
        calls.Clear();

        buffer.Push(C with { X = 3 });
        await cut.InvokeAsync(() => cut.Render());

        Assert.Equal(["First:0", "First:1", "First:2"], before);
        Assert.Equal(2, Selected(cut).Length);
        Assert.Equal("list ", Assert.Single(calls)[..5]);
    }

    private static ComponentParameterCollectionBuilder<MusselChartView> Multiple(ComponentParameterCollectionBuilder<MusselChartView> parameters) =>
        parameters.Add(static p => p.MultiSelectEnabled, true);

    private static RenderFragment Keyed(int key) => builder =>
    {
        builder.OpenComponent<BarSeries<Reading>>(0);
        builder.SetKey(key);
        builder.AddComponentParameter(1, nameof(BarSeries<>.Items), new[] { A, B, C });
        builder.AddComponentParameter(2, nameof(BarSeries<>.XValue), (Func<Reading, double>)(static x => x.X));
        builder.AddComponentParameter(3, nameof(BarSeries<>.Y), (Func<Reading, double>)(static x => x.Value));
        builder.AddComponentParameter(4, nameof(BarSeries<>.Title), $"Bars {key}");
        builder.CloseComponent();
    };

    private static BarSeries<Reading> Series(IRenderedComponent<MusselChartView> cut, int index) => cut.FindComponents<BarSeries<Reading>>()[index].Instance;

    private static Task Update(IRenderedComponent<MusselChartView> cut, int series, IReadOnlyList<Reading> items) =>
        cut.InvokeAsync(() => cut.FindComponents<BarSeries<Reading>>()[series].Render(parameters => parameters.Add(static p => p.Items, items)));

    private static Task<bool?> Tap(IRenderedComponent<MusselChartView> cut, (double X, double Y) point) =>
        cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnTapAsync(point.X, point.Y));

    private static string[] Selected(IRenderedComponent<MusselChartView> cut)
    {
        var hidden = cut.FindAll(".mussel-legend-hidden").Select(static x => x.TextContent.Trim()).ToArray();
        var titles = cut.FindComponents<BarSeries<Reading>>().Select(static x => x.Instance.Title).Where(x => !hidden.Contains(x, StringComparer.Ordinal)).ToArray();
        return [.. cut.FindAll(".mussel-bars").SelectMany((group, s) => group.Children.Select((bar, i) => (Name: $"{titles[s]}:{i}", Bar: bar))).Where(static x => x.Bar.ClassList.Contains("mussel-selected")).Select(static x => x.Name)];
    }

    private static (double X, double Y) BarCenter(IRenderedComponent<MusselChartView> cut, int series, int index)
    {
        var group = cut.FindAll(".mussel-bars")[series];
        var rect = group.Children[index];
        var offset = Numbers(group.GetAttribute("transform")!, "translate(");
        return Map(group, Number(rect, "x") + offset[0] + (Number(rect, "width") / 2), Number(rect, "y") + (Number(rect, "height") / 2));
    }

    private static (double X, double Y)[] Points(IRenderedComponent<MusselChartView> cut, int series)
    {
        var group = cut.FindAll(".mussel-plot .mussel-series")[series];
        return
        [
            .. group.QuerySelectorAll(".mussel-stroke path")
                .SelectMany(static x => x.GetAttribute("d")!.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                .Select(static x => x.TrimStart('M').Split(','))
                .Select(static x => (Double.Parse(x[0], CultureInfo.InvariantCulture), Double.Parse(x[1], CultureInfo.InvariantCulture)))
                .Distinct()
                .Select(x => Map(group, x.Item1, x.Item2))
        ];
    }

    private static (double X, double Y) Map(IElement element, double x, double y)
    {
        var values = Numbers(element.Closest(".mussel-plot")!.GetAttribute("transform")!, "matrix(");
        return ((values[0] * x) + (values[2] * y) + values[4], (values[1] * x) + (values[3] * y) + values[5]);
    }

    private static double[] Numbers(string transform, string name) =>
        [.. transform[name.Length..^1].Split(' ').Select(static x => Double.Parse(x, CultureInfo.InvariantCulture))];

    private static double Number(IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);

    private static SelectionMarkKey[] MarkKeys(IRenderedComponent<MusselChartView> cut) =>
        [.. ((List<SelectionMarkView>)typeof(MusselChartView).GetField("selectionMarks", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(cut.Instance)!).Select(static x => x.Key)];

    private IRenderedComponent<MusselChartView> RenderBars(IReadOnlyList<Reading> first, IReadOnlyList<Reading>? second, Func<ComponentParameterCollectionBuilder<MusselChartView>, ComponentParameterCollectionBuilder<MusselChartView>>? configure = null, ChartSelectionMode mode = ChartSelectionMode.Item) =>
        Render<MusselChartView>(parameters =>
        {
            Listen(parameters, mode);
            configure?.Invoke(parameters);
            parameters.AddChildContent<BarSeries<Reading>>(series => series.Add(static p => p.Items, first).Add(static p => p.XValue, static x => x.X).Add(static p => p.Y, static x => x.Value).Add(static p => p.Title, "First"));
            if (second is not null)
            {
                parameters.AddChildContent<BarSeries<Reading>>(series => series.Add(static p => p.Items, second).Add(static p => p.XValue, static x => x.X).Add(static p => p.Y, static x => x.Value).Add(static p => p.Title, "Second"));
            }
        });

    private IRenderedComponent<MusselChartView> RenderLines(IReadOnlyList<Reading> first, IReadOnlyList<Reading> second, ChartSelectionMode mode = ChartSelectionMode.Item) =>
        Render<MusselChartView>(parameters => Multiple(Listen(parameters, mode))
            .AddChildContent<LineSeries<Reading>>(series => series.Add(static p => p.Items, first).Add(static p => p.XValue, static x => x.X).Add(static p => p.Y, static x => x.Value).Add(static p => p.Title, "First"))
            .AddChildContent<LineSeries<Reading>>(series => series.Add(static p => p.Items, second).Add(static p => p.XValue, static x => x.X).Add(static p => p.Y, static x => x.Value + 20).Add(static p => p.Title, "Second")));

    private ComponentParameterCollectionBuilder<MusselChartView> Listen(ComponentParameterCollectionBuilder<MusselChartView> parameters, ChartSelectionMode mode) =>
        parameters
            .Add(static p => p.SelectionMode, mode)
            .Add(static p => p.SelectedItemsChanged, items => calls.Add($"list {String.Join(' ', items.Select(static x => $"{x.Series?.Title}:{(x.Item as Reading)?.Name}"))}"))
            .Add(static p => p.SelectedItemChanged, item => calls.Add($"item {(item as Reading)?.Name}"));

    private sealed record Reading(string Name, double X, double Value)
    {
        public bool Equals(Reading? other) => String.Equals(Name, other?.Name, StringComparison.Ordinal);

        public override int GetHashCode() => StringComparer.Ordinal.GetHashCode(Name);
    }
}
