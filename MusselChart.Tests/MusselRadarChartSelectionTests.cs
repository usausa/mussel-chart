namespace MusselChart;

using System.Collections;
using System.Reflection;

using AngleSharp.Dom;

using MusselChart.Internal;

public sealed class MusselRadarChartSelectionTests : BunitContext
{
    private static readonly ChartEntry[] First = [new("A", 10), new("B", 20), new("C", 30), new("D", 40)];

    private static readonly ChartEntry[] Second = [new("B", 15), new("E", 25)];

    public MusselRadarChartSelectionTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public async Task TappingNearAVertexSelectsItsItemAndTellsTheSeriesFirst()
    {
        var calls = new List<string>();
        var cut = RenderRadar(ChartSelectionMode.Item, calls);
        var (x, y) = Vertex(cut, 0, 1);

        await Tap(cut, (x + 3, y + 3));

        Assert.Equal(["series First", "item B20"], calls);
        Assert.Equal(["mussel-radar-fill", "mussel-radar-fill mussel-dimmed"], cut.FindAll("polygon").Select(static p => p.GetAttribute("class")));
        var mark = Assert.Single(cut.FindAll(".mussel-radar-marks circle"));
        Assert.Equal((x, y), (Number(mark, "cx"), Number(mark, "cy")));
        Assert.Equal("4", mark.GetAttribute("r"));
        Assert.Equal(cut.FindAll("polygon")[0].GetAttribute("fill"), mark.GetAttribute("fill"));
        Assert.Empty(cut.FindAll(".mussel-radar-picked"));
    }

    [Fact]
    public async Task AVertexIsHitWithinTwentyTwoPixels()
    {
        var calls = new List<string>();
        var cut = RenderRadar(ChartSelectionMode.Item, calls);
        var (x, y) = Vertex(cut, 0, 3);
        var (centerX, centerY) = Center(cut);
        var length = Math.Sqrt(((x - centerX) * (x - centerX)) + ((y - centerY) * (y - centerY)));

        await Tap(cut, (x + ((x - centerX) / length * 23), y + ((y - centerY) / length * 23)));
        await Tap(cut, (x + ((x - centerX) / length * 21), y + ((y - centerY) / length * 21)));

        Assert.Equal(["series First", "item D40"], calls);
    }

    [Fact]
    public async Task VerticesInOnePlaceSelectTheSeriesDrawnOnTop()
    {
        var calls = new List<string>();
        ChartEntry[] same = [new("B", 20), new("E", 25)];
        var cut = Render<MusselRadarChartView>(parameters => parameters
            .Add(static p => p.Height, 300)
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedSeriesChanged, series => calls.Add($"series {series?.Title}"))
            .AddChildContent<RadarSeries<ChartEntry>>(static series => series.Add(static p => p.Items, First).Add(static p => p.Title, "First"))
            .AddChildContent<RadarSeries<ChartEntry>>(series => series.Add(static p => p.Items, same).Add(static p => p.Title, "Second")));

        await Tap(cut, Vertex(cut, 0, 1));

