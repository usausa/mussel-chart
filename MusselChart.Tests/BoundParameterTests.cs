namespace MusselChart;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

using MusselChart.Internal;

public sealed class BoundParameterTests : BunitContext
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly ChartEntry[] Entries = [new("A", 50), new("B", 30), new("C", 20)];

    private static readonly ChartEntry[] First = [new("A", 10), new("B", 20), new("C", 30), new("D", 40)];

    private static readonly ChartEntry[] Second = [new("B", 15), new("E", 25)];

    private static readonly HeatItem[] Cells = [new("Mon", "0", 1), new("Mon", "1", 2), new("Tue", "0", 3), new("Tue", "1", 4)];

    public BoundParameterTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ATappedPointShowsTheSelectionTheAppAnswers(bool taken)
    {
        var view = Bind<MusselChartView>(
            [Pair<IReadOnlyList<ChartSelection>>(nameof(MusselChartView.SelectedItems), Array.Empty<ChartSelection>(), x => taken ? x : Array.Empty<ChartSelection>()), Pair<object?>(nameof(MusselChartView.SelectedItem), null, x => taken ? x : null)],
            [(nameof(MusselChartView.TimeZone), TimeZoneInfo.Utc), (nameof(MusselChartView.SelectionMode), ChartSelectionMode.Item)],
            static parameters => parameters
                .AddChildContent<LineSeries<Sample>>(static series => Line(series, Samples(0), "First"))
                .AddChildContent<LineSeries<Sample>>(static series => Line(series, Samples(10), "Second")));

        await Tap(view, LinePoint(view, 1, 2));

        Assert.Equal(taken, view.FindAll(".mussel-dimmed").Count > 0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AClickedSortShowsTheSortTheAppAnswers(bool taken)
    {
        var view = Bind<MusselChartView>(
            [Pair<ChartLegendSortKey>(nameof(MusselChartView.LegendSortBy), ChartLegendSortKey.Name, x => taken ? x : ChartLegendSortKey.Name), Pair<ChartSortMode>(nameof(MusselChartView.LegendSortMode), ChartSortMode.None, x => taken ? x : ChartSortMode.None)],
            [(nameof(MusselChartView.TimeZone), TimeZoneInfo.Utc), (nameof(MusselChartView.Culture), CultureInfo.InvariantCulture), (nameof(MusselChartView.LegendVisible), true), (nameof(MusselChartView.LegendMode), ChartLegendMode.Table), (nameof(MusselChartView.LegendValues), ChartLegendValues.Max | ChartLegendValues.Mean), (nameof(MusselChartView.LegendSortEnabled), true)],
            static parameters => parameters
                .AddChildContent<LineSeries<Sample>>(static series => Line(series, [new(Start, 0), new(Start.AddSeconds(1), 60)], "A"))
                .AddChildContent<LineSeries<Sample>>(static series => Line(series, [new(Start, 100), new(Start.AddSeconds(1), 0)], "B"))
                .AddChildContent<LineSeries<Sample>>(static series => Line(series, [new(Start, 40), new(Start.AddSeconds(1), 40)], "C")));
        string[] expected = taken ? ["B", "A", "C"] : ["A", "B", "C"];

        view.FindAll("th").Single(static x => x.TextContent.Trim() == "Max").Click();

        Assert.Equal(expected, view.FindAll("tbody tr").Select(static x => x.QuerySelector("td")!.TextContent.Trim()));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ATappedVertexShowsTheSelectionTheAppAnswers(bool taken)
    {
        var view = Bind<MusselRadarChartView>(
            [Pair<IReadOnlyList<RadarSelection>>(nameof(MusselRadarChartView.SelectedItems), Array.Empty<RadarSelection>(), x => taken ? x : Array.Empty<RadarSelection>()), Pair<object?>(nameof(MusselRadarChartView.SelectedItem), null, x => taken ? x : null)],
            [(nameof(MusselRadarChartView.Height), 300d), (nameof(MusselRadarChartView.SelectionMode), ChartSelectionMode.Item)],
            static parameters => parameters
                .AddChildContent<RadarSeries<ChartEntry>>(static series => series.Add(static p => p.Items, First).Add(static p => p.Title, "First"))
                .AddChildContent<RadarSeries<ChartEntry>>(static series => series.Add(static p => p.Items, Second).Add(static p => p.Title, "Second")));
        var vertex = view.FindAll("polygon")[0].GetAttribute("points")!.Split(' ')[1].Split(',');

        await Tap(view, (Number(vertex[0]) + 3, Number(vertex[1]) + 3));

        Assert.Equal(taken, view.FindAll(".mussel-dimmed").Count > 0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ATappedSliceShowsTheSelectionTheAppAnswers(bool taken)
    {
        var view = Bind<MusselPieChartView>(
            [Pair<ChartEntry?>(nameof(MusselPieChartView.SelectedItem), null, x => taken ? x : null)],
            [(nameof(MusselPieChartView.Items), Entries), (nameof(MusselPieChartView.LabelsMode), ChartPieLabelsMode.Inside), (nameof(MusselPieChartView.SelectionMode), ChartSelectionMode.Item)]);

        await Tap(view, Label(view, 1));

        Assert.Equal(taken, view.FindAll(".mussel-dimmed").Count > 0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ATappedRingShowsTheSelectionTheAppAnswers(bool taken)
    {
        var view = Bind<MusselRadialBarView>(
            [Pair<ChartEntry?>(nameof(MusselRadialBarView.SelectedItem), null, x => taken ? x : null)],
            [(nameof(MusselRadialBarView.Items), Entries), (nameof(MusselRadialBarView.SelectionMode), ChartSelectionMode.Item)]);
        var path = view.FindAll("g.mussel-ring")[1].QuerySelector("path:not(.mussel-radial-track)")!.GetAttribute("d")!;
        var start = path[1..path.IndexOf('A', StringComparison.Ordinal)].Split(' ');

        await Tap(view, (Number(start[0]), Number(start[1])));

        Assert.Equal(taken, view.FindAll(".mussel-dimmed").Count > 0);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ATappedCellShowsTheSelectionTheAppAnswers(bool taken)
    {
        var view = Bind<MusselHeatmapView<HeatItem>>(
            [Pair<HeatItem?>(nameof(MusselHeatmapView<>.SelectedItem), null, x => taken ? x : null)],
            [
                (nameof(MusselHeatmapView<>.Items), Cells),
                (nameof(MusselHeatmapView<>.Row), (Func<HeatItem, string?>)(static x => x.Row)),
                (nameof(MusselHeatmapView<>.Column), (Func<HeatItem, string?>)(static x => x.Column)),
                (nameof(MusselHeatmapView<>.Value), (Func<HeatItem, double>)(static x => x.Value)),
                (nameof(MusselHeatmapView<>.SelectionMode), ChartSelectionMode.Item)
            ]);
        var cell = view.FindAll(".mussel-heat-cells rect:not(.mussel-heat-empty)")[1];

        await Tap(view, (Number(cell.GetAttribute("x")) + (Number(cell.GetAttribute("width")) / 2), Number(cell.GetAttribute("y")) + (Number(cell.GetAttribute("height")) / 2)));

        Assert.Equal(taken, view.FindAll(".mussel-heat-selection rect").Count > 0);
    }

    [Fact]
    public async Task AnAppThatOnlyPassesOrOnlyListensToTheSelectionKeepsTheTappedSlice()
    {
        var passed = Render<MusselPieChartView>(static parameters => Pie(parameters).Add(static p => p.SelectedItem, null));
        var listened = Render<MusselPieChartView>(static parameters => Pie(parameters).Add(static p => p.SelectedItemChanged, static _ => { }));

        await Tap(passed, Label(passed, 1));
        await Tap(listened, Label(listened, 1));
        passed.Render(static parameters => parameters.Add(static p => p.SelectedItem, null));
        listened.Render(static parameters => parameters.Add(static p => p.SelectionMode, ChartSelectionMode.Item));

        Assert.NotEmpty(passed.FindAll(".mussel-dimmed"));
        Assert.NotEmpty(listened.FindAll(".mussel-dimmed"));
    }

    private IRenderedComponent<TView> Bind<TView>(IReadOnlyList<BoundPair> pairs, IReadOnlyList<(string Name, object? Value)> others, Action<ComponentParameterCollectionBuilder<BoundHost>>? content = null)
        where TView : IComponent =>
        Render<BoundHost>(parameters =>
        {
            parameters
                .Add(static p => p.View, typeof(TView))
                .Add(static p => p.Pairs, pairs)
                .Add(static p => p.Others, others);
            content?.Invoke(parameters);
        }).FindComponent<TView>();

    private static BoundPair Pair<T>(string name, object? value, Func<T, object?> answer) =>
        new(name, value, (receiver, store) => EventCallback.Factory.Create<T>(receiver, x => store(answer(x))));

    private static Task<bool?> Tap<TView>(IRenderedComponent<TView> view, (double X, double Y) point)
        where TView : ChartViewBase =>
        view.InvokeAsync(() => new ChartScriptBridge(view.Instance).OnTapAsync(point.X, point.Y));

    private static Sample[] Samples(double offset) =>
        [.. Enumerable.Range(0, 5).Select(i => new Sample(Start.AddMinutes(i), offset + i))];

    private static void Line(ComponentParameterCollectionBuilder<LineSeries<Sample>> series, Sample[] items, string title) =>
        series
            .Add(static p => p.Items, items)
            .Add(static p => p.X, static x => x.Time)
            .Add(static p => p.Y, static x => x.Value)
            .Add(static p => p.Title, title);

    private static ComponentParameterCollectionBuilder<MusselPieChartView> Pie(ComponentParameterCollectionBuilder<MusselPieChartView> parameters) =>
        parameters
            .Add(static p => p.Items, Entries)
            .Add(static p => p.LabelsMode, ChartPieLabelsMode.Inside)
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item);

    private static (double X, double Y) LinePoint(IRenderedComponent<MusselChartView> view, int series, int index)
    {
        var group = view.FindAll(".mussel-plot .mussel-series")[series];
        var points = new List<(double X, double Y)>();
        foreach (var path in group.QuerySelectorAll(".mussel-stroke path"))
        {
            foreach (var text in (path.GetAttribute("d") ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var pair = text.TrimStart('M').Split(',');
                var point = (Number(pair[0]), Number(pair[1]));
                if ((points.Count == 0) || !points[^1].Equals(point))
                {
                    points.Add(point);
                }
            }
        }

        var matrix = group.Closest(".mussel-plot")!.GetAttribute("transform")!["matrix(".Length..^1].Split(' ').Select(Number).ToArray();
        var (x, y) = points[index];
        return ((matrix[0] * x) + (matrix[2] * y) + matrix[4], (matrix[1] * x) + (matrix[3] * y) + matrix[5]);
    }

    private static (double X, double Y) Label(IRenderedComponent<MusselPieChartView> view, int index)
    {
        var label = view.FindAll("text.mussel-pie-label")[index];
        var (dx, dy) = label.GetAttribute("style") is { } style ? Shift(style) : (0, 0);
        return (Number(label.GetAttribute("x")) + dx, Number(label.GetAttribute("y")) + dy);
    }

    private static (double X, double Y) Shift(string style)
    {
        var parts = style["translate:".Length..].Replace("px", string.Empty, StringComparison.Ordinal).Split(' ');
        return (Number(parts[0]), Number(parts[1]));
    }

    private static double Number(string? value) => Double.Parse(value!, CultureInfo.InvariantCulture);

    public sealed record BoundPair(string Name, object? Value, Func<object, Action<object?>, object> Callback);

    public sealed class BoundHost : ComponentBase
    {
        private readonly Dictionary<string, object?> values = new(StringComparer.Ordinal);

        [Parameter]
        public Type View { get; set; } = typeof(MusselChartView);

        [Parameter]
        public IReadOnlyList<BoundPair> Pairs { get; set; } = [];

        [Parameter]
        public IReadOnlyList<(string Name, object? Value)> Others { get; set; } = [];

        [Parameter]
        public RenderFragment? ChildContent { get; set; }

        protected override void OnInitialized()
        {
            foreach (var pair in Pairs)
            {
                values[pair.Name] = pair.Value;
            }
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent(0, View);
            foreach (var pair in Pairs)
            {
                builder.AddComponentParameter(1, pair.Name, values[pair.Name]);
                builder.AddComponentParameter(2, pair.Name + "Changed", pair.Callback(this, x => values[pair.Name] = x));
            }

            foreach (var (name, value) in Others)
            {
                builder.AddComponentParameter(3, name, value);
            }

            if (ChildContent is not null)
            {
                builder.AddComponentParameter(4, nameof(ChildContent), ChildContent);
            }

            builder.CloseComponent();
        }
    }
}
