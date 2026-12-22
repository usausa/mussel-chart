namespace MusselChart;

using AngleSharp.Dom;

using Microsoft.AspNetCore.Components.Rendering;

using MusselChart.Internal;

public sealed class MusselChartTimeRangeTests : BunitContext
{
    private static readonly DateTime Start = new(2026, 3, 17, 10, 0, 0, DateTimeKind.Utc);

    private static readonly TimeSpan Precision = TimeSpan.FromMilliseconds(50);

    private static readonly TimeSpan Fine = TimeSpan.FromMilliseconds(10);

    public MusselChartTimeRangeTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public async Task ADraggedRangeIsReportedInUtcAtTheTimesUnderItWithoutRounding()
    {
        var ranges = new List<ChartTimeRange>();
        var cut = RenderChart(ranges.Add);
        var (left, _, right, _) = Plot(cut.Find(".mussel-range"));

        await Drag(cut, left + ((right - left) * 0.123), left + ((right - left) / 2));

        var range = Assert.Single(ranges);
        Assert.Equal(Start.AddSeconds(7.38), range.Start, Fine);
        Assert.Equal(Start.AddSeconds(30), range.End, Fine);
        Assert.Equal([DateTimeKind.Utc, DateTimeKind.Utc], [range.Start.Kind, range.End.Kind]);
    }

    [Fact]
    public async Task TheRangeIsPutInOrderAndKeptInsideThePlot()
    {
        var ranges = new List<ChartTimeRange>();
        var cut = RenderChart(ranges.Add);
        var (left, _, right, _) = Plot(cut.Find(".mussel-range"));

        await Drag(cut, right + 40, left + ((right - left) / 2));
        await Drag(cut, left - 100, left + ((right - left) / 4));

        Assert.Equal(2, ranges.Count);
        Assert.Equal(Start.AddSeconds(30), ranges[0].Start, Precision);
        Assert.Equal(Start.AddSeconds(60), ranges[0].End, Precision);
        Assert.Equal(Start, ranges[1].Start, Precision);
        Assert.Equal(Start.AddSeconds(15), ranges[1].End, Precision);
    }

    [Fact]
    public async Task AHorizontalChartTakesTheRangeAlongItsHeight()
    {
        var ranges = new List<ChartTimeRange>();
        var cut = RenderChart(ranges.Add, chart => chart.Add(static p => p.Orientation, ChartOrientation.Horizontal));
        var (_, top, _, bottom) = Plot(cut.Find(".mussel-range"));

        await Drag(cut, top + ((bottom - top) / 4), top + ((bottom - top) / 2));

        var range = Assert.Single(ranges);
        Assert.Equal(Start.AddSeconds(15), range.Start, Precision);
        Assert.Equal(Start.AddSeconds(30), range.End, Precision);
    }

    [Fact]
    public async Task TimesInTheZoneOfTheChartAreReportedInUtc()
    {
        var ranges = new List<ChartTimeRange>();
        var zone = TimeZoneInfo.CreateCustomTimeZone("Zone", TimeSpan.FromHours(9), "Zone", "Zone");
        var local = DateTime.SpecifyKind(Start.AddHours(9), DateTimeKind.Unspecified);
        var cut = RenderChart(ranges.Add, start: local, zone: zone);
        var (left, _, right, _) = Plot(cut.Find(".mussel-range"));

        await Drag(cut, left + ((right - left) / 4), left + ((right - left) / 2));

        var range = Assert.Single(ranges);
        Assert.Equal(Start.AddSeconds(15), range.Start, Precision);
        Assert.Equal(DateTimeKind.Utc, range.Start.Kind);
    }

    [Fact]
    public async Task ARangeWithoutWidthIsNotReported()
    {
        var ranges = new List<ChartTimeRange>();
        var cut = RenderChart(ranges.Add);
        var (left, _, right, _) = Plot(cut.Find(".mussel-range"));

        await Drag(cut, (left + right) / 2, (left + right) / 2);
        await Drag(cut, right + 10, right + 50);

        Assert.Empty(ranges);
    }

    [Fact]
    public void TheRangeLayerCarriesTheEdgesOfThePlot()
    {
        var cut = RenderChart(static _ => { });

        var plot = Plot(cut.Find(".mussel-range"));

        var cross = cut.Find(".mussel-cross:not(.mussel-cross-across)");
        var across = cut.Find(".mussel-cross-across");
        Assert.Equal((Number(across, "x1"), Number(cross, "y1"), Number(across, "x2"), Number(cross, "y2")), plot);
        Assert.True(cut.Find(".mussel-chart").HasAttribute("data-range"));
    }

