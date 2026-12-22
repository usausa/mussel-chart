namespace MusselChart;

using AngleSharp.Dom;

using Microsoft.AspNetCore.Components.Rendering;

using MusselChart.Internal;

public sealed class MusselChartValueZoomTests : BunitContext
{
    private static readonly DateTime Start = new(2026, 3, 17, 10, 0, 0, DateTimeKind.Utc);

    private static readonly TimeSpan Precision = TimeSpan.FromMilliseconds(50);

    public MusselChartValueZoomTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(ChartOrientation.Vertical)]
    [InlineData(ChartOrientation.Horizontal)]
    public async Task TheValueAxisShowsTheValuesUnderTheDrag(ChartOrientation orientation)
    {
        var model = new Model { Orientation = orientation };
        var cut = RenderChart(model);

        await Zoom(cut, 0.25, 0.75);
        var range = Values(cut);
        await Zoom(cut, 0.9, 0.4);

        AssertRange((25, 75), range);
        AssertRange((45, 70), Values(cut));
    }

    [Fact]
    public async Task ADragOutsideThePlotStopsAtItsEdges()
    {
        var cut = RenderChart(new Model());

        await Zoom(cut, 0.4, 3);
        var upper = Values(cut);
        await DoubleTap(cut);
        await Zoom(cut, 0.4, -3);

        AssertRange((40, 100), upper);
        AssertRange((0, 40), Values(cut));
    }

    [Theory]
    [InlineData(ChartTickAlignment.AlignToPrimary)]
    [InlineData(ChartTickAlignment.Independent)]
    public async Task BothValueAxesChangeAtTheSameHeight(ChartTickAlignment alignment)
    {
        var cut = RenderChart(new Model { Secondary = true, SecondaryMaximum = 900, TickAlignment = alignment });

        await Zoom(cut, 0.2, 0.7);

        AssertRange((20, 70), Values(cut));
        AssertRange((180, 630), Values(cut, true));
        var primary = cut.FindAll(".mussel-axis:not([data-axis]) text[text-anchor='end']").Select(static x => x.GetAttribute("y"));
        var secondary = cut.FindAll(".mussel-axis[data-axis] text").Select(static x => x.GetAttribute("y"));
        Assert.Equal(alignment == ChartTickAlignment.AlignToPrimary, primary.SequenceEqual(secondary));
    }

    [Fact]
    public async Task TicksInLineWithTheFirstAxisKeepTheirFractions()
    {
        var cut = RenderChart(new Model { Secondary = true, SecondaryMaximum = 0.35, SecondaryLabelFormat = null });

        await Zoom(cut, 0.2, 0.7);

        Assert.Equal(["0.07", "0.105", "0.14", "0.175", "0.21", "0.245"], cut.FindAll(".mussel-axis[data-axis] text").Select(static x => x.TextContent));
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task AnAxisWithoutVisibleSeriesKeepsItsRange(bool primaryVisible, bool secondaryVisible)
    {
        var model = new Model { Secondary = true, PrimaryVisible = primaryVisible, SecondaryVisible = secondaryVisible };
        var cut = RenderChart(model);

        await Zoom(cut, 0.2, 0.7);
        model.PrimaryVisible = true;
        model.SecondaryVisible = true;
        cut.Render(model.Apply);

        AssertRange(primaryVisible ? (20, 70) : (0, 100), Values(cut));
        AssertRange(secondaryVisible ? (200, 700) : (0, 1000), Values(cut, true));
    }

    [Fact]
    public async Task ALogAxisIsZoomedByItsPowers()
    {
        var cut = RenderChart(new Model { Minimum = 1, Maximum = 10000, ScaleDistribution = ChartScaleDistribution.Log, LabelFormat = null });

        await Zoom(cut, 0.25, 0.75);

        var (_, top, _, bottom) = Plot(cut);
        var labels = cut.FindAll(".mussel-axis:not([data-axis]) text[text-anchor='end']").ToDictionary(static x => x.TextContent, static x => Number(x, "y"));
        Assert.Equal(bottom, labels["10"], 1);
        Assert.Equal((top + bottom) / 2, labels["100"], 1);
        Assert.Equal(top, labels["1,000"], 1);
    }

    [Fact]
    public async Task SharesOfAStackAreZoomedAsPercent()
    {
        var cut = RenderChart(new Model { StackGroup = "stack", StackMode = ChartStackMode.Percent, LabelFormat = null });

        await Zoom(cut, 0.25, 0.75);

        var (_, top, _, bottom) = Plot(cut);
        var labels = cut.FindAll(".mussel-axis:not([data-axis]) text[text-anchor='end']").ToDictionary(static x => x.TextContent.Replace(" ", string.Empty, StringComparison.Ordinal), static x => Number(x, "y"));
        Assert.Equal((top + bottom) / 2, labels["50%"], 1);
        Assert.Equal(top + ((bottom - top) * 0.7), labels["40%"], 1);
        Assert.DoesNotContain("20%", labels.Keys);
    }

    [Fact]
    public async Task ThresholdsAndAnnotationsFollowTheValues()
    {
        var cut = RenderChart(new Model
        {
            Thresholds = [new ChartThreshold { Value = 50, Label = "Middle" }, new ChartThreshold { Value = 80, Label = "High" }],
            Annotations = [new ChartReferenceLine { Value = 30, Label = "Target" }, new ChartReferenceLine { Value = 10, Label = "Floor" }]
        });

        await Zoom(cut, 0.25, 0.75);

        var (_, top, _, bottom) = Plot(cut);
        Assert.Equal((top + bottom) / 2, Number(Assert.Single(cut.FindAll(".mussel-threshold")), "y1"), 1);
        Assert.Equal(top + ((bottom - top) * 0.9), Number(Assert.Single(cut.FindAll(".mussel-annotation-line")), "y1"), 1);
    }

    [Fact]
    public async Task TheZoomStopsBeforeTheValuesCannotBeToldApart()
    {
        var model = new Model { Minimum = 1e9, Maximum = 1e9 + 1, LabelFormat = null };
        var cut = RenderChart(model);

        await Zoom(cut, 0.4, 0.45);
        var refused = cut.Find(".mussel-chart").GetAttribute("data-zoom");
        await Zoom(cut, 0.25, 0.75);

        Assert.Equal(string.Empty, refused);
        Assert.Equal("in", cut.Find(".mussel-chart").GetAttribute("data-zoom"));
    }

    [Fact]
    public async Task ALogAxisStopsBeforeItsRatiosCannotBeToldApart()
    {
        var cut = RenderChart(new Model { Minimum = 1, Maximum = 1 + 1e-9, ScaleDistribution = ChartScaleDistribution.Log });

        await Zoom(cut, 0.1, 0.2);
        var refused = cut.Find(".mussel-chart").GetAttribute("data-zoom");
        await Zoom(cut, 0.1, 0.9);

        Assert.Equal((string.Empty, "in"), (refused, cut.Find(".mussel-chart").GetAttribute("data-zoom")));
    }

    [Fact]
    public async Task AZoomThatOneAxisCannotShowChangesNeither()
    {
        var cut = RenderChart(new Model { Secondary = true, Minimum = 1e9, Maximum = 1e9 + 1 });

        await Zoom(cut, 0.4, 0.45);

        AssertRange((0, 1000), Values(cut, true));
        Assert.Equal(string.Empty, cut.Find(".mussel-chart").GetAttribute("data-zoom"));
    }

    [Theory]
    [InlineData(0d, 1e-12)]
    [InlineData(-5e-13, 5e-13)]
    public async Task SmallValuesCanBeZoomed(double minimum, double maximum)
    {
        var cut = RenderChart(new Model { Minimum = minimum, Maximum = maximum });

        await Zoom(cut, 0.25, 0.75);

        Assert.Equal("in", cut.Find(".mussel-chart").GetAttribute("data-zoom"));
    }

    [Fact]
    public async Task TheZoomStaysWhenDataArrivesAndSettingsOtherThanTheRangeChange()
    {
        var model = new Model { Secondary = true, SoftMaximum = Double.NaN };
        var cut = RenderChart(model);
        await Zoom(cut, 0.25, 0.75);

        model.Items = [.. model.Items, new Sample(Start.AddSeconds(70), 500)];
        cut.Render(model.Apply);
        var appended = Values(cut);
        model.Items = [];
        cut.Render(model.Apply);
        var emptied = cut.Find(".mussel-chart").GetAttribute("data-zoom");
        model.Items = Samples();
        model.Title = "Load";
        model.LabelFormat = "F4";
        model.TickAlignment = ChartTickAlignment.Independent;
        model.Thresholds = [new ChartThreshold { Value = 200 }];
        model.Orientation = ChartOrientation.Horizontal;
        cut.Render(model.Apply);

        AssertRange((25, 75), appended);
        Assert.Equal("in", emptied);
        AssertRange((25, 75), Values(cut));
    }

    [Fact]
    public async Task TheZoomStaysWhenAnAxisWithoutARangeIsAdded()
    {
        var model = new Model { Minimum = null, Maximum = null, Declared = false };
        var cut = RenderChart(model);
        await Zoom(cut, 0.25, 0.75);

        model.Declared = true;
        cut.Render(model.Apply);

        Assert.Equal("in", cut.Find(".mussel-chart").GetAttribute("data-zoom"));
    }

    [Theory]
    [MemberData(nameof(RangeChanges))]
    public async Task TheZoomEndsWhenTheRangeOfAValueAxisChanges(string name)
    {
        var model = new Model { Secondary = true, StackGroup = "stack" };
        var cut = RenderChart(model);
        await Zoom(cut, 0.25, 0.75);
        var before = cut.Find(".mussel-chart").GetAttribute("data-zoom");

        Changes[name](model);
        cut.Render(model.Apply);

        Assert.Equal("in", before);
        Assert.Equal(string.Empty, cut.Find(".mussel-chart").GetAttribute("data-zoom"));
    }

    [Fact]
    public async Task TheZoomEndsWhenItIsTurnedOff()
    {
        var model = new Model();
        var cut = RenderChart(model);
        await Zoom(cut, 0.25, 0.75);

        model.Enabled = false;
        cut.Render(model.Apply);
        var (marked, values) = (cut.Find(".mussel-chart").HasAttribute("data-zoom"), Values(cut));
        model.Enabled = true;
        cut.Render(model.Apply);

        Assert.False(marked);
        AssertRange((0, 100), values);
        AssertRange((0, 100), Values(cut));
    }

    [Fact]
    public async Task OnlyAnEnabledChartWithDataIsZoomed()
    {
        var disabled = RenderChart(new Model { Enabled = false });
        var empty = RenderChart(new Model { Items = [] });

        await ZoomBand(disabled);
        await ZoomBand(empty);

        Assert.All([disabled, empty], static x => Assert.False(x.Find(".mussel-chart").HasAttribute("data-zoom")));
        Assert.All([disabled, empty], static x => Assert.Empty(x.FindAll(".mussel-range")));
        AssertRange((0, 100), Values(disabled));

        static Task ZoomBand(IRenderedComponent<MusselChartView> cut) => cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnValueZoomAsync(50, 100));
    }

    [Fact]
    public async Task ACategoryChartIsZoomedTooButHasNoTimeToWiden()
    {
        var ranges = new List<ChartTimeRange>();
        var chart = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.ValueZoomEnabled, true)
            .Add(static p => p.TimeRangeSelected, ranges.Add)
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.Minimum, 0).Add(static p => p.Maximum, 100).Add(static p => p.LabelFormat, "F6"))
            .AddChildContent<BarSeries<CategoryItem>>(static series => series
                .Add(static p => p.Items, [new CategoryItem("A", 60), new CategoryItem("B", 80)])
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Value)));

        var (left, top, right, bottom) = Plot(chart);
        Assert.Equal([left, top, right, bottom], chart.Find(".mussel-range").GetAttribute("data-plot")!.Split(' ').Select(static x => Double.Parse(x, CultureInfo.InvariantCulture)));

        await Zoom(chart, 0.5, 1);
        AssertRange((50, 100), Values(chart));
        Assert.Equal((false, "in"), (chart.Find(".mussel-chart").HasAttribute("data-range"), chart.Find(".mussel-chart").GetAttribute("data-zoom")));

        await DoubleTap(chart);
        await DoubleTap(chart);
        AssertRange((0, 100), Values(chart));
        Assert.Empty(ranges);
    }

    [Fact]
    public async Task ADoubleClickPutsTheValuesBackBeforeItWidensTheTime()
    {
        var ranges = new List<ChartTimeRange>();
        var cut = RenderChart(new Model { Selected = ranges.Add });
        await Zoom(cut, 0.25, 0.75);

        await DoubleTap(cut);
        var (values, reported) = (Values(cut), ranges.Count);
        await DoubleTap(cut);

        AssertRange((0, 100), values);
        Assert.Equal(0, reported);
        var range = Assert.Single(ranges);
        Assert.Equal(Start.AddSeconds(-30), range.Start, Precision);
        Assert.Equal(Start.AddSeconds(90), range.End, Precision);
        Assert.Equal((DateTimeKind.Utc, DateTimeKind.Utc), (range.Start.Kind, range.End.Kind));
    }

    [Theory]
    [InlineData(TimeSpan.TicksPerMinute, TimeSpan.TicksPerMinute / 2)]
    [InlineData(1, 1)]
    public async Task ADoubleClickOnTheStateTimelineWidensItsRange(long length, long margin)
    {
        var ranges = new List<ChartTimeRange>();
        var cut = RenderTimeline(ranges.Add, Start, Start.AddTicks(length));

        await DoubleTap(cut);

        var range = Assert.Single(ranges);
        Assert.Equal((Start.AddTicks(-margin), Start.AddTicks(length + margin)), (range.Start, range.End));
    }

    [Fact]
    public async Task TheWidenedRangeStopsAtTheFirstAndTheLastDay()
    {
        var ranges = new List<ChartTimeRange>();
        var first = DateTime.SpecifyKind(DateTime.MinValue, DateTimeKind.Utc);
        var last = DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc);

        foreach (var (minimum, maximum) in new[] { (first.AddSeconds(10), first.AddSeconds(70)), (first, first.AddSeconds(60)), (last.AddSeconds(-70), last.AddSeconds(-10)), (last.AddSeconds(-60), last), (first, last) })
        {
            await DoubleTap(RenderTimeline(ranges.Add, minimum, maximum));
        }

        Assert.Equal([(first, first.AddSeconds(100)), (first, first.AddSeconds(90)), (last.AddSeconds(-100), last), (last.AddSeconds(-90), last)], ranges.Select(static x => (x.Start, x.End)));
    }

    [Fact]
    public async Task ADoubleClickWithoutARangeToReportDoesNothing()
    {
        var ranges = new List<ChartTimeRange>();
        var chart = RenderChart(new Model());
        var timeline = RenderTimeline(null, Start, Start.AddMinutes(1));
        var empty = Render<MusselStateTimelineView<StateItem>>(parameters => parameters
            .Add(static p => p.Items, Array.Empty<StateItem>())
            .Add(static p => p.Start, static x => x.Start)
            .Add(static p => p.State, static x => x.State)
            .Add(static p => p.TimeRangeSelected, ranges.Add));

        await DoubleTap(chart);
        await DoubleTap(timeline);
        await DoubleTap(empty);

        AssertRange((0, 100), Values(chart));
        Assert.Equal(string.Empty, chart.Find(".mussel-chart").GetAttribute("data-zoom"));
        Assert.Empty(ranges);
    }

    private static readonly Dictionary<string, Action<Model>> Changes = new(StringComparer.Ordinal)
    {
        [nameof(NumericAxis.Minimum)] = static x => x.Minimum = -10,
        [nameof(NumericAxis.Maximum)] = static x => x.Maximum = null,
        [nameof(NumericAxis.SoftMinimum)] = static x => x.SoftMinimum = 5,
        [nameof(NumericAxis.SoftMaximum)] = static x => x.SoftMaximum = 90,
        [nameof(NumericAxis.IncludeZero)] = static x => x.IncludeZero = true,
        [nameof(NumericAxis.NiceRange)] = static x => x.NiceRange = false,
        [nameof(NumericAxis.ScaleDistribution)] = static x => x.ScaleDistribution = ChartScaleDistribution.Log,
        [nameof(MusselChartView.StackMode)] = static x => x.StackMode = ChartStackMode.Percent,
        [nameof(SecondaryNumericAxis)] = static x => x.SecondaryMaximum = 500
    };

    public static TheoryData<string> RangeChanges => [.. Changes.Keys];

    private static Sample[] Samples() =>
        [.. Enumerable.Range(0, 7).Select(static i => new Sample(Start.AddSeconds(i * 10), 10 + (i * 10)))];

    private static Task Zoom(IRenderedComponent<MusselChartView> cut, double from, double to)
    {
        var (left, top, right, bottom) = Plot(cut);
        return cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnValueZoomAsync(At(from), At(to)));

        double At(double fraction) => IsHorizontal(cut) ? left + ((right - left) * fraction) : bottom - ((bottom - top) * fraction);
    }

    private static Task DoubleTap<TComponent>(IRenderedComponent<TComponent> cut)
        where TComponent : ChartViewBase =>
        cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnDoubleTapAsync());

    private static bool IsHorizontal(IRenderedComponent<MusselChartView> cut) => cut.Find(".mussel-chart").GetAttribute("data-orientation") == "horizontal";

    private static (double Low, double High) Values(IRenderedComponent<MusselChartView> cut, bool secondary = false)
    {
        var (left, top, right, bottom) = Plot(cut);
        var horizontal = IsHorizontal(cut);
        var labels = cut.FindAll(secondary ? ".mussel-axis[data-axis] text" : ".mussel-axis:not([data-axis]) text")
            .Where(static x => !x.TextContent.Contains(':', StringComparison.Ordinal) && Double.TryParse(x.TextContent, CultureInfo.InvariantCulture, out _))
            .Select(x => (Value: Double.Parse(x.TextContent, CultureInfo.InvariantCulture), Position: Number(x, horizontal ? "x" : "y")))
            .ToArray();
        var slope = (labels[^1].Value - labels[0].Value) / (labels[^1].Position - labels[0].Position);
        return (ValueAt(horizontal ? left : bottom), ValueAt(horizontal ? right : top));

        double ValueAt(double position) => labels[0].Value + ((position - labels[0].Position) * slope);
    }

    private static void AssertRange((double Low, double High) expected, (double Low, double High) actual)
    {
        var tolerance = (expected.High - expected.Low) / 1000;
        Assert.Equal(expected.Low, actual.Low, tolerance);
        Assert.Equal(expected.High, actual.High, tolerance);
    }

    private static (double Left, double Top, double Right, double Bottom) Plot(IRenderedComponent<MusselChartView> cut)
    {
        var cross = cut.Find(".mussel-cross:not(.mussel-cross-across)");
        var across = cut.Find(".mussel-cross-across");
        return (Number(across, "x1"), Number(cross, "y1"), Number(across, "x2"), Number(cross, "y2"));
    }

    private static double Number(IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);

    private IRenderedComponent<MusselChartView> RenderChart(Model model) => Render<MusselChartView>(model.Apply);

    private IRenderedComponent<MusselStateTimelineView<StateItem>> RenderTimeline(Action<ChartTimeRange>? selected, DateTime minimum, DateTime maximum) =>
        Render<MusselStateTimelineView<StateItem>>(parameters =>
        {
            parameters
                .Add(static p => p.Items, [new StateItem(null, minimum, "x")])
                .Add(static p => p.Start, static x => x.Start)
                .Add(static p => p.State, static x => x.State)
                .Add(static p => p.Minimum, minimum)
                .Add(static p => p.Maximum, maximum)
                .Add(static p => p.TimeZone, TimeZoneInfo.Utc);
            if (selected is not null)
            {
                parameters.Add(static p => p.TimeRangeSelected, selected);
            }
        });

    private sealed class Model
    {
        public Sample[] Items { get; set; } = Samples();

        public bool Enabled { get; set; } = true;

        public ChartOrientation Orientation { get; set; }

        public ChartStackMode StackMode { get; set; }

        public string? StackGroup { get; set; }

        public bool PrimaryVisible { get; set; } = true;

        public bool Declared { get; set; } = true;

        public bool Secondary { get; set; }

        public bool SecondaryVisible { get; set; } = true;

        public double? SecondaryMaximum { get; set; } = 1000;

        public string? SecondaryLabelFormat { get; set; } = "F6";

        public ChartTickAlignment TickAlignment { get; set; }

        public double? Minimum { get; set; } = 0;

        public double? Maximum { get; set; } = 100;

        public double? SoftMinimum { get; set; }

        public double? SoftMaximum { get; set; }

        public bool? IncludeZero { get; set; }

        public bool NiceRange { get; set; } = true;

        public ChartScaleDistribution ScaleDistribution { get; set; }

        public string? LabelFormat { get; set; } = "F6";

        public string? Title { get; set; }

        public IReadOnlyList<ChartThreshold>? Thresholds { get; set; }

        public IReadOnlyList<ChartAnnotation>? Annotations { get; set; }

        public Action<ChartTimeRange>? Selected { get; set; }

        public void Apply(ComponentParameterCollectionBuilder<MusselChartView> parameters)
        {
            parameters
                .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
                .Add(static p => p.Culture, CultureInfo.InvariantCulture)
                .Add(static p => p.ValueZoomEnabled, Enabled)
                .Add(static p => p.Orientation, Orientation)
                .Add(static p => p.StackMode, StackMode)
                .Add(static p => p.Thresholds, Thresholds)
                .Add(static p => p.ThresholdsMode, ChartThresholdsMode.Lines)
                .Add(static p => p.Annotations, Annotations)
                .Add(static p => p.ChildContent, Content);
            if (Selected is not null)
            {
                parameters.Add(static p => p.TimeRangeSelected, Selected);
            }
        }

        private void Content(RenderTreeBuilder builder)
        {
            builder.OpenComponent<DateTimeAxis>(0);
            builder.AddAttribute(1, nameof(DateTimeAxis.Minimum), Start);
            builder.AddAttribute(2, nameof(DateTimeAxis.Maximum), Start.AddMinutes(1));
            builder.CloseComponent();
            if (Declared)
            {
                builder.OpenComponent<NumericAxis>(3);
                builder.AddAttribute(4, nameof(NumericAxis.Minimum), Minimum);
                builder.AddAttribute(5, nameof(NumericAxis.Maximum), Maximum);
                builder.AddAttribute(6, nameof(NumericAxis.SoftMinimum), SoftMinimum);
                builder.AddAttribute(7, nameof(NumericAxis.SoftMaximum), SoftMaximum);
                builder.AddAttribute(8, nameof(NumericAxis.IncludeZero), IncludeZero);
                builder.AddAttribute(9, nameof(NumericAxis.NiceRange), NiceRange);
                builder.AddAttribute(10, nameof(NumericAxis.ScaleDistribution), ScaleDistribution);
                builder.AddAttribute(11, nameof(NumericAxis.LabelFormat), LabelFormat);
                builder.AddAttribute(12, nameof(NumericAxis.Title), Title);
                builder.CloseComponent();
            }

            builder.OpenComponent<AreaSeries<Sample>>(13);
            builder.AddAttribute(14, nameof(AreaSeries<>.Items), Items);
            builder.AddAttribute(15, nameof(AreaSeries<>.X), (Func<Sample, DateTime>)(static x => x.Time));
            builder.AddAttribute(16, nameof(AreaSeries<>.Y), (Func<Sample, double>)(static x => x.Value));
            builder.AddAttribute(17, nameof(AreaSeries<>.StackGroup), StackGroup);
            builder.AddAttribute(18, nameof(AreaSeries<>.IsVisible), PrimaryVisible);
            builder.CloseComponent();
            if (!Secondary)
            {
                return;
            }

            builder.OpenComponent<SecondaryNumericAxis>(19);
            builder.AddAttribute(20, nameof(SecondaryNumericAxis.Minimum), (double?)0);
            builder.AddAttribute(21, nameof(SecondaryNumericAxis.Maximum), SecondaryMaximum);
            builder.AddAttribute(22, nameof(SecondaryNumericAxis.TickAlignment), TickAlignment);
            builder.AddAttribute(23, nameof(SecondaryNumericAxis.LabelFormat), SecondaryLabelFormat);
            builder.CloseComponent();
            builder.OpenComponent<LineSeries<Sample>>(24);
            builder.AddAttribute(25, nameof(LineSeries<>.Items), Items);
            builder.AddAttribute(26, nameof(LineSeries<>.X), (Func<Sample, DateTime>)(static x => x.Time));
            builder.AddAttribute(27, nameof(LineSeries<>.Y), (Func<Sample, double>)(static x => x.Value * 10));
            builder.AddAttribute(28, nameof(LineSeries<>.YAxis), ChartAxisTarget.Secondary);
            builder.AddAttribute(29, nameof(LineSeries<>.IsVisible), SecondaryVisible);
            builder.CloseComponent();
        }
    }
}