        Assert.Equal(["series Second"], calls);
    }

    [Fact]
    public async Task TheMarkOfTheSecondSeriesIsOnItsVertexInItsColor()
    {
        var cut = RenderRadar(ChartSelectionMode.Item, []);
        var vertex = Vertex(cut, 1, 1);

        await Tap(cut, vertex);

        var mark = Assert.Single(cut.FindAll(".mussel-radar-marks circle"));
        Assert.Equal(vertex, (Number(mark, "cx"), Number(mark, "cy")));
        Assert.Equal(cut.FindAll("polygon")[1].GetAttribute("fill"), mark.GetAttribute("fill"));
    }

    [Fact]
    public async Task AHiddenSeriesCannotBeTapped()
    {
        var calls = new List<string>();
        var cut = RenderRadar(ChartSelectionMode.Item, calls, static parameters => parameters.Add(static p => p.LegendToggleEnabled, true));
        var point = Vertex(cut, 1, 1);

        await cut.FindAll(".mussel-view-legend-item")[1].ClickAsync(new());
        await Tap(cut, point);

        Assert.Empty(calls);
    }

    [Fact]
    public async Task ATapRightAfterAPushPicksFromWhatIsDrawn()
    {
        var buffer = new ChartRingBuffer<ChartEntry>(4);
        foreach (var entry in First)
        {
            buffer.Push(entry);
        }

        var calls = new List<string>();
        var cut = Render<MusselRadarChartView>(parameters => parameters
            .Add(static p => p.Height, 300)
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItemChanged, item => calls.Add($"item {(item as ChartEntry)?.Label}{(item as ChartEntry)?.Value}"))
            .AddChildContent<RadarSeries<ChartEntry>>(series => series.Add(static p => p.Items, buffer).Add(static p => p.Title, "First")));
        var (x, y) = Vertex(cut, 0, 1);

        await cut.InvokeAsync(() =>
        {
            buffer.Push(new ChartEntry("E", 50));
            return new ChartScriptBridge(cut.Instance).OnTapAsync(x, y);
        });

        Assert.Equal(["item B20"], calls);
    }

    [Fact]
    public async Task TappingTheSelectedVertexAgainOrFarFromEveryVertexClearsIt()
    {
        var calls = new List<string>();
        var cut = RenderRadar(ChartSelectionMode.Item, calls);

        await Tap(cut, Vertex(cut, 1, 1));
        await Tap(cut, Vertex(cut, 1, 1));
        await Tap(cut, Vertex(cut, 0, 3));
        await Tap(cut, (2, 2));

        Assert.Equal(["series Second", "item E25", "series ", "item ", "series First", "item D40", "series ", "item "], calls);
        Assert.Empty(cut.FindAll(".mussel-radar-marks circle"));
        Assert.Empty(cut.FindAll(".mussel-dimmed"));
    }

    [Fact]
    public async Task ACategoryPicksTheFirstVisibleSeriesAndMarksTheAxis()
    {
        var calls = new List<string>();
        var cut = RenderRadar(ChartSelectionMode.Category, calls);

        await Tap(cut, Vertex(cut, 1, 0));

        Assert.Equal(["item B20"], calls);
        Assert.Equal(2, cut.FindAll(".mussel-radar-marks circle").Count);
        Assert.Empty(cut.FindAll(".mussel-dimmed"));
        Assert.Equal(["B"], cut.FindAll(".mussel-radar-picked").Select(static x => x.TextContent));
    }

    [Fact]
    public async Task ACategoryTapInsideTheRadarPicksTheNearestAxisAndTheSameAxisClearsIt()
    {
        var calls = new List<string>();
        var cut = RenderRadar(ChartSelectionMode.Category, calls);
        var (x, y) = Vertex(cut, 0, 2);
        var (centerX, centerY) = Center(cut);
        var inside = (centerX + ((x - centerX) * 0.3), centerY + ((y - centerY) * 0.3));

        await Tap(cut, inside);
        var marks = cut.FindAll(".mussel-radar-marks circle").Count;
        await Tap(cut, (x, y));

        Assert.Equal(["item C30", "item "], calls);
        Assert.Equal(1, marks);
        Assert.Empty(cut.FindAll(".mussel-radar-picked"));
    }

    [Fact]
    public async Task ACategoryTapBetweenTwoAxesTakesTheNearerAxis()
    {
        var calls = new List<string>();
        var cut = RenderRadar(ChartSelectionMode.Category, calls);
        var (x, y) = Vertex(cut, 0, 2);
        var (centerX, centerY) = Center(cut);
        var length = 0.3 * Math.Sqrt(((x - centerX) * (x - centerX)) + ((y - centerY) * (y - centerY)));
        var angle = 115 * Math.PI / 180;

        await Tap(cut, (centerX + (Math.Sin(angle) * length), centerY - (Math.Cos(angle) * length)));

        Assert.Equal(["item C30"], calls);
    }

    [Fact]
    public async Task ACategoryTakesTheAxisOfTheNearestVertex()
    {
        var calls = new List<string>();
        ChartEntry[] low = [new("A", 2)];
        var cut = RenderRadar(ChartSelectionMode.Category, calls, parameters => parameters.AddChildContent<RadarSeries<ChartEntry>>(series => series.Add(static p => p.Items, low).Add(static p => p.Title, "Low")));
        var (x, y) = Vertex(cut, 2, 0);

        await Tap(cut, (x + 10, y + 3));

        Assert.Equal(["item A10"], calls);
    }

    [Fact]
    public async Task ACategoryTakesTheItemOfTheNextSeriesWhenTheFirstHasNoValueThere()
    {
        var calls = new List<string>();
        var cut = RenderRadar(ChartSelectionMode.Category, calls);

        await Tap(cut, Vertex(cut, 1, 1));

        Assert.Equal(["item E25"], calls);
    }

    [Fact]
    public async Task ACategorySkipsAHiddenFirstSeries()
    {
        var calls = new List<string>();
        var cut = RenderRadar(ChartSelectionMode.Category, calls, static parameters => parameters.Add(static p => p.LegendToggleEnabled, true));

        await cut.FindAll(".mussel-view-legend-item")[0].ClickAsync(new());
        await Tap(cut, Vertex(cut, 0, 0));

        Assert.Equal(["item B15"], calls);
    }

    [Fact]
    public async Task ACategoryKeepsItsItemWhenItsSeriesIsHidden()
    {
        var calls = new List<string>();
        var cut = RenderRadar(ChartSelectionMode.Category, calls, static parameters => parameters.Add(static p => p.LegendToggleEnabled, true));

        await Tap(cut, Vertex(cut, 0, 1));
        await cut.FindAll(".mussel-view-legend-item")[0].ClickAsync(new());

        Assert.Equal(["item B20"], calls);
        Assert.Single(cut.FindAll(".mussel-radar-marks circle"));
    }

    [Fact]
    public async Task TheMarksStayWhileTheScaleChangesAndAreRenewedForAnotherAxis()
    {
        var cut = RenderRadar(ChartSelectionMode.Category, []);
        await Tap(cut, Vertex(cut, 1, 0));
        var picked = MarkKeys(cut);
        var before = Center(cut.Find(".mussel-radar-marks circle"));

        cut.FindComponents<RadarSeries<ChartEntry>>()[1].Render(static parameters => parameters.Add(static p => p.Items, [Second[0], new ChartEntry("E", 80)]));
        var scaled = MarkKeys(cut);
        var moved = Center(cut.Find(".mussel-radar-marks circle"));
        await Tap(cut, Vertex(cut, 0, 2));

        Assert.Equal(2, picked.Length);
        Assert.NotEqual(before, moved);
        Assert.Equal(picked, scaled);
        Assert.DoesNotContain(Assert.Single(MarkKeys(cut)), picked);
    }

    [Fact]
    public async Task AHiddenSeriesKeepsItsSelectionWithoutDrawingIt()
    {
        var calls = new List<string>();
        var cut = RenderRadar(ChartSelectionMode.Item, calls, static parameters => parameters.Add(static p => p.LegendToggleEnabled, true));
        await Tap(cut, Vertex(cut, 1, 1));

        await cut.FindAll(".mussel-view-legend-item")[1].ClickAsync(new());
        var hidden = cut.FindAll(".mussel-radar-marks circle").Count;
        var dimmed = cut.FindAll(".mussel-dimmed").Count;
        await cut.FindAll(".mussel-view-legend-item")[1].ClickAsync(new());

        Assert.Equal(["series Second", "item E25"], calls);
        Assert.Equal(0, hidden);
        Assert.Equal(0, dimmed);
        Assert.Single(cut.FindAll(".mussel-radar-marks circle"));
        Assert.Single(cut.FindAll(".mussel-dimmed"));
    }

    [Fact]
    public void AnItemFromTheParentIsDrawnAndOnlyItsSeriesIsTold()
    {
        var calls = new List<string>();
        var cut = RenderRadar(ChartSelectionMode.Item, calls, static parameters => parameters.Add(static p => p.SelectedItem, First[2]));

        Assert.Equal(["series First"], calls);
        Assert.Single(cut.FindAll(".mussel-radar-marks circle"));
        Assert.Equal(Vertex(cut, 0, 2), Center(cut.Find(".mussel-radar-marks circle")));
    }

    [Fact]
    public void RemovingTheSelectedItemClearsTheSelectionAndTells()
    {
        var calls = new List<string>();
        var cut = RenderRadar(ChartSelectionMode.Item, calls, static parameters => parameters.Add(static p => p.SelectedItem, Second[1]));
        calls.Clear();

        cut.FindComponents<RadarSeries<ChartEntry>>()[1].Render(static parameters => parameters.Add(static p => p.Items, [Second[0]]));

        Assert.Equal(["series ", "item "], calls);
        Assert.Empty(cut.FindAll(".mussel-radar-marks circle"));
    }

    private static Task Tap(IRenderedComponent<MusselRadarChartView> cut, (double X, double Y) point) =>
        cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnTapAsync(point.X, point.Y));

    private static (double X, double Y) Vertex(IRenderedComponent<MusselRadarChartView> cut, int series, int index)
    {
        var pair = cut.FindAll("polygon")[series].GetAttribute("points")!.Split(' ')[index].Split(',');
        return (Double.Parse(pair[0], CultureInfo.InvariantCulture), Double.Parse(pair[1], CultureInfo.InvariantCulture));
    }

    private static (double X, double Y) Center(IRenderedComponent<MusselRadarChartView> cut)
    {
        var spoke = cut.Find(".mussel-grid-line").GetAttribute("d")!.Split('M')[^1];
        var start = spoke[..spoke.IndexOf('L', StringComparison.Ordinal)].Split(' ');
        return (Double.Parse(start[0], CultureInfo.InvariantCulture), Double.Parse(start[1], CultureInfo.InvariantCulture));
    }

    private static (double X, double Y) Center(IElement mark) => (Number(mark, "cx"), Number(mark, "cy"));

    private static object?[] MarkKeys(IRenderedComponent<MusselRadarChartView> cut) =>
        [.. ((IList)typeof(MusselRadarChartView).GetField("selectionMarks", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(cut.Instance)!).Cast<object>().Select(static x => x.GetType().GetProperty("Key")!.GetValue(x))];

    private static double Number(IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);

    private IRenderedComponent<MusselRadarChartView> RenderRadar(ChartSelectionMode mode, List<string> calls, Action<ComponentParameterCollectionBuilder<MusselRadarChartView>>? configure = null) =>
        Render<MusselRadarChartView>(parameters =>
        {
            parameters
                .Add(static p => p.Height, 300)
                .Add(static p => p.SelectionMode, mode)
                .Add(static p => p.SelectedSeriesChanged, series => calls.Add($"series {series?.Title}"))
                .Add(static p => p.SelectedItemChanged, item => calls.Add($"item {(item as ChartEntry)?.Label}{(item as ChartEntry)?.Value}"))
                .AddChildContent<RadarSeries<ChartEntry>>(static series => series.Add(static p => p.Items, First).Add(static p => p.Title, "First"))
                .AddChildContent<RadarSeries<ChartEntry>>(static series => series.Add(static p => p.Items, Second).Add(static p => p.Title, "Second"));
            configure?.Invoke(parameters);
        });
}