    [Theory]
    [InlineData(ChartOrientation.Vertical)]
    [InlineData(ChartOrientation.Horizontal)]
    public void WhatFollowsTheTimeIsApartFromWhatStays(ChartOrientation orientation)
    {
        var items = Samples();
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.Orientation, orientation)
            .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.Last)
            .Add(static p => p.ThresholdsMode, ChartThresholdsMode.Lines | ChartThresholdsMode.Bands)
            .Add(static p => p.Thresholds, [new ChartThreshold { Value = 4, Label = "High" }])
            .Add(static p => p.Annotations,
            [
                new ChartReferenceLine { Axis = ChartAnnotationAxis.X, Time = Start.AddSeconds(15), Label = "Deploy" },
                new ChartReferenceBand { Axis = ChartAnnotationAxis.X, StartTime = Start.AddSeconds(30), EndTime = Start.AddSeconds(45), Label = "Maintenance" },
                new ChartReferenceLine { Value = 2, Label = "Target" },
                new ChartReferenceBand { Start = 3, End = 4, Label = "Normal" }
            ])
            .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
            .Add(static p => p.SelectedItem, items[2])
            .AddChildContent<DateTimeAxis>(static axis => axis.Add(static p => p.GridLinesVisible, true).Add(static p => p.Title, "Time"))
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log).Add(static p => p.Title, "Load"))
            .AddChildContent<SecondaryNumericAxis>(static axis => axis.Add(static p => p.Title, "Users"))
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value + 1)
                .Add(static p => p.LiveIndicatorVisible, true))
            .AddChildContent<ScatterSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value + 10)
                .Add(static p => p.YAxis, ChartAxisTarget.Secondary)));

        var (from, to) = orientation == ChartOrientation.Horizontal ? ("y1", "y2") : ("x1", "x2");
        var lines = cut.FindAll(".mussel-grid line");
        var labels = cut.FindAll(".mussel-axis text");
        Assert.Contains(lines, static x => Number(x, "x2") - Number(x, "x1") + Number(x, "y2") - Number(x, "y1") is > 3.9 and < 4.1);
        Assert.Equal(labels.Count(static x => x.TextContent.Contains(':', StringComparison.Ordinal)), lines.Count(Follows));
        Assert.All(lines.Where(Follows), x => Assert.Equal(x.GetAttribute(from), x.GetAttribute(to)));
        Assert.All(labels, static x => Assert.Equal(x.TextContent.Contains(':', StringComparison.Ordinal), Follows(x)));
        Assert.Equal(["Deploy", "Maintenance"], cut.FindAll(".mussel-annotation-label").Where(Follows).Select(static x => x.TextContent).Order(StringComparer.Ordinal));
        Assert.Single(cut.FindAll(".mussel-annotation-line"), Follows);
        Assert.Single(cut.FindAll(".mussel-annotation-band"), Follows);
        Assert.All([".mussel-stroke path", ".mussel-markers > *", ".mussel-selection-marks > *", ".mussel-data-label", ".mussel-live circle"], x => AssertFollows(cut, x, true));
        Assert.All([".mussel-minor", ".mussel-threshold", ".mussel-threshold-label", ".mussel-band", ".mussel-axis-title text"], x => AssertFollows(cut, x, false));
        AssertClippedAlone(cut);
    }

    [Fact]
    public void OnlyTheNamesOfTheRowsOfAStateTimelineStay()
    {
        var cut = RenderTimeline(static _ => { }, Start, Start.AddMinutes(1));

        Assert.All([".mussel-grid-line", ".mussel-timeline-bands rect", ".mussel-timeline-text", ".mussel-view-label[text-anchor='middle']"], x => AssertFollows(cut, x, true));
        AssertFollows(cut, ".mussel-view-label[text-anchor='start']", false);
        AssertClippedAlone(cut);
    }

    [Fact]
    public async Task ADraggedAxisReportsTheDrawnRangeMovedAgainstTheDragWithoutChangingItsLength()
    {
        var ranges = new List<ChartTimeRange>();
        var cut = RenderChart(ranges.Add);
        var (left, _, right, _) = Plot(cut.Find(".mussel-range"));

        await Pan(cut, (right - left) / 4);
        await Pan(cut, (left - right) * 1.5);

        Assert.Equal(2, ranges.Count);
        Assert.Equal(Start.AddSeconds(-15), ranges[0].Start, Precision);
        Assert.Equal(Start.AddSeconds(90), ranges[1].Start, Precision);
        Assert.All(ranges, static x => Assert.Equal(TimeSpan.FromMinutes(1), x.End - x.Start));
        Assert.All(ranges, static x => Assert.Equal((DateTimeKind.Utc, DateTimeKind.Utc), (x.Start.Kind, x.End.Kind)));
    }

    [Fact]
    public async Task ADraggedAxisOfAHorizontalChartMovesTheRangeAlongItsHeight()
    {
        var ranges = new List<ChartTimeRange>();
        var cut = RenderChart(ranges.Add, chart => chart.Add(static p => p.Orientation, ChartOrientation.Horizontal));
        var (_, top, _, bottom) = Plot(cut.Find(".mussel-range"));

        await Pan(cut, (bottom - top) / 4);

        Assert.Equal(Start.AddSeconds(-15), Assert.Single(ranges).Start, Precision);
    }

    [Fact]
    public async Task ADraggedAxisInTheZoneOfTheChartIsReportedInUtc()
    {
        var ranges = new List<ChartTimeRange>();
        var zone = TimeZoneInfo.CreateCustomTimeZone("Zone", TimeSpan.FromHours(9), "Zone", "Zone");
        var local = DateTime.SpecifyKind(Start.AddHours(9), DateTimeKind.Unspecified);
        var chart = RenderChart(ranges.Add, start: local, zone: zone);
        var timeline = RenderTimeline(ranges.Add, local, local.AddMinutes(1), zone);
        var (left, _, right, _) = Plot(chart.Find(".mussel-range"));
        var (from, _, to, _) = Plot(timeline.Find(".mussel-range"));

        await Pan(chart, (right - left) / 4);
        await Pan(timeline, (to - from) / 4);

        Assert.Equal(2, ranges.Count);
        Assert.All(ranges, static x => Assert.Equal(Start.AddSeconds(-15), x.Start, Precision));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ADraggedAxisStopsAtTheFirstAndTheLastDayAndKeepsItsLength(bool timeline)
    {
        var ranges = new List<ChartTimeRange>();
        var first = DateTime.SpecifyKind(DateTime.MinValue.AddSeconds(20), DateTimeKind.Utc);
        var last = DateTime.SpecifyKind(DateTime.MaxValue.AddSeconds(-80), DateTimeKind.Utc);

        foreach (var start in new[] { first, last, DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc) })
        {
            if (timeline)
            {
                await Pan(RenderTimeline(ranges.Add, start, start.AddMinutes(1)), start == last ? -5000 : 5000);
            }
            else
            {
                await Pan(RenderChart(ranges.Add, start: start), start == last ? -5000 : 5000);
            }
        }

        Assert.Equal([(DateTime.MinValue.Ticks, TimeSpan.TicksPerMinute), (DateTime.MaxValue.Ticks - TimeSpan.TicksPerMinute, TimeSpan.TicksPerMinute)], ranges.Select(static x => (x.Start.Ticks, (x.End - x.Start).Ticks)));
    }

    [Fact]
    public async Task ARangeOverEveryDayCannotBeMoved()
    {
        var ranges = new List<ChartTimeRange>();
        var cut = RenderTimeline(ranges.Add, DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc), DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc));

        await Pan(cut, 100);
        await Pan(cut, -100);

        Assert.Empty(ranges);
    }

    [Theory]
    [InlineData(ChartOrientation.Vertical, null)]
    [InlineData(ChartOrientation.Vertical, "Time")]
    [InlineData(ChartOrientation.Horizontal, null)]
    [InlineData(ChartOrientation.Horizontal, "Time")]
    public void TheAxisIsDraggedFromThePlotToTheEdgeOfTheChart(ChartOrientation orientation, string? title)
    {
        var cut = RenderChart(static _ => { }, chart => chart
            .Add(static p => p.Orientation, orientation)
            .AddChildContent<DateTimeAxis>(axis => axis.Add(static p => p.Title, title)));

        var (left, top, right, bottom) = Plot(cut.Find(".mussel-range"));
        var expected = orientation == ChartOrientation.Horizontal ? (0, top, left, Math.Round(bottom - top, 2)) : (left, bottom, Math.Round(right - left, 2), Math.Round(240 - bottom, 2));
        Assert.Equal(expected, Box(cut.Find(".mussel-pan-area")));
    }

    [Fact]
    public async Task AnAxisWithoutLabelsCannotBeDragged()
    {
        var ranges = new List<ChartTimeRange>();

        foreach (var (visible, labels) in new[] { (false, true), (true, false) })
        {
            var cut = Render<MusselChartView>(parameters => parameters
                .Add(static p => p.TimeRangeSelected, ranges.Add)
                .AddChildContent<DateTimeAxis>(axis => axis.Add(static p => p.IsVisible, visible).Add(static p => p.LabelsVisible, labels).Add(static p => p.Title, "Time"))
                .AddChildContent<LineSeries<Sample>>(series => series
                    .Add(static p => p.Items, Samples())
                    .Add(static p => p.X, static x => x.Time)
                    .Add(static p => p.Y, static x => x.Value)));

            await Pan(cut, 100);

            Assert.True(cut.Find(".mussel-chart").HasAttribute("data-range"));
            Assert.Empty(cut.FindAll(".mussel-pan-area"));
        }

        Assert.Empty(ranges);
    }

    [Fact]
    public void TheMarkOfTheRangeChangesOnlyWithTheRangeGivenToTheChart()
    {
        var model = new RangeModel();
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeRangeSelected, static _ => { })
            .Add(static p => p.ChildContent, model.Content));
        var marks = new List<string?> { Mark() };

        model.Items = [.. model.Items, new Sample(Start.AddSeconds(90), 5)];
        Update();
        model.WindowSize = TimeSpan.FromSeconds(30);
        Update();
        (model.Minimum, model.WindowSize) = (Start, null);
        Update();
        Update();
        model.Maximum = Start.AddSeconds(40);
        Update();

        Assert.Equal([0, 0, 1, 2, 2, 3], marks.Select(x => marks.Distinct().ToList().IndexOf(x)));

        void Update()
        {
            cut.Render();
            marks.Add(Mark());
        }

        string? Mark() => cut.Find(".mussel-chart").GetAttribute("data-range");
    }

    [Fact]
    public async Task ADraggedAxisOfAStateTimelineMovesItsRange()
    {
        var ranges = new List<ChartTimeRange>();
        var cut = RenderTimeline(ranges.Add, Start, Start.AddMinutes(1));
        var (left, _, right, bottom) = Plot(cut.Find(".mussel-range"));
        var mark = cut.Find(".mussel-view-plot").GetAttribute("data-range");

        await Pan(cut, (right - left) / 4);
        cut.Render(static parameters => parameters.Add(static p => p.RowHeight, 0.5));
        var same = cut.Find(".mussel-view-plot").GetAttribute("data-range");
        cut.Render(static parameters => parameters.Add(static p => p.Minimum, Start.AddSeconds(10)));

        var range = Assert.Single(ranges);
        Assert.Equal(Start.AddSeconds(-15), range.Start, Precision);
        Assert.Equal(TimeSpan.FromMinutes(1), range.End - range.Start);
        Assert.Equal((left, bottom, right - left, 240 - bottom), Box(cut.Find(".mussel-pan-area")));
        Assert.Equal(mark, same);
        Assert.NotEqual(mark, cut.Find(".mussel-view-plot").GetAttribute("data-range"));
    }

    [Fact]
    public async Task OnlyAChartWithTimeOnXAndAHandlerCanBeDragged()
    {
        var ranges = new List<ChartTimeRange>();
        var unhandled = Render<MusselChartView>(parameters => parameters
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, Samples())
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)));
        var numbers = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeRangeSelected, ranges.Add)
            .AddChildContent<LineSeries<PointItem>>(series => series
                .Add(static p => p.Items, [new PointItem(1, 2), new PointItem(3, 4)])
                .Add(static p => p.XValue, static x => x.X)
                .Add(static p => p.Y, static x => x.Y)));
        var categories = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeRangeSelected, ranges.Add)
            .AddChildContent<BarSeries<CategoryItem>>(series => series
                .Add(static p => p.Items, [new CategoryItem("A", 1), new CategoryItem("B", 2)])
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Value)));

        await Drag(numbers, 100, 300);
        await Drag(categories, 100, 300);
        await Pan(unhandled, 100);
        await Pan(numbers, 100);
        await Pan(categories, 100);

        Assert.All([unhandled, numbers, categories], static x => Assert.False(x.Find(".mussel-chart").HasAttribute("data-range")));
        Assert.All([unhandled, numbers, categories], static x => Assert.Empty(x.FindAll(".mussel-range, .mussel-pan-area")));
        Assert.Empty(ranges);
    }

    [Fact]
    public async Task ADraggedRangeOnTheStateTimelineIsReportedAtTheTimesUnderIt()
    {
        var ranges = new List<ChartTimeRange>();
        var cut = RenderTimeline(ranges.Add, Start, Start.AddMinutes(1));
        var (left, top, right, bottom) = Plot(cut.Find(".mussel-range"));

        await Drag(cut, left + ((right - left) / 2), left - 30);
        await Drag(cut, right + 30, left + ((right - left) * 0.123));

        Assert.Equal(2, ranges.Count);
        Assert.Equal(Start, ranges[0].Start, Precision);
        Assert.Equal(Start.AddSeconds(30), ranges[0].End, Precision);
        Assert.Equal([DateTimeKind.Utc, DateTimeKind.Utc], [ranges[0].Start.Kind, ranges[0].End.Kind]);
        Assert.Equal(Start.AddSeconds(7.38), ranges[1].Start, Precision);
        Assert.Equal(Start.AddSeconds(60), ranges[1].End, Precision);
        var cross = cut.Find(".mussel-cross");
        Assert.Equal((Number(cross, "y1"), Number(cross, "y2")), (top, bottom));
        Assert.True(cut.Find(".mussel-view-plot").HasAttribute("data-range"));
    }

    [Fact]
    public async Task TimesInTheZoneOfTheStateTimelineAreReportedInUtc()
    {
        var ranges = new List<ChartTimeRange>();
        var zone = TimeZoneInfo.CreateCustomTimeZone("Zone", TimeSpan.FromHours(9), "Zone", "Zone");
        var local = DateTime.SpecifyKind(Start.AddHours(9), DateTimeKind.Unspecified);
        var cut = RenderTimeline(ranges.Add, local, local.AddMinutes(1), zone);
        var (left, _, right, _) = Plot(cut.Find(".mussel-range"));

        await Drag(cut, left + ((right - left) / 4), left + ((right - left) / 2));

        var range = Assert.Single(ranges);
        Assert.Equal(Start.AddSeconds(15), range.Start, Precision);
        Assert.Equal(Start.AddSeconds(30), range.End, Precision);
    }

    [Fact]
    public async Task ARangeOfAStateTimelineThatWouldStartBeforeTheFirstDayStartsAtIt()
    {
        var ranges = new List<ChartTimeRange>();
        var maximum = DateTime.SpecifyKind(DateTime.MinValue.AddMilliseconds(500), DateTimeKind.Utc);
        var cut = RenderTimeline(ranges.Add, null, maximum, first: maximum.AddSeconds(1));
        var (left, _, right, _) = Plot(cut.Find(".mussel-range"));

        await Drag(cut, left, right);

        var range = Assert.Single(ranges);
        Assert.Equal(DateTime.MinValue.Ticks, range.Start.Ticks);
        Assert.Equal(maximum.Ticks, range.End.Ticks);
    }

    [Fact]
    public void TheStateTimelineCanBeDraggedOnlyWithAHandlerAndATimeRange()
    {
        var unhandled = RenderTimeline(null, Start, Start.AddMinutes(1));
        var empty = Render<MusselStateTimelineView<StateItem>>(parameters => parameters
            .Add(static p => p.Items, Array.Empty<StateItem>())
            .Add(static p => p.Start, static x => x.Start)
            .Add(static p => p.State, static x => x.State)
            .Add(static p => p.TimeRangeSelected, static _ => { }));

        Assert.All([unhandled, empty], static x => Assert.False(x.Find(".mussel-view-plot").HasAttribute("data-range")));
        Assert.All([unhandled, empty], static x => Assert.Empty(x.FindAll(".mussel-range, .mussel-pan-area")));
    }

    private static Sample[] Samples() =>
        [.. Enumerable.Range(0, 7).Select(static i => new Sample(Start.AddSeconds(i * 10), i))];

    private static Task Drag<TComponent>(IRenderedComponent<TComponent> cut, double start, double end)
        where TComponent : ChartViewBase =>
        cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnRangeAsync(start, end));

    private static Task Pan<TComponent>(IRenderedComponent<TComponent> cut, double shift)
        where TComponent : ChartViewBase =>
        cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnPanAsync(shift));

    private static (double X, double Y, double Width, double Height) Box(IElement element) =>
        (Number(element, "x"), Number(element, "y"), Number(element, "width"), Number(element, "height"));

    private static (double Left, double Top, double Right, double Bottom) Plot(IElement layer)
    {
        var values = layer.GetAttribute("data-plot")!.Split(' ').Select(static x => Double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        return (values[0], values[1], values[2], values[3]);
    }

    private static double Number(IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);

    private static bool Follows(IElement element) => element.Closest(".mussel-pan") is not null;

    private static void AssertFollows<TComponent>(IRenderedComponent<TComponent> cut, string selector, bool expected)
        where TComponent : ChartViewBase
    {
        var elements = cut.FindAll(selector);
        Assert.NotEmpty(elements);
        Assert.All(elements, x => Assert.Equal(expected, Follows(x)));
    }

    private static void AssertClippedAlone<TComponent>(IRenderedComponent<TComponent> cut)
        where TComponent : ChartViewBase
    {
        Assert.All(cut.FindAll(".mussel-pan"), static x => Assert.Equal(("g", 1), (x.ParentElement!.LocalName, x.ParentElement.ChildElementCount)));
        Assert.Single(cut.FindAll(".mussel-pan-axis"));
    }

    private IRenderedComponent<MusselChartView> RenderChart(Action<ChartTimeRange> selected, Action<ComponentParameterCollectionBuilder<MusselChartView>>? chart = null, DateTime? start = null, TimeZoneInfo? zone = null) =>
        Render<MusselChartView>(parameters =>
        {
            var minimum = start ?? Start;
            parameters
                .Add(static p => p.TimeZone, zone ?? TimeZoneInfo.Utc)
                .Add(static p => p.TimeRangeSelected, selected)
                .AddChildContent<DateTimeAxis>(axis => axis.Add(static p => p.Minimum, minimum).Add(static p => p.Maximum, minimum.AddMinutes(1)))
                .AddChildContent<LineSeries<Sample>>(series => series
                    .Add(static p => p.Items, Samples())
                    .Add(static p => p.X, static x => x.Time)
                    .Add(static p => p.Y, static x => x.Value));
            chart?.Invoke(parameters);
        });

    private IRenderedComponent<MusselStateTimelineView<StateItem>> RenderTimeline(Action<ChartTimeRange>? selected, DateTime? minimum, DateTime maximum, TimeZoneInfo? zone = null, DateTime? first = null) =>
        Render<MusselStateTimelineView<StateItem>>(parameters =>
        {
            var origin = first ?? minimum.GetValueOrDefault();
            parameters
                .Add(static p => p.Items, [new StateItem("A", origin, "x"), new StateItem("B", origin.AddSeconds(20), "y")])
                .Add(static p => p.Row, static x => x.Row)
                .Add(static p => p.Start, static x => x.Start)
                .Add(static p => p.State, static x => x.State)
                .Add(static p => p.Minimum, minimum)
                .Add(static p => p.Maximum, maximum)
                .Add(static p => p.TimeZone, zone ?? TimeZoneInfo.Utc);
            if (selected is not null)
            {
                parameters.Add(static p => p.TimeRangeSelected, selected);
            }
        });

    private sealed class RangeModel
    {
        public IReadOnlyList<Sample> Items { get; set; } = Samples();

        public DateTime? Minimum { get; set; }

        public DateTime? Maximum { get; set; }

        public TimeSpan? WindowSize { get; set; }

        public void Content(RenderTreeBuilder builder)
        {
            builder.OpenComponent<DateTimeAxis>(0);
            builder.AddAttribute(1, nameof(DateTimeAxis.Minimum), Minimum);
            builder.AddAttribute(2, nameof(DateTimeAxis.Maximum), Maximum);
            builder.AddAttribute(3, nameof(DateTimeAxis.WindowSize), WindowSize);
            builder.CloseComponent();
            builder.OpenComponent<LineSeries<Sample>>(4);
            builder.AddAttribute(5, nameof(LineSeries<>.Items), Items);
            builder.AddAttribute(6, nameof(LineSeries<>.X), (Func<Sample, DateTime>)(static x => x.Time));
            builder.AddAttribute(7, nameof(LineSeries<>.Y), (Func<Sample, double>)(static x => x.Value));
            builder.CloseComponent();
        }
    }
}
