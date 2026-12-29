namespace MusselChart;

using System.Text.Json;
using System.Text.RegularExpressions;

using AngleSharp.Dom;

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

using MusselChart.Internal;

public sealed partial class KeyboardTests : BunitContext
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly ChartEntry[] Entries = [new("A", 50), new("B", 0), new("C", 20)];

    private static readonly ChartEntry[] First = [new("A", 10), new("B", 20), new("C", 30), new("D", 40)];

    private static readonly ChartEntry[] Second = [new("B", 15), new("E", 25)];

    private static readonly HeatItem[] Cells = [new("Mon", "0", 1), new("Mon", "1", 2), new("Tue", "0", 3), new("Tue", "1", 4)];

    private static readonly StateItem[] States = [new("A", Start, "x"), new("A", Start.AddHours(1), "y"), new("B", Start, "z"), new("A", Start.AddHours(1), "w"), new("B", Start.AddHours(1), "x"), new("A", Start.AddHours(3), "x")];

    private object? selected;

    public KeyboardTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    public static TheoryData<string> Views => ["chart", "wide", "points", "table", "pie", "radial", "radar", "heatmap", "timeline", "rows", "columns"];

    [Theory]
    [MemberData(nameof(Views))]
    public void TheKeyboardAddsItsOwnAttributesAloneAndNothingWithoutIt(string view)
    {
        var plain = Plain(RenderView(view, null).Markup);
        var off = Plain(RenderView(view, false).Markup);
        var on = Plain(RenderView(view, true).Markup);

        Assert.DoesNotMatch(KeyAttributes(), plain);
        Assert.Equal(plain, off);
        Assert.Matches(KeyAttributes(), on);
        Assert.Equal(plain, KeyAttributes().Replace(on, string.Empty));
    }

    [Theory]
    [InlineData("chart", "svg", "series")]
    [InlineData("points", "svg", "series")]
    [InlineData("wide", ".mussel-wide", "series")]
    [InlineData("pie", ".mussel-view-plot", "")]
    [InlineData("radial", ".mussel-view-plot", "")]
    [InlineData("radar", ".mussel-view-plot", "series")]
    [InlineData("heatmap", ".mussel-view-plot", "")]
    [InlineData("timeline", ".mussel-view-plot", "")]
    public void TheDrawingIsOneStopOfTheTabKey(string view, string selector, string keys)
    {
        var cut = RenderView(view, true);

        var host = Assert.Single(cut.FindAll("[data-keys]"));
        Assert.True(host.Matches(selector));
        Assert.Equal((keys, "0"), (host.GetAttribute("data-keys"), host.GetAttribute("tabindex")));
        Assert.All(cut.FindAll("[tabindex]"), x => Assert.True(x.HasAttribute("data-keys") || x.HasAttribute("data-key-list") || (x.GetAttribute("tabindex") == "-1")));
    }

    [Theory]
    [InlineData(ChartSelectionMode.None, "")]
    [InlineData(ChartSelectionMode.Category, "")]
    [InlineData(ChartSelectionMode.Item, "series")]
    public void TheSeriesAreChosenOnlyWhereAnItemIsSelected(ChartSelectionMode mode, string keys)
    {
        var chart = RenderView("chart", true, mode);
        var radar = RenderView("radar", true, mode);

        Assert.Equal(keys, chart.Find("[data-keys]").GetAttribute("data-keys"));
        Assert.Equal(keys, radar.Find("[data-keys]").GetAttribute("data-keys"));
        Assert.Equal(mode == ChartSelectionMode.None ? [null, null] : ["0", "1"], chart.FindAll(".mussel-series").Select(static x => x.GetAttribute("data-series")));
    }

    [Theory]
    [InlineData("chart")]
    [InlineData("wide")]
    [InlineData("pie")]
    [InlineData("radial")]
    [InlineData("heatmap")]
    public void AViewWithoutATrackballIsNoStopOfItsOwn(string view)
    {
        var cut = RenderView(view, true, trackball: ChartTrackballMode.None);

        Assert.Empty(cut.FindAll("[data-keys], [data-at], [data-series], [tabindex=\"-1\"]"));
    }

    [Theory]
    [InlineData("chart", "list")]
    [InlineData("table", "table")]
    [InlineData("pie", "list")]
    public void ALegendIsAStopOnlyWhereItCanBeUsed(string view, string kind)
    {
        var used = RenderView(view, true);
        var idle = RenderView(view, true, ChartSelectionMode.None, toggle: false);

        var list = Assert.Single(used.FindAll("[data-key-list]"));
        Assert.Equal((kind, "0"), (list.GetAttribute("data-key-list"), list.GetAttribute("tabindex")));
        Assert.Empty(idle.FindAll("[data-key-list]"));
    }

    [Fact]
    public void ALegendThatIsOnlySortedIsAStop()
    {
        var cut = RenderView("table", true, toggle: false, sort: true);

        Assert.Equal("table", cut.Find("[data-key-list]").GetAttribute("data-key-list"));
    }

    [Theory]
    [InlineData("pie")]
    [InlineData("radial")]
    public async Task ThePlaceOfEveryItemIsInsideIt(string view)
    {
        var cut = RenderView(view, true);
        var places = cut.FindAll("[data-at]").Select(static x => x.GetAttribute("data-at")!).ToList();

        var picked = new List<string?>();
        foreach (var place in places)
        {
            var (x, y) = Point(place);
            await Tap(cut, x, y, null);
            picked.Add(Picked());
        }

        Assert.Equal(view == "pie" ? ["A50", "C20"] : ["A50", "B0", "C20"], picked);
    }

    [Fact]
    public async Task ThePlaceOfASliceMovesOutWithIt()
    {
        var cut = RenderView("pie", true);
        var before = cut.FindAll("[data-at]").Select(static x => Point(x.GetAttribute("data-at")!)).ToList();

        await Tap(cut, before[0].X, before[0].Y, null);

        var after = cut.FindAll("[data-at]").Select(static x => Point(x.GetAttribute("data-at")!)).ToList();
        Assert.Equal(6, Math.Sqrt(Math.Pow(after[0].X - before[0].X, 2) + Math.Pow(after[0].Y - before[0].Y, 2)), 1);
        Assert.Equal(before[1], after[1]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(37)]
    [InlineData(100)]
    [InlineData(163)]
    [InlineData(250)]
    [InlineData(311)]
    public async Task ThePlaceOfARingStaysOnAPartOfACircleWhateverItsValueIs(double start)
    {
        var picked = new List<string?>();
        var cut = Render<MusselRadialBarView>(parameters => parameters
            .Add(static p => p.Items, [new("A", 0), new("B", 50), new("C", 300)])
            .Add(static p => p.StartAngle, start)
            .Add(static p => p.OverflowMode, ChartOverflowMode.Wrap)
            .Add(static p => p.SweepAngle, 220)
            .Add(static p => p.KeyboardEnabled, true)
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItemChanged, x => picked.Add(x?.Label)));

        foreach (var (x, y) in cut.FindAll("[data-at]").Select(static x => Point(x.GetAttribute("data-at")!)).ToList())
        {
            await Tap(cut, x, y, null);
        }

        Assert.Equal(["A", "B", "C"], picked);
    }

    [Fact]
    public async Task ASeriesThatIsNamedIsSelectedThoughAnotherOneIsNearer()
    {
        var cut = RenderView("chart", true);
        var (x, y) = LinePoint(cut, 0, 1);

        await Tap(cut, x, y, 1);
        var named = Picked();
        await Tap(cut, x, y, 0);
        var other = Picked();
        await Tap(cut, x, y, 9);

        Assert.Equal(("11", "1"), (named, other));
        Assert.Null(Picked());
    }

    [Fact]
    public async Task APointWithoutAValueIsNotSelected()
    {
        var picked = new List<object?>();
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.KeyboardEnabled, true)
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItemChanged, picked.Add)
            .AddChildContent<LineSeries<Sample>>(static series => Line(series, 0))
            .AddChildContent<LineSeries<Sample>>(static series => series.Add(static p => p.Items, [new(Start, 5), new(Start.AddMinutes(1), Double.NaN), new(Start.AddMinutes(3), 6)]).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value)));
        var (x, y) = LinePoint(cut, 0, 1);

        await Tap(cut, x, y, 1);

        Assert.Empty(picked);
    }

    [Fact]
    public async Task APointThatIsNamedIsLookedForInItsOwnSeries()
    {
        var cut = RenderView("points", true);
        var marker = cut.FindAll(".mussel-series")[0].QuerySelectorAll(".mussel-markers > *")[1];
        var (x, y) = Map(cut.Find(".mussel-plot"), Number(marker, "data-x"), Number(marker, "data-y"));

        await Tap(cut, x, y, 1);
        var other = Picked();
        await Tap(cut, x, y, 0);

        Assert.Null(other);
        Assert.Equal("1", Picked());
    }

    [Fact]
    public async Task ARowOfARadarIsCountedAmongTheSeriesThatHaveTheAxis()
    {
        var cut = RenderView("radar", true);
        var tips = cut.FindAll(".mussel-radar-areas path");
        var lines = tips.Select(static x => AxisEnd(x.GetAttribute("data-tip")!)).ToList();

        (int Axis, int Row)[] places = [(1, 0), (1, 1), (2, 0), (4, 0)];
        var picked = new List<string?>();
        foreach (var (axis, row) in places)
        {
            await Tap(cut, lines[axis].X, lines[axis].Y, row);
            picked.Add(Picked());
        }

        Assert.Equal(["B20", "B15", "C30", "E25"], picked);
    }

    [Fact]
    public async Task ABandIsSelectedByItsPlaceAmongTheDrawnOnes()
    {
        var cut = RenderView("timeline", true);
        var bands = cut.FindAll(".mussel-timeline-bands > rect").Select(static x => x.GetAttribute("data-tip")!).ToList();

        var states = new List<bool>();
        for (var i = 0; i < bands.Count; i++)
        {
            await Tap(cut, -1, -1, i);
            states.Add(ChartViewReader.Read(bands[i])!.Values.Contains(Picked()));
        }

        await Tap(cut, -1, -1, bands.Count);

        Assert.True(bands.Count > 3);
        Assert.All(states, Assert.True);
        Assert.Null(Picked());
    }

    [Fact]
    public void AGaugeTakesTheKeysOnceAndOnlyWhereItIsSelected()
    {
        var runtime = new LateRuntime();
        runtime.Import.SetResult(runtime.Module);
        Services.AddSingleton<IJSRuntime>(runtime);

        var cut = Render<MusselBarGaugeView>(static parameters => parameters.Add(static p => p.Items, Entries).Add(static p => p.KeyboardEnabled, true));
        var idle = (cut.FindAll("[tabindex]").Count, runtime.Module.Calls.Count);
        cut.Render(static parameters => parameters.Add(static p => p.SelectionMode, ChartSelectionMode.Item));
        cut.Render(static parameters => parameters.Add(static p => p.Orientation, ChartOrientation.Vertical));

        Assert.Equal((0, 0), idle);
        Assert.Equal(["attachKeys"], runtime.Module.Calls);
        Assert.True(runtime.Module.Released);
        Assert.Equal("columns", cut.Find("[data-key-list]").GetAttribute("data-key-list"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheTabIndexOfTheAppStaysOnAGauge(bool keyboard)
    {
        var cut = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, Entries)
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(p => p.KeyboardEnabled, keyboard)
            .AddUnmatched("tabindex", "-1"));

        Assert.Equal("-1", cut.Find(".mussel-gauge").GetAttribute("tabindex"));
    }

    [Fact]
    public async Task AGaugeThatIsGoneBeforeItsScriptArrivesReleasesIt()
    {
        var runtime = new LateRuntime();
        Services.AddSingleton<IJSRuntime>(runtime);
        var cut = Render<MusselBarGaugeView>(static parameters => parameters.Add(static p => p.Items, Entries).Add(static p => p.KeyboardEnabled, true).Add(static p => p.SelectionMode, ChartSelectionMode.Item));

        await cut.InvokeAsync(cut.Instance.Dispose);
        await cut.InvokeAsync(() => runtime.Import.SetResult(runtime.Module));

        await cut.WaitForAssertionAsync(() => Assert.True(runtime.Module.Released));
        Assert.Empty(runtime.Module.Calls);
    }

    private static Task<bool?> Tap(IRenderedComponent<IComponent> cut, double x, double y, int? series) =>
        cut.InvokeAsync(() => new ChartScriptBridge((ChartViewBase)cut.Instance).OnTapAsync(x, y, series));

    private static (double X, double Y) Point(string text)
    {
        var parts = text.Split(' ');
        return (Double.Parse(parts[0], CultureInfo.InvariantCulture), Double.Parse(parts[1], CultureInfo.InvariantCulture));
    }

    private static (double X, double Y) LinePoint(IRenderedComponent<IComponent> cut, int series, int index)
    {
        var group = cut.FindAll(".mussel-series")[series];
        var text = group.QuerySelector(".mussel-stroke path")!.GetAttribute("d")!.TrimStart('M').Split(' ')[index].Split(',');
        return Map(group.Closest(".mussel-plot")!, Double.Parse(text[0], CultureInfo.InvariantCulture), Double.Parse(text[1], CultureInfo.InvariantCulture));
    }

    private static (double X, double Y) Map(IElement plot, double x, double y)
    {
        var values = plot.GetAttribute("transform")!["matrix(".Length..^1].Split(' ').Select(static x => Double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        return ((values[0] * x) + (values[2] * y) + values[4], (values[1] * x) + (values[3] * y) + values[5]);
    }

    private static (double X, double Y) AxisEnd(string tip)
    {
        using var document = JsonDocument.Parse(tip);
        var line = document.RootElement.GetProperty("l");
        return (line[2].GetDouble(), line[3].GetDouble());
    }

    private static void Line(ComponentParameterCollectionBuilder<LineSeries<Sample>> series, double offset) =>
        series.Add(static p => p.Items, Samples(offset)).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value);

    private static void Points(ComponentParameterCollectionBuilder<ScatterSeries<Sample>> series, double offset) =>
        series.Add(static p => p.Items, Samples(offset)).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value);

    private static Sample[] Samples(double offset) => [.. Enumerable.Range(0, 4).Select(i => new Sample(Start.AddMinutes(i), offset + i))];

    private static double Number(IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);

    private static string Plain(string markup) => Identifiers().Replace(markup, string.Empty);

    private string? Picked() => selected switch
    {
        Sample sample => sample.Value.ToString(CultureInfo.InvariantCulture),
        ChartEntry entry => $"{entry.Label}{entry.Value}",
        StateItem item => (string?)item.State,
        _ => null
    };

    private IRenderedComponent<IComponent> RenderView(string view, bool? keyboard, ChartSelectionMode mode = ChartSelectionMode.Item, ChartTrackballMode trackball = ChartTrackballMode.Hover, bool toggle = true, bool sort = false)
    {
        selected = null;
        return view switch
        {
            "chart" or "table" => Render<MusselChartView>(parameters => Chart(parameters)
                .AddChildContent<LineSeries<Sample>>(static series => Line(series, 0))
                .AddChildContent<LineSeries<Sample>>(static series => Line(series, 10))),
            "points" => Render<MusselChartView>(parameters => Chart(parameters)
                .AddChildContent<ScatterSeries<Sample>>(static series => Points(series, 0))
                .AddChildContent<ScatterSeries<Sample>>(static series => Points(series, 10))),
            "wide" => Render<MusselChartView>(parameters => Chart(parameters)
                .AddChildContent<CategoryAxis>(static axis => axis.Add(static p => p.CategoryWidth, 400))
                .AddChildContent<BarSeries<ChartEntry>>(static series => series.Add(static p => p.Items, First).Add(static p => p.Category, static x => x.Label).Add(static p => p.Y, static x => x.Value))),
            "pie" => Render<MusselPieChartView>(parameters => Common(parameters)
                .Add(static p => p.Items, Entries).Add(static p => p.SelectionMode, mode).Add(static p => p.SelectedItemChanged, x => selected = x).Add(static p => p.LegendToggleEnabled, toggle)),
            "radial" => Render<MusselRadialBarView>(parameters => Common(parameters)
                .Add(static p => p.Items, Entries).Add(static p => p.SelectionMode, mode).Add(static p => p.SelectedItemChanged, x => selected = x)),
            "radar" => Render<MusselRadarChartView>(parameters => Common(parameters)
                .Add(static p => p.SelectionMode, mode).Add(static p => p.SelectedItemChanged, x => selected = x)
                .AddChildContent<RadarSeries<ChartEntry>>(static series => series.Add(static p => p.Items, First))
                .AddChildContent<RadarSeries<ChartEntry>>(static series => series.Add(static p => p.Items, Second))),
            "heatmap" => Render<MusselHeatmapView<HeatItem>>(parameters => Common(parameters)
                .Add(static p => p.Items, Cells).Add(static p => p.Row, static x => x.Row).Add(static p => p.Column, static x => x.Column).Add(static p => p.Value, static x => x.Value)
                .Add(static p => p.SelectionMode, mode).Add(static p => p.SelectedItemChanged, x => selected = x)),
            "timeline" => Render<MusselStateTimelineView<StateItem>>(parameters => Common(parameters)
                .Add(static p => p.Items, States).Add(static p => p.Row, static x => x.Row).Add(static p => p.Start, static x => x.Start).Add(static p => p.State, static x => x.State)
                .Add(static p => p.TimeZone, TimeZoneInfo.Utc).Add(static p => p.SelectionMode, mode).Add(static p => p.SelectedItemChanged, x => selected = x)),
            _ => Render<MusselBarGaugeView>(parameters =>
            {
                parameters.Add(static p => p.Items, Entries).Add(static p => p.SelectionMode, mode).Add(static p => p.Orientation, view == "columns" ? ChartOrientation.Vertical : ChartOrientation.Horizontal);
                if (keyboard is { } value)
                {
                    parameters.Add(static p => p.KeyboardEnabled, value);
                }
            })
        };

        ComponentParameterCollectionBuilder<MusselChartView> Chart(ComponentParameterCollectionBuilder<MusselChartView> parameters) => Common(parameters)
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.SelectionMode, mode)
            .Add(static p => p.SelectedItemChanged, x => selected = x)
            .Add(static p => p.LegendVisible, true)
            .Add(static p => p.LegendMode, view == "table" ? ChartLegendMode.Table : ChartLegendMode.List)
            .Add(static p => p.LegendToggleEnabled, toggle)
            .Add(static p => p.LegendSortEnabled, sort);

        ComponentParameterCollectionBuilder<TView> Common<TView>(ComponentParameterCollectionBuilder<TView> parameters)
            where TView : ChartViewBase
        {
            parameters.Add(static p => p.TrackballMode, trackball);
            return keyboard is { } value ? parameters.Add(static p => p.KeyboardEnabled, value) : parameters;
        }
    }

    [GeneratedRegex("(?: (?:data-keys|data-key-list|data-series|data-at|tabindex)(?:=\"[^\"]*\")?)")]
    private static partial Regex KeyAttributes();

    [GeneratedRegex("(?<=mussel-[a-z-]*)[0-9a-f]{6,}|blazor:[a-zA-Z:]+=\"[^\"]*\"")]
    private static partial Regex Identifiers();
}
