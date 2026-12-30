namespace MusselChart;

using System.Reflection;

using AngleSharp.Dom;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

using MusselChart.Internal;

public sealed class MusselChartSelectionTests : BunitContext
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly CategoryItem[] Categories = [new("A", 3, 2), new("B", 5, 4), new("C", 2, 6)];

    public MusselChartSelectionTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public async Task TappingAPointSelectsItsItemAndTellsTheListFirst()
    {
        var first = Samples(5, 0);
        var second = Samples(5, 10);
        var calls = new List<string>();
        var cut = RenderLines(first, second, chart => chart
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItemsChanged, list => calls.Add(List(list)))
            .Add(static p => p.SelectedItemChanged, item => calls.Add($"item {(item as Sample)?.Value}")));

        await Tap(cut, LinePoint(cut, 1, 2));

        Assert.Equal(["list Second:12", "item 12"], calls);
        Assert.Equal(["mussel-series mussel-dimmed", "mussel-series"], cut.FindAll(".mussel-plot .mussel-series").Select(static x => x.GetAttribute("class")));
        var mark = Assert.Single(cut.FindAll(".mussel-selection-marks > circle"));
        var (x, y) = LinePoint(cut, 1, 2);
        Assert.Equal(x, Number(mark, "cx"), 1);
        Assert.Equal(y, Number(mark, "cy"), 1);
        Assert.Equal("4", mark.GetAttribute("r"));
    }

    [Fact]
    public async Task TappingTheSelectedPointAgainClearsIt()
    {
        var items = new List<object?>();
        var cut = RenderLines(Samples(5, 0), Samples(5, 10), chart => chart
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItemChanged, items.Add));

        await Tap(cut, LinePoint(cut, 0, 1));
        await Tap(cut, LinePoint(cut, 0, 1));

        Assert.Equal([Samples(5, 0)[1], null], items);
        Assert.Empty(cut.FindAll(".mussel-dimmed"));
        Assert.Empty(cut.FindAll(".mussel-selection-marks"));
    }

    [Fact]
    public async Task TappingAnotherPointOfTheSameSeriesMovesTheSelection()
    {
        var items = new List<object?>();
        var cut = RenderLines(Samples(5, 0), Samples(5, 10), chart => chart
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItemChanged, items.Add));

        await Tap(cut, LinePoint(cut, 0, 1));
        await Tap(cut, LinePoint(cut, 0, 3));

        Assert.Equal([Samples(5, 0)[1], Samples(5, 0)[3]], items);
        Assert.Equal(LinePoint(cut, 0, 3).X, Number(Assert.Single(cut.FindAll(".mussel-selection-marks > circle")), "cx"), 1);
    }

    [Fact]
    public async Task ALinePointIsHitWithinTwentyTwoPixelsOnTheSeriesDrawnOnTop()
    {
        ChartSeries? selected = null;
        var cut = RenderLines(Samples(5, 0), Samples(5, 0), chart => chart
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItemsChanged, value => selected = value[0].Series));
        var (x, y) = LinePoint(cut, 1, 2);

        await Tap(cut, (x, y - 15));

        Assert.Equal("Second", selected?.Title);
    }

    [Fact]
    public async Task ALinePointIsNotHitPastHalfTheGapToItsNeighbor()
    {
        var items = new List<object?>();
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItemChanged, items.Add)
            .AddChildContent<DateTimeAxis>(static axis => axis.Add(static p => p.Minimum, Start).Add(static p => p.Maximum, Start.AddMinutes(8)))
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, Samples(5, 0))
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)));
        var (before, _) = LinePoint(cut, 0, 3);
        var (last, y) = LinePoint(cut, 0, 4);

        await Tap(cut, (last + ((last - before) * 0.6), y));
        await Tap(cut, (last + ((last - before) * 0.4), y));

        Assert.Equal([Samples(5, 0)[4]], items);
    }

    [Fact]
    public async Task TappingWhereThereIsNothingClearsTheSelection()
    {
        var items = new List<object?>();
        var cut = RenderLines(Samples(5, 0), Samples(5, 10), chart => chart
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItemChanged, items.Add));
        await Tap(cut, LinePoint(cut, 0, 1));
        var (x, low) = LinePoint(cut, 0, 2);
        var (_, high) = LinePoint(cut, 1, 2);

        await Tap(cut, (x, (low + high) / 2));

        Assert.Equal(2, items.Count);
        Assert.Null(items[1]);
        Assert.Empty(cut.FindAll(".mussel-dimmed"));
    }

    [Fact]
    public async Task WithoutASelectionModeTappingDoesNothing()
    {
        var items = new List<object?>();
        var cut = RenderLines(Samples(5, 0), Samples(5, 10), chart => chart
            .Add(static p => p.SelectedItemChanged, items.Add));

        await Tap(cut, LinePoint(cut, 0, 1));

        Assert.False(cut.Find(".mussel-chart").HasAttribute("data-select"));
        Assert.Empty(items);
        Assert.Empty(cut.FindAll(".mussel-selection-marks"));
    }

    [Fact]
    public async Task ABarDimsEveryOtherBar()
    {
        object? selected = null;
        var cut = RenderBars(ChartSelectionMode.Item, value => selected = value);

        await Tap(cut, BarCenter(cut, 0, 1));

        Assert.Equal(Categories[1], selected);
        Assert.All(cut.FindAll(".mussel-bars"), static x => Assert.Contains("mussel-picking", x.ClassList));
        var picked = Assert.Single(cut.FindAll(".mussel-bars .mussel-selected"));
        Assert.Equal("mussel-selected", cut.FindAll(".mussel-bars")[0].Children[1].GetAttribute("class"));
        Assert.Equal("1", picked.GetAttribute("x"));
        Assert.Contains("mussel-dimmed", cut.FindAll(".mussel-plot .mussel-series")[2].ClassList);
    }

    [Fact]
    public async Task ALabelInsideADimmedBarFadesWithIt()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.All)
            .Add(static p => p.Height, 400)
            .AddChildContent<BarSeries<CategoryItem>>(bars => bars
                .Add(static p => p.Items, Categories)
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.StackGroup, "total"))
            .AddChildContent<BarSeries<CategoryItem>>(bars => bars
                .Add(static p => p.Items, Categories)
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Other)
                .Add(static p => p.StackGroup, "total")));
        Assert.All(cut.FindAll(".mussel-data-label"), static x => Assert.NotNull(x.GetAttribute("fill")));

        await Tap(cut, BarCenter(cut, 0, 1));

        Assert.Equal(5, cut.FindAll(".mussel-data-label.mussel-dimmed").Count);
        Assert.Equal(Categories[1].Value.ToString(CultureInfo.CurrentCulture), Assert.Single(cut.FindAll(".mussel-data-label:not(.mussel-dimmed)")).TextContent);
    }

    [Fact]
    public async Task ALabelOutsideADimmedBarStaysAsItIs()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.All)
            .AddChildContent<BarSeries<CategoryItem>>(bars => bars
                .Add(static p => p.Items, Categories)
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Value)));

        await Tap(cut, BarCenter(cut, 0, 1));

        Assert.Equal(2, cut.FindAll(".mussel-bars > :not(.mussel-selected)").Count);
        Assert.Equal(3, cut.FindAll(".mussel-data-label").Count);
        Assert.Empty(cut.FindAll(".mussel-data-label.mussel-dimmed"));
    }

    [Fact]
    public async Task ACategoryPicksTheItemOfTheFirstSeriesAndMarksTheColumn()
    {
        object? selected = null;
        var lists = new List<IReadOnlyList<ChartSelection>>();
        var cut = RenderBars(ChartSelectionMode.Category, value => selected = value, lists.Add);

        await Tap(cut, BarCenter(cut, 1, 1));

        Assert.Equal(Categories[1], selected);
        Assert.Equal([new ChartSelection(null, Categories[1])], Assert.Single(lists));
        Assert.Equal(2, cut.FindAll(".mussel-bars .mussel-selected").Count);
        Assert.All(cut.FindAll(".mussel-bars .mussel-selected"), static x => Assert.Equal("1", x.GetAttribute("x")));
        Assert.Single(cut.FindAll(".mussel-selection-marks > *"));
        Assert.Empty(cut.FindAll(".mussel-dimmed:not(.mussel-data-label)"));
    }

    [Fact]
    public async Task ACategoryTapAnywhereInThePlotPicksTheNearestColumn()
    {
        object? selected = null;
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.SelectionMode, ChartSelectionMode.Category)
            .Add(static p => p.SelectedItemChanged, value => selected = value)
            .AddChildContent<LineSeries<CategoryItem>>(line => line
                .Add(static p => p.Items, Categories)
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Value)));
        var (x, _) = LinePoint(cut, 0, 2);

        await Tap(cut, (x, Number(cut.Find(".mussel-cross"), "y1") + 2));

        Assert.Equal(Categories[2], selected);
    }

    [Fact]
    public async Task TappingTheSelectedColumnAgainClearsIt()
    {
        var items = new List<object?>();
        var cut = RenderBars(ChartSelectionMode.Category, items.Add);

        await Tap(cut, BarCenter(cut, 1, 1));
        await Tap(cut, BarCenter(cut, 0, 1));

        Assert.Equal([Categories[1], null], items);
        Assert.Empty(cut.FindAll(".mussel-bars .mussel-selected"));
    }

    [Fact]
    public async Task AScatterPointIsHitWithinTwentyTwoPixels()
    {
        object? selected = null;
        PointItem[] points = [new(1, 1), new(2, 5), new(3, 2)];
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItemChanged, value => selected = value)
            .AddChildContent<ScatterSeries<PointItem>>(series => series
                .Add(static p => p.Items, points)
                .Add(static p => p.XValue, static x => x.X)
                .Add(static p => p.Y, static x => x.Y)));
        var marker = cut.FindAll(".mussel-markers > *")[1];
        var (dx, dy) = Translation(cut.Find(".mussel-markers").GetAttribute("transform")!);

        await Tap(cut, (Number(marker, "cx") + dx + 15, Number(marker, "cy") + dy + 15));

        Assert.Equal(points[1], selected);
        Assert.Equal("mussel-selected", cut.FindAll(".mussel-markers > *")[1].GetAttribute("class"));
        Assert.Contains("mussel-picking", cut.Find(".mussel-markers").ClassList);
    }

    [Fact]
    public async Task ACategoryPicksTheScatterPointsAtItsX()
    {
        PointItem[] first = [new(1, 1), new(2, 5), new(3, 2)];
        PointItem[] second = [new(1, 4), new(2, 2), new(3, 6)];
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.SelectionMode, ChartSelectionMode.Category)
            .AddChildContent<ScatterSeries<PointItem>>(series => series
                .Add(static p => p.Items, first)
                .Add(static p => p.XValue, static x => x.X)
                .Add(static p => p.Y, static x => x.Y))
            .AddChildContent<ScatterSeries<PointItem>>(series => series
                .Add(static p => p.Items, second)
                .Add(static p => p.XValue, static x => x.X)
                .Add(static p => p.Y, static x => x.Y)));
        var group = cut.Find(".mussel-markers");
        var marker = group.Children[1];
        var (dx, dy) = Translation(group.GetAttribute("transform")!);

        await Tap(cut, (Number(marker, "cx") + dx, Number(marker, "cy") + dy));

        Assert.All(cut.FindAll(".mussel-markers"), static x => Assert.Contains("mussel-picking", x.ClassList));
        Assert.Equal(["mussel-selected", "mussel-selected"], cut.FindAll(".mussel-markers").Select(static x => x.Children[1].GetAttribute("class")));
        Assert.Equal(2, cut.FindAll(".mussel-markers .mussel-selected").Count);
    }

    [Fact]
    public async Task OverlappingMarkersSelectTheSeriesDrawnOnTop()
    {
        ChartSeries? selected = null;
        PointItem[] points = [new(1, 1), new(2, 5), new(3, 2)];
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItemsChanged, value => selected = value[0].Series)
            .AddChildContent<ScatterSeries<PointItem>>(series => series
                .Add(static p => p.Items, points)
                .Add(static p => p.XValue, static x => x.X)
                .Add(static p => p.Y, static x => x.Y)
                .Add(static p => p.Title, "First"))
            .AddChildContent<ScatterSeries<PointItem>>(series => series
                .Add(static p => p.Items, points)
                .Add(static p => p.XValue, static x => x.X)
                .Add(static p => p.Y, static x => x.Y)
                .Add(static p => p.Title, "Second")));
        var top = cut.FindAll(".mussel-markers")[1];
        var marker = top.Children[1];
        var (dx, dy) = Translation(top.GetAttribute("transform")!);

        await Tap(cut, (Number(marker, "cx") + dx, Number(marker, "cy") + dy));

        Assert.Equal("Second", selected?.Title);
        Assert.Equal([null, "mussel-selected"], cut.FindAll(".mussel-markers").Select(static x => x.Children[1].GetAttribute("class")));
    }

    [Fact]
    public async Task TappingInsideAnAreaPicksTheNearerPoint()
    {
        object? selected = null;
        var items = Samples(5, 10);
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItemChanged, value => selected = value)
            .AddChildContent<AreaSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)));
        var (left, top) = LinePoint(cut, 0, 1);
        var (right, _) = LinePoint(cut, 0, 2);

        await Tap(cut, (left + ((right - left) * 0.6), top + 60));

        Assert.Equal(items[2], selected);
    }

    [Theory]
    [InlineData(ChartScaleDistribution.Linear, 5)]
    [InlineData(ChartScaleDistribution.Log, 5)]
    [InlineData(ChartScaleDistribution.Log, 0)]
    public async Task TappingInsideABandPicksItsNearerPoint(ChartScaleDistribution distribution, double low)
    {
        object? selected = null;
        CategoryItem[] items = [new("A", low, 100), new("B", low, 100), new("C", low, 100)];
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItemChanged, value => selected = value)
            .AddChildContent<NumericAxis>(axis => axis.Add(static p => p.ScaleDistribution, distribution).Add(static p => p.Minimum, 1).Add(static p => p.Maximum, 1000))
            .AddChildContent<RangeAreaSeries<CategoryItem>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Low, static x => x.Value)
                .Add(static p => p.High, static x => x.Other)));
        var plot = cut.Find("svg.mussel-chart-svg");
        var (width, height) = (Number(plot, "width"), Number(plot, "height"));

        await Tap(cut, (width / 2, height * (distribution == ChartScaleDistribution.Log ? 0.6 : 0.88)));
        var inside = selected;
        selected = null;
        await Tap(cut, (width / 2, height * 0.1));

        Assert.Equal(items[1], inside);
        Assert.Null(selected);
    }

    [Fact]
    public async Task TheSelectionFollowsItsItemInAListWithoutTelling()
    {
        var calls = 0;
        var items = Samples(5, 0).ToList();
        var cut = RenderLines(items, null, chart => chart
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItemChanged, _ => calls++));
        await Tap(cut, LinePoint(cut, 0, 2));

        items.Insert(0, new Sample(Start.AddMinutes(-1), 7));
        cut.Render();

        Assert.Equal(1, calls);
        var mark = cut.Find(".mussel-selection-marks > circle");
        var (x, y) = LinePoint(cut, 0, 3);
        Assert.Equal(x, Number(mark, "cx"), 1);
        Assert.Equal(y, Number(mark, "cy"), 1);
    }

    [Fact]
    public async Task TheMarkStaysWhileTheListMovesAndIsRenewedForAnotherItem()
    {
        var items = Samples(5, 0).ToList();
        var cut = RenderLines(items, null, static chart => chart.Add(static p => p.SelectionMode, ChartSelectionMode.Item));
        await Tap(cut, LinePoint(cut, 0, 2));
        var first = MarkKeys(cut);

        items.RemoveAt(0);
        cut.Render();
        var moved = MarkKeys(cut);
        await Tap(cut, LinePoint(cut, 0, 3));

        Assert.Single(first);
        Assert.Equal(first, moved);
        Assert.NotEqual(first, MarkKeys(cut));
    }

    [Fact]
    public async Task RemovingTheSelectedItemClearsTheSelectionAndTells()
    {
        var items = Samples(5, 0).ToList();
        var calls = new List<string>();
        var cut = RenderLines(items, null, chart => chart
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItemsChanged, list => calls.Add(List(list)))
            .Add(static p => p.SelectedItemChanged, item => calls.Add($"item {(item as Sample)?.Value}")));
        await Tap(cut, LinePoint(cut, 0, 2));

        items.RemoveAt(2);
        await cut.InvokeAsync(() => cut.Render());

        Assert.Equal(["list First:2", "item 2", "list ", "item "], calls);
        Assert.Empty(cut.FindAll(".mussel-selection-marks"));
    }

    [Fact]
    public async Task ARingBufferKeepsTheSelectionUntilItIsPushedOut()
    {
        var buffer = new ChartRingBuffer<Sample>(4);
        foreach (var item in Samples(5, 0))
        {
            buffer.Push(item);
        }

        var items = new List<object?>();
        var cut = RenderLines(buffer, null, chart => chart
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItemChanged, items.Add));
        await Tap(cut, LinePoint(cut, 0, 1));

        buffer.Push(new Sample(Start.AddMinutes(5), 5));
        await cut.InvokeAsync(() => cut.Render());

        Assert.Single(items);
        Assert.Single(cut.FindAll(".mussel-selection-marks > *"));

        buffer.Push(new Sample(Start.AddMinutes(6), 6));
        await cut.InvokeAsync(() => cut.Render());

        Assert.Equal([Samples(5, 0)[2], null], items);
        Assert.Empty(cut.FindAll(".mussel-selection-marks"));
    }

    [Fact]
    public void AnItemFromTheParentIsFoundInARingBufferThatHasWrapped()
    {
        var buffer = new ChartRingBuffer<Sample>(4);
        foreach (var item in Samples(6, 0))
        {
            buffer.Push(item);
        }

        var cut = RenderLines(buffer, null, static chart => chart
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItem, Samples(6, 0)[3]));

        var mark = cut.Find(".mussel-selection-marks > circle");
        var (x, y) = LinePoint(cut, 0, 1);
        Assert.Equal(x, Number(mark, "cx"), 1);
        Assert.Equal(y, Number(mark, "cy"), 1);
    }

    [Fact]
    public async Task AnItemThatIsNotThereYetIsSelectedWithoutTellingAgainWhenItArrives()
    {
        var items = Samples(3, 0).ToList();
        var later = new Sample(Start.AddMinutes(3), 9);
        var calls = new List<string>();
        var cut = RenderLines(items, null, chart => chart
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItem, later)
            .Add(static p => p.SelectedItemsChanged, list => calls.Add(List(list)))
            .Add(static p => p.SelectedItemChanged, _ => calls.Add("item")));

        Assert.Empty(cut.FindAll(".mussel-selection-marks"));

        items.Add(later);
        await cut.InvokeAsync(() => cut.Render());

        Assert.Single(cut.FindAll(".mussel-selection-marks > *"));
        Assert.Equal(["list :9"], calls);
    }

    [Fact]
    public async Task TurningSelectionOffClearsAndTells()
    {
        var items = new List<object?>();
        var cut = RenderLines(Samples(5, 0), null, chart => chart
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItemChanged, items.Add));
        await Tap(cut, LinePoint(cut, 0, 1));

        await cut.InvokeAsync(() => cut.Render(static parameters => parameters.Add(static p => p.SelectionMode, ChartSelectionMode.None)));

        Assert.Equal([Samples(5, 0)[1], null], items);
        Assert.Empty(cut.FindAll(".mussel-selection-marks"));
    }

    [Fact]
    public async Task AHiddenSeriesKeepsItsSelectionWithoutDrawingIt()
    {
        var items = new List<object?>();
        var cut = RenderLines(Samples(5, 0), Samples(5, 10), chart => chart
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.LegendToggleEnabled, true)
            .Add(static p => p.SelectedItemChanged, items.Add));
        await Tap(cut, LinePoint(cut, 0, 1));

        await cut.FindAll(".mussel-legend-item")[0].ClickAsync(new());

        Assert.Empty(cut.FindAll(".mussel-selection-marks"));
        Assert.Empty(cut.FindAll(".mussel-dimmed"));

        await cut.FindAll(".mussel-legend-item")[0].ClickAsync(new());

        Assert.Single(cut.FindAll(".mussel-selection-marks > *"));
        Assert.Single(items);
    }

    [Fact]
    public void AnItemFromTheParentIsDrawnAndOnlyTheListIsTold()
    {
        var first = Samples(5, 0);
        var items = new List<object?>();
        var lists = new List<IReadOnlyList<ChartSelection>>();
        var cut = RenderLines(first, Samples(5, 10), chart => chart
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItem, first[3])
            .Add(static p => p.SelectedItemChanged, items.Add)
            .Add(static p => p.SelectedItemsChanged, lists.Add));

        Assert.Single(cut.FindAll(".mussel-selection-marks > *"));
        Assert.Empty(items);
        Assert.Equal([first[3]], Assert.Single(lists).Select(static x => x.Item));
        Assert.Equal("First", lists[0][0].Series?.Title);
    }

    [Fact]
    public async Task AnItemFromTheParentIsTakenFromAVisibleSeriesFirst()
    {
        var cut = Render<MusselChartView>(static parameters => parameters
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.LegendToggleEnabled, true)
            .AddChildContent<BarSeries<CategoryItem>>(bars => bars
                .Add(static p => p.Items, Categories)
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.Title, "First"))
            .AddChildContent<BarSeries<CategoryItem>>(bars => bars
                .Add(static p => p.Items, Categories)
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Other)
                .Add(static p => p.Title, "Second")));
        await cut.FindAll(".mussel-legend-item")[0].ClickAsync(new());

        await cut.InvokeAsync(() => cut.Render(static parameters => parameters.Add(static p => p.SelectedItem, Categories[1])));

        Assert.Single(cut.FindAll(".mussel-bars .mussel-selected"));
    }

    [Fact]
    public async Task TheParentPassingTheSameItemAgainWithoutTheEventKeepsTheTapAndPassingTheTappedItemFirstTakesItBack()
    {
        var first = Samples(5, 0);
        var cut = RenderLines(first, Samples(5, 10), chart => chart
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItem, first[1]));

        await Tap(cut, LinePoint(cut, 0, 3));
        cut.Render(parameters => parameters.Add(static p => p.SelectedItem, first[1]));
        var kept = Number(Assert.Single(cut.FindAll(".mussel-selection-marks > circle")), "cx");
        cut.Render(parameters => parameters.Add(static p => p.SelectedItem, first[3]));
        cut.Render(parameters => parameters.Add(static p => p.SelectedItem, first[1]));

        Assert.Equal(LinePoint(cut, 0, 3).X, kept, 1);
        Assert.Equal(LinePoint(cut, 0, 1).X, Number(Assert.Single(cut.FindAll(".mussel-selection-marks > circle")), "cx"), 1);
    }

    [Fact]
    public void TheSelectedPointGetsAMarkerOfTheSeriesShapeEvenWithoutMarkers()
    {
        var first = Samples(5, 0);
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItem, first[3])
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, first)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.ShowMarkers, ChartVisibilityMode.Never)
                .Add(static p => p.MarkerShape, ChartMarkerShape.Diamond)
                .Add(static p => p.MarkerSize, 10)));

        var mark = cut.Find(".mussel-selection-marks > path");
        Assert.StartsWith("M", mark.GetAttribute("d"), StringComparison.Ordinal);
        Assert.Empty(cut.FindAll(".mussel-point-markers"));
    }

    [Fact]
    public async Task ATapAfterTheViewIsGoneDoesNothing()
    {
        var items = new List<object?>();
        var cut = RenderLines(Samples(5, 0), null, chart => chart
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItemChanged, items.Add));
        var (x, y) = LinePoint(cut, 0, 1);
        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());

        await cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnTapAsync(x, y));

        Assert.Empty(items);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ATapIsAnsweredBeforeItsHandlerEndsAndAFailureReachesTheErrorBoundary(bool late)
    {
        var hold = new TaskCompletionSource();
        var boundary = RenderTapped(_ => late ? hold.Task : throw new InvalidOperationException("no place"), out var answers);

        await boundary.Find("button").ClickAsync(new());

        Assert.Equal([true], answers);
        if (late)
        {
            Assert.Single(boundary.FindAll(".mussel-selection-marks > *"));
            hold.SetException(new InvalidOperationException("no place"));
        }

        await boundary.WaitForAssertionAsync(() => Assert.Equal("no place", boundary.Markup));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ACanceledHandlerAndOneThatFailsAfterTheViewIsGoneAreNotReported(bool gone)
    {
        var hold = new TaskCompletionSource();
        var boundary = RenderTapped(_ => hold.Task, out _);
        await boundary.Find("button").ClickAsync(new());

        if (gone)
        {
            await boundary.InvokeAsync(() => boundary.FindComponent<MusselChartView>().Instance.DisposeAsync().AsTask());
            await boundary.InvokeAsync(() => hold.SetException(new InvalidOperationException("no place")));
        }
        else
        {
            await boundary.InvokeAsync(hold.SetCanceled);
        }

        Assert.Single(boundary.FindAll(".mussel-selection-marks > *"));
        Assert.False(Renderer.UnhandledException.IsCompleted);
    }

    private IRenderedComponent<IComponent> RenderTapped(Func<object?, Task> selected, out List<bool?> answers)
    {
        var samples = Samples(5, 0);
        var answered = new List<bool?>();
        var views = new List<IRenderedComponent<MusselChartView>>();
        var click = EventCallback.Factory.Create(this, () =>
        {
            var answer = Tap(views[0], LinePoint(views[0], 0, 1));
            answered.Add(answer.IsCompletedSuccessfully ? answer.Result : null);
        });
        var boundary = Render<ErrorBoundary>(parameters => parameters
            .Add(static p => p.ErrorContent, static ex => builder => builder.AddContent(0, ex.Message))
            .AddChildContent(builder =>
            {
                builder.OpenElement(0, "button");
                builder.AddAttribute(1, "onclick", click);
                builder.CloseElement();
            })
            .AddChildContent<MusselChartView>(chart => chart
                .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
                .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
                .Add(static p => p.SelectedItemChanged, selected)
                .AddChildContent<LineSeries<Sample>>(series => series
                    .Add(static p => p.Items, samples)
                    .Add(static p => p.X, static x => x.Time)
                    .Add(static p => p.Y, static x => x.Value))));
        views.Add(boundary.FindComponent<MusselChartView>());
        answers = answered;
        return boundary;
    }

    private static Sample[] Samples(int count, double offset) =>
        Enumerable.Range(0, count).Select(i => new Sample(Start.AddMinutes(i), offset + i)).ToArray();

    private static Task<bool?> Tap(IRenderedComponent<MusselChartView> cut, (double X, double Y) point) =>
        cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnTapAsync(point.X, point.Y));

    private IRenderedComponent<MusselChartView> RenderLines(IReadOnlyList<Sample> first, IReadOnlyList<Sample>? second, Action<ComponentParameterCollectionBuilder<MusselChartView>> chart) =>
        Render<MusselChartView>(parameters =>
        {
            parameters.Add(static p => p.TimeZone, TimeZoneInfo.Utc);
            chart(parameters);
            parameters.AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, first)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.Title, "First"));
            if (second is not null)
            {
                parameters.AddChildContent<LineSeries<Sample>>(series => series
                    .Add(static p => p.Items, second)
                    .Add(static p => p.X, static x => x.Time)
                    .Add(static p => p.Y, static x => x.Value)
                    .Add(static p => p.Title, "Second"));
            }
        });

    private IRenderedComponent<MusselChartView> RenderBars(ChartSelectionMode mode, Action<object?> selected, Action<IReadOnlyList<ChartSelection>>? items = null) =>
        Render<MusselChartView>(parameters => parameters
            .Add(static p => p.SelectionMode, mode)
            .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.All)
            .Add(static p => p.SelectedItemChanged, selected)
            .Add(static p => p.SelectedItemsChanged, items ?? (static _ => { }))
            .AddChildContent<BarSeries<CategoryItem>>(bars => bars
                .Add(static p => p.Items, Categories)
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Value))
            .AddChildContent<BarSeries<CategoryItem>>(bars => bars
                .Add(static p => p.Items, Categories)
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Other))
            .AddChildContent<LineSeries<CategoryItem>>(line => line
                .Add(static p => p.Items, Categories.Select(static x => x with { Other = x.Other + 1 }).ToArray())
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Other)));

    private static (double X, double Y) LinePoint(IRenderedComponent<MusselChartView> cut, int series, int index)
    {
        var group = cut.FindAll(".mussel-plot .mussel-series")[series];
        var points = new List<(double X, double Y)>();
        foreach (var path in group.QuerySelectorAll(".mussel-stroke path"))
        {
            foreach (var text in (path.GetAttribute("d") ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var pair = text.TrimStart('M').Split(',');
                var point = (Double.Parse(pair[0], CultureInfo.InvariantCulture), Double.Parse(pair[1], CultureInfo.InvariantCulture));
                if ((points.Count == 0) || !points[^1].Equals(point))
                {
                    points.Add(point);
                }
            }
        }

        return Map(group.Closest(".mussel-plot")!, points[index].X, points[index].Y);
    }

    private static (double X, double Y) BarCenter(IRenderedComponent<MusselChartView> cut, int series, int index)
    {
        var group = cut.FindAll(".mussel-bars")[series];
        var rect = group.Children[index];
        var (dx, _) = Translation(group.GetAttribute("transform")!);
        var x = Number(rect, "x") + dx + (Number(rect, "width") / 2);
        var y = Number(rect, "y") + (Number(rect, "height") / 2);
        return Map(group.Closest(".mussel-plot")!, x, y);
    }

    private static string List(IEnumerable<ChartSelection> items) =>
        $"list {String.Join(' ', items.Select(static x => $"{x.Series?.Title}:{(x.Item as Sample)?.Value}"))}";

    private static SelectionMarkKey[] MarkKeys(IRenderedComponent<MusselChartView> cut) =>
        [.. ((List<SelectionMarkView>)typeof(MusselChartView).GetField("selectionMarks", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(cut.Instance)!).Select(static x => x.Key)];

    private static (double X, double Y) Map(IElement plot, double x, double y)
    {
        var values = plot.GetAttribute("transform")!["matrix(".Length..^1].Split(' ').Select(static x => Double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        return ((values[0] * x) + (values[2] * y) + values[4], (values[1] * x) + (values[3] * y) + values[5]);
    }

    private static (double X, double Y) Translation(string transform)
    {
        var values = transform["translate(".Length..^1].Split(' ').Select(static x => Double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        return (values[0], values.Length > 1 ? values[1] : 0);
    }

    private static double Number(IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);
}
