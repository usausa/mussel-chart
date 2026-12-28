namespace MusselChart;

using System.Reflection;

using AngleSharp.Dom;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

public sealed class MusselBarGaugeSelectionTests : BunitContext
{
    private static readonly ChartEntry[] Entries = [new("A", 40), new("B", 30), new("C", 20)];

    public MusselBarGaugeSelectionTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(ChartOrientation.Horizontal, ChartSelectionMode.Item)]
    [InlineData(ChartOrientation.Vertical, ChartSelectionMode.Category)]
    public async Task ClickingARowSelectsItsEntryAndDimsTheOthers(ChartOrientation orientation, ChartSelectionMode mode)
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderEntries(Entries, selected, parameters => parameters.Add(static p => p.Orientation, orientation), mode);

        await Tap(cut, 1);

        Assert.Equal([Entries[1]], selected);
        Assert.Equal("B", Shown(cut));
    }

    [Theory]
    [InlineData(".mussel-gauge-label")]
    [InlineData(".mussel-gauge-bar")]
    [InlineData(".mussel-gauge-value text")]
    public async Task EveryPartOfARowSelectsIt(string part)
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderEntries(Entries, selected);

        await cut.FindAll(part)[2].ClickAsync(new MouseEventArgs());

        Assert.Equal([Entries[2]], selected);
    }

    [Fact]
    public async Task ClickingTheSelectedRowAgainOrBetweenTheRowsClearsIt()
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderEntries(Entries, selected);

        await Tap(cut, 0);
        await Tap(cut, 0);
        var again = Shown(cut);
        await Tap(cut, 2);
        await Root(cut).ClickAsync(new MouseEventArgs());
        await Root(cut).ClickAsync(new MouseEventArgs());

        Assert.Equal([Entries[0], null, Entries[2], null], selected);
        Assert.Equal(string.Empty, again);
        Assert.Equal(string.Empty, Shown(cut));
    }

    [Fact]
    public async Task SeveralRowsAreSelectedInTheOrderOfTheClicks()
    {
        var lists = new List<IReadOnlyList<ChartEntry>>();
        var cut = RenderEntries(Entries, [], parameters => parameters.Add(static p => p.MultiSelectEnabled, true).Add(static p => p.SelectedItemsChanged, lists.Add));

        await Tap(cut, 2);
        await Tap(cut, 0);
        var both = Shown(cut);
        await Tap(cut, 2);

        Assert.Equal([[Entries[2]], [Entries[2], Entries[0]], [Entries[0]]], lists);
        Assert.Equal("AC", both);
        Assert.Equal("A", Shown(cut));
    }

    [Theory]
    [InlineData(4.9, 0, true)]
    [InlineData(3, 4, false)]
    [InlineData(0, -5, false)]
    [InlineData(-3, 3, true)]
    public async Task ADragIsNotAClick(double x, double y, bool picked)
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderEntries(Entries, selected);

        await Drag(Row(cut, 1), x, y);
        var row = Shown(cut);
        await Tap(cut, 0);
        await Drag(Root(cut), x, y);

        Assert.Equal(picked ? "B" : string.Empty, row);
        Assert.Equal(picked ? string.Empty : "A", Shown(cut));
        Assert.Equal(picked ? [Entries[1], Entries[0], null] : [Entries[0]], selected);
    }

    [Fact]
    public async Task AClickWithoutAPressAfterADragCounts()
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderEntries(Entries, selected);

        await Drag(Row(cut, 1), 50, 0);
        await Tap(cut, 1);

        Assert.Equal([Entries[1]], selected);
    }

    [Fact]
    public async Task ADragInARowIsNotATapWhenTheAppListensToThePressOfTheView()
    {
        var pressed = 0;
        var selected = new List<ChartEntry?>();
        var cut = RenderEntries(Entries, selected, parameters => parameters.AddUnmatched("onpointerdown", EventCallback.Factory.Create<PointerEventArgs>(this, () => pressed++)));

        await Drag(Row(cut, 1), 50, 0);
        await Drag(Row(cut, 2), 1, 0);

        Assert.Equal([Entries[2]], selected);
        Assert.Equal(2, pressed);
    }

    [Fact]
    public async Task PressingDrawsNothing()
    {
        var cut = RenderEntries(Entries, []);
        var renders = cut.RenderCount;

        await Row(cut, 1).PointerDownAsync(new PointerEventArgs { ClientX = 1 });

        Assert.Equal(renders, cut.RenderCount);
    }

    [Fact]
    public void WithoutASelectionModeNothingIsListenedTo()
    {
        var cut = RenderEntries(Entries, [], static parameters => parameters.Add(static p => p.SelectedItem, Entries[1]), ChartSelectionMode.None);

        Assert.Equal(string.Empty, Shown(cut));
        Assert.DoesNotContain("blazor:on", cut.Markup, StringComparison.OrdinalIgnoreCase);
        Assert.Throws<MissingEventHandlerException>(() => Row(cut, 1).Click());
    }

    [Fact]
    public async Task TurningTheSelectionOffClearsIt()
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderEntries(Entries, selected);
        await Tap(cut, 1);

        cut.Render(static parameters => parameters.Add(static p => p.SelectionMode, ChartSelectionMode.None));

        Assert.Equal([Entries[1], null], selected);
        Assert.Equal(string.Empty, Shown(cut));
        Assert.Throws<MissingEventHandlerException>(() => Row(cut, 1).Click());
    }

    [Fact]
    public async Task AClickThatArrivesAfterItsRowOrTheSelectionIsGoneIsIgnored()
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderEntries(Entries, selected);
        var taps = (IReadOnlyList<EventCallback<MouseEventArgs>>)typeof(MusselBarGaugeView).GetField("taps", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(cut.Instance)!;

        cut.Render(static parameters => parameters.Add(static p => p.Items, Entries[..2]));
        await cut.InvokeAsync(() => taps[2].InvokeAsync(new MouseEventArgs()));
        cut.Render(static parameters => parameters.Add(static p => p.SelectionMode, ChartSelectionMode.None));
        await cut.InvokeAsync(() => taps[0].InvokeAsync(new MouseEventArgs()));

        Assert.Empty(selected);
        Assert.Equal(string.Empty, Shown(cut));
    }

    [Fact]
    public void TheEntriesFromTheParentAreShownAndAnUnknownOneDimsNothing()
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderEntries(Entries, selected, static parameters => parameters.Add(static p => p.MultiSelectEnabled, true).Add(static p => p.SelectedItems, [Entries[2], Entries[1]]));

        var several = Shown(cut);
        cut.Render(static parameters => parameters.Add(static p => p.SelectedItems, [new ChartEntry("X", 1)]));

        Assert.Equal("BC", several);
        Assert.Equal(string.Empty, Shown(cut));
    }

    [Fact]
    public async Task TheSelectionFollowsItsEntryAndGoesWithIt()
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderEntries(Entries, selected);
        await Tap(cut, 0);

        cut.Render(static parameters => parameters.Add(static p => p.Items, [Entries[1], Entries[0], Entries[2]]));
        var moved = Shown(cut);
        cut.Render(static parameters => parameters.Add(static p => p.Items, [Entries[1], Entries[2]]));

        Assert.Equal("A", moved);
        Assert.Equal([Entries[0], null], selected);
        Assert.Equal(string.Empty, Shown(cut));
    }

    [Fact]
    public async Task AClickRightAfterAPushPicksFromWhatIsDrawn()
    {
        var buffer = new ChartRingBuffer<ChartEntry>(3);
        foreach (var entry in Entries)
        {
            buffer.Push(entry);
        }

        var selected = new List<ChartEntry?>();
        var cut = RenderEntries(buffer, selected);
        var row = Row(cut, 1);

        await cut.InvokeAsync(() =>
        {
            buffer.Push(new ChartEntry("D", 10));
            return row.ClickAsync(new MouseEventArgs());
        });

        Assert.Equal([Entries[1]], selected);
        Assert.Equal("B", Shown(cut));
    }

    [Fact]
    public async Task ARowAddedLaterIsClickableToo()
    {
        var selected = new List<ChartEntry?>();
        var cut = RenderEntries(Entries[..1], selected);
        cut.Render(static parameters => parameters.Add(static p => p.Items, Entries));

        await Tap(cut, 2);

        Assert.Equal([Entries[2]], selected);
    }

    [Fact]
    public async Task TheClickOfTheAppIsKept()
    {
        var clicks = 0;
        var selected = new List<ChartEntry?>();
        var cut = RenderEntries(Entries, selected, parameters => parameters.AddUnmatched("onclick", EventCallback.Factory.Create<MouseEventArgs>(this, () => clicks++)));

        await Tap(cut, 1);
        await Root(cut).ClickAsync(new MouseEventArgs());

        Assert.Equal(2, clicks);
        Assert.Equal([Entries[1]], selected);
    }

    [Fact]
    public async Task TheItemAndTheListAreBoundLikeTheOtherViews()
    {
        var item = Entries[2];
        IReadOnlyList<ChartEntry> list = [Entries[2]];
        var cut = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, Entries)
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Bind(static p => p.SelectedItem, item, x => item = x)
            .Bind(static p => p.SelectedItems, list, x => list = x));
        var before = Shown(cut);

        await Tap(cut, 0);
        cut.Render(parameters => parameters.Add(static p => p.SelectedItem, item).Add(static p => p.SelectedItems, list));

        Assert.Equal("C", before);
        Assert.Equal(Entries[0], item);
        Assert.Equal([Entries[0]], list);
        Assert.Equal("A", Shown(cut));
    }

    [Fact]
    public async Task ABoundItemTheAppRefusesIsNotShown()
    {
        var cut = Render<MusselBarGaugeView>(static parameters => parameters
            .Add(static p => p.Items, Entries)
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Bind(static p => p.SelectedItem, null, static _ => { }));

        await Tap(cut, 0);
        cut.Render(static parameters => parameters.Add(static p => p.SelectedItem, null));

        Assert.Equal(string.Empty, Shown(cut));
    }

    private static IElement Root(IRenderedComponent<MusselBarGaugeView> cut) => cut.Find(".mussel-gauge");

    private static IElement Row(IRenderedComponent<MusselBarGaugeView> cut, int index) => cut.FindAll(".mussel-gauge-row")[index];

    private static Task Tap(IRenderedComponent<MusselBarGaugeView> cut, int index) => Row(cut, index).ClickAsync(new MouseEventArgs());

    private static async Task Drag(IElement element, double x, double y)
    {
        await element.PointerDownAsync(new PointerEventArgs { ClientX = 100, ClientY = 50 }).ConfigureAwait(true);
        await element.ClickAsync(new MouseEventArgs { ClientX = 100 + x, ClientY = 50 + y }).ConfigureAwait(true);
    }

    private static string Shown(IRenderedComponent<MusselBarGaugeView> cut)
    {
        var rows = cut.FindAll(".mussel-gauge-row");
        var lit = rows.Where(static x => !x.ClassList.Contains("mussel-dimmed")).Select(static x => x.QuerySelector(".mussel-gauge-label")!.TextContent).ToList();
        return lit.Count == rows.Count ? string.Empty : lit.Count == 0 ? "-" : String.Concat(lit);
    }

    private IRenderedComponent<MusselBarGaugeView> RenderEntries(IReadOnlyList<ChartEntry> entries, List<ChartEntry?> selected, Action<ComponentParameterCollectionBuilder<MusselBarGaugeView>>? configure = null, ChartSelectionMode mode = ChartSelectionMode.Item) =>
        Render<MusselBarGaugeView>(parameters =>
        {
            parameters
                .Add(static p => p.Items, entries)
                .Add(static p => p.SelectionMode, mode)
                .Add(static p => p.SelectedItemChanged, selected.Add);
            configure?.Invoke(parameters);
        });
}
