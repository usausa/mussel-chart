namespace MusselChart;

using AngleSharp.Dom;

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

        Assert.All([unhandled, numbers, categories], static x => Assert.False(x.Find(".mussel-chart").HasAttribute("data-range")));
        Assert.All([unhandled, numbers, categories], static x => Assert.Empty(x.FindAll(".mussel-range")));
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
        Assert.All([unhandled, empty], static x => Assert.Empty(x.FindAll(".mussel-range")));
    }

    private static Sample[] Samples() =>
        [.. Enumerable.Range(0, 7).Select(static i => new Sample(Start.AddSeconds(i * 10), i))];

    private static Task Drag<TComponent>(IRenderedComponent<TComponent> cut, double start, double end)
        where TComponent : ChartViewBase =>
        cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnRangeAsync(start, end));

    private static (double Left, double Top, double Right, double Bottom) Plot(IElement layer)
    {
        var values = layer.GetAttribute("data-plot")!.Split(' ').Select(static x => Double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        return (values[0], values[1], values[2], values[3]);
    }

    private static double Number(IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);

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
}
