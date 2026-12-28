namespace MusselChart;

using MusselChart.Internal;

public sealed class MusselRadialBarSelectionTests : BunitContext
{
    private static readonly ChartEntry[] Entries = [new("A", 50), new("B", 25), new("C", 75)];

    public MusselRadialBarSelectionTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public async Task TappingARingSelectsItsEntryDimsTheOthersAndShowsItInTheCenter()
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderRings(selected);

        await Tap(cut, RingStart(cut, 1));

        Assert.Equal([Entries[1]], selected);
        Assert.Equal(["mussel-ring mussel-dimmed", "mussel-ring", "mussel-ring mussel-dimmed"], cut.FindAll("g.mussel-ring").Select(static x => x.GetAttribute("class")));
        Assert.Equal("25%", cut.Find(".mussel-radial-center").TextContent);
        Assert.Equal("B", cut.Find(".mussel-radial-caption").TextContent);
        Assert.Empty(cut.FindAll(".mussel-rings-hover"));
    }

    [Fact]
    public async Task TappingTheSelectedRingAgainOrBesideTheRingsClearsIt()
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderRings(selected);

        await Tap(cut, (4, 4));
        await Tap(cut, RingStart(cut, 0));
        await Tap(cut, RingStart(cut, 0));
        await Tap(cut, RingStart(cut, 2));
        await Tap(cut, (4, 4));

        Assert.Equal([Entries[0], null, Entries[2], null], selected);
        Assert.Empty(cut.FindAll(".mussel-dimmed"));
        Assert.Equal("50%", cut.Find(".mussel-radial-center").TextContent);
    }

    [Fact]
    public async Task OnlyTheSweptPartOfARingIsHit()
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderRings(selected, static parameters => parameters.Add(static p => p.SweepAngle, 180));
        var (x, y) = RingStart(cut, 1);

        await Tap(cut, (x - 2, y));
        await Tap(cut, (x, y));

        Assert.Equal([Entries[1]], selected);
    }

    [Fact]
    public async Task ATapInTheGapBesideARingSelectsIt()
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderRings(selected);
        var thickness = Double.Parse(cut.Find("g.mussel-rings").GetAttribute("stroke-width")!, CultureInfo.InvariantCulture);
        var (x, y) = RingStart(cut, 1);

        await Tap(cut, (x, y - (thickness / 2) - 1));

        Assert.Equal([Entries[1]], selected);
    }

    [Fact]
    public async Task TheLegendSelectsARingAndClearsIt()
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderRings(selected);

        await cut.FindAll(".mussel-view-legend-item")[2].ClickAsync(new());
        var picked = cut.FindAll("g.mussel-ring").Select(static x => x.GetAttribute("class")).ToList();
        await cut.FindAll(".mussel-view-legend-item")[2].ClickAsync(new());

        Assert.Equal([Entries[2], null], selected);
        Assert.Equal(["mussel-ring mussel-dimmed", "mussel-ring mussel-dimmed", "mussel-ring"], picked);
        Assert.Contains("mussel-view-toggle", cut.Find(".mussel-view").ClassName, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TheLegendIsNotClickableWithoutSelection()
    {
        var selected = new List<ChartEntry?>();
        var cut = Render<MusselRadialBarView>(parameters => parameters
            .Add(static p => p.Items, Entries)
            .Add(static p => p.SelectedItemChanged, selected.Add));

        await cut.FindAll(".mussel-view-legend-item")[2].ClickAsync(new());

        Assert.DoesNotContain("mussel-view-toggle", cut.Find(".mussel-view").ClassName, StringComparison.Ordinal);
        Assert.Null(cut.Find(".mussel-view-plot").GetAttribute("data-select"));
        Assert.Empty(selected);
    }

    [Fact]
    public async Task ADimmedRingDimsItsGlowToo()
    {
        var cut = RenderRings([], static parameters => parameters.Add(static p => p.BarGlow, true));

        await Tap(cut, RingStart(cut, 0));

        Assert.Equal([null, "mussel-dimmed", "mussel-dimmed"], cut.FindAll(".mussel-radial-glow > g").Select(static x => x.GetAttribute("class")));
    }

    [Fact]
    public async Task TheSelectedCenterIsEmptyUntilARingIsPicked()
    {
        var cut = RenderRings([], static parameters => parameters.Add(static p => p.CenterValueMode, ChartCenterValueMode.Selected));
        var before = cut.FindAll(".mussel-radial-center").Count;

        await Tap(cut, RingStart(cut, 2));

        Assert.Equal(0, before);
        Assert.Equal("75%", cut.Find(".mussel-radial-center").TextContent);
        Assert.Equal("C", cut.Find(".mussel-radial-caption").TextContent);
    }

    [Fact]
    public async Task TheCenterShowsTheRingThatWasSelectedLast()
    {
        var lists = new List<IReadOnlyList<ChartEntry>>();
        var cut = RenderRings([], parameters => parameters.Add(static p => p.MultiSelectEnabled, true).Add(static p => p.SelectedItemsChanged, lists.Add));

        await Tap(cut, RingStart(cut, 2));
        await Tap(cut, RingStart(cut, 1));
        var center = cut.Find(".mussel-radial-center").TextContent;
        var classes = cut.FindAll("g.mussel-ring").Select(static x => x.GetAttribute("class")).ToList();
        await Tap(cut, RingStart(cut, 1));

        Assert.Equal("25%", center);
        Assert.Equal(["mussel-ring mussel-dimmed", "mussel-ring", "mussel-ring"], classes);
        Assert.Equal("75%", cut.Find(".mussel-radial-center").TextContent);
        Assert.Equal([[Entries[2]], [Entries[2], Entries[1]], [Entries[2]]], lists);
    }

    [Fact]
    public void AnEntryThatIsNotThereYetDimsNoRing()
    {
        var cut = RenderRings([], static parameters => parameters.Add(static p => p.SelectedItem, new ChartEntry("D", 10)));

        Assert.Empty(cut.FindAll(".mussel-dimmed"));
    }

    [Fact]
    public void ALastRingWhoseValueDoesNotFitLeavesTheCenterEmpty()
    {
        ChartEntry[] entries = [new("A", 5), new("B", 1000000)];
        var layout = new RadialBarLayout();

        ChartCenterText? Center(double size, int[] selected)
        {
            layout.Update(size, size, new RadialBarLayoutOptions { CenterValueMode = ChartCenterValueMode.Selected, Selected = selected }, entries);
            return layout.Center;
        }

        var size = Enumerable.Range(10, 200).First(x => (Center(x, [0]) is not null) && (Center(x, [1]) is null));

        Assert.Null(Center(size, [0, 1]));
        Assert.NotNull(Center(size, [1, 0]));
    }

    [Fact]
    public void TheCenterSkipsASelectedRingWithoutAValue()
    {
        ChartEntry[] entries = [Entries[0], Entries[1], new("C", Double.NaN)];
        var cut = Render<MusselRadialBarView>(parameters => parameters
            .Add(static p => p.Items, entries)
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.MultiSelectEnabled, true)
            .Add(static p => p.SelectedItems, [entries[1], entries[2]]));

        Assert.Equal("25%", cut.Find(".mussel-radial-center").TextContent);
    }

    [Fact]
    public async Task ASelectedRingTakesTheCenterFromCenterText()
    {
        var cut = RenderRings([], static parameters => parameters.Add(static p => p.CenterText, "Goal"));
        var before = cut.Find(".mussel-radial-center").TextContent;

        await Tap(cut, RingStart(cut, 1));

        Assert.Equal("Goal", before);
        Assert.Equal("25%", cut.Find(".mussel-radial-center").TextContent);
    }

    [Fact]
    public async Task TheNoneCenterStaysEmptyWithASelection()
    {
        var cut = RenderRings([], static parameters => parameters.Add(static p => p.CenterValueMode, ChartCenterValueMode.None));

        await Tap(cut, RingStart(cut, 1));

        Assert.Equal(2, cut.FindAll("g.mussel-ring.mussel-dimmed").Count);
        Assert.Empty(cut.FindAll(".mussel-radial-center"));
    }

    [Fact]
    public async Task ATapTellsWhetherItSelectedARing()
    {
        var cut = RenderRings([]);

        Assert.Equal(
            [true, true, false, true, false],
            new[] { await Tap(cut, RingStart(cut, 0)), await Tap(cut, RingStart(cut, 1)), await Tap(cut, RingStart(cut, 1)), await Tap(cut, RingStart(cut, 0)), await Tap(cut, (-1, -1)) });
        cut.Render(static parameters => parameters.Add(static p => p.SelectionMode, ChartSelectionMode.None));
        Assert.Null(await Tap(cut, RingStart(cut, 0)));
    }

    [Fact]
    public void TheTotalCenterStaysWhenARingIsSelected()
    {
        var cut = RenderRings([], static parameters => parameters
            .Add(static p => p.CenterValueMode, ChartCenterValueMode.Total)
            .Add(static p => p.SelectedItem, Entries[1]));

        Assert.Equal("150", cut.Find(".mussel-radial-center").TextContent);
        Assert.Equal(2, cut.FindAll("g.mussel-ring.mussel-dimmed").Count);
    }

    private static Task<bool?> Tap(IRenderedComponent<MusselRadialBarView> cut, (double X, double Y) point) =>
        cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnTapAsync(point.X, point.Y));

    private static (double X, double Y) RingStart(IRenderedComponent<MusselRadialBarView> cut, int ring)
    {
        var path = cut.FindAll("g.mussel-ring")[ring].QuerySelector("path:not(.mussel-radial-track)")!.GetAttribute("d")!;
        var start = path[1..path.IndexOf('A', StringComparison.Ordinal)].Split(' ');
        return (Double.Parse(start[0], CultureInfo.InvariantCulture), Double.Parse(start[1], CultureInfo.InvariantCulture));
    }

    private IRenderedComponent<MusselRadialBarView> RenderRings(List<ChartEntry?> selected, Action<ComponentParameterCollectionBuilder<MusselRadialBarView>>? configure = null) =>
        Render<MusselRadialBarView>(parameters =>
        {
            parameters
                .Add(static p => p.Items, Entries)
                .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
                .Add(static p => p.SelectedItemChanged, selected.Add);
            configure?.Invoke(parameters);
        });
}
