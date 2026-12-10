namespace MusselChart;

using AngleSharp.Dom;

using Microsoft.AspNetCore.Components;

public sealed class MusselChartSecondaryAxisTests : BunitContext
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly Sample[] Rising = [new(Start, 0), new(Start.AddSeconds(1), 100, 1)];

    private static readonly Sample[] Falling = [new(Start, 0, 1), new(Start.AddSeconds(1), 100, 0.5)];

    public MusselChartSecondaryAxisTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void SeriesOfTheSecondAxisAreDrawnOnTheScaleOfThatAxis()
    {
        var cut = RenderPair(Rising);

        var plots = cut.FindAll(".mussel-plot");
        Assert.Equal([null, "secondary"], plots.Select(static x => x.GetAttribute("data-axis")));
        Assert.Equal("M0,0 1,1", plots[1].QuerySelector(".mussel-stroke path")!.GetAttribute("d"));
        Assert.Equal(Transform(plots[0], 1, 100).Y, Transform(plots[1], 1, 1).Y, 0.01);
        Assert.Equal(Transform(plots[0], 0, 0).Y, Transform(plots[1], 0, 0).Y, 0.01);
    }

    [Fact]
    public void TheSecondAxisPutsItsTicksAtTheHeightsOfTheTicksOfTheValueAxis()
    {
        Sample[] items = [new(Start, 0), new(Start.AddSeconds(1), 100, 3)];

        var cut = RenderPair(items);

        var primary = PrimaryLabels(cut);
        var secondary = SecondaryLabels(cut);
        Assert.Equal(["0", "20", "40", "60", "80", "100"], primary.Select(static x => x.TextContent));
        Assert.Equal(["0", "1", "2", "3", "4", "5"], secondary.Select(static x => x.TextContent));
        Assert.Equal(primary.Select(static x => x.GetAttribute("y")), secondary.Select(static x => x.GetAttribute("y")));
        Assert.All(secondary, static x => Assert.Equal("start", x.GetAttribute("text-anchor")));
        Assert.True(Number(secondary[0], "x") > Number(cut.Find(".mussel-grid line"), "x2"));
    }

    [Fact]
    public void FixedEndsOfTheSecondAxisAcrossZeroOnAThirdStepKeepPlainLabels()
    {
        Sample[] items = [new(Start, 0, -1), new(Start.AddSeconds(1), 90, 2)];

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Culture, CultureInfo.GetCultureInfo("en-US"))
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.Minimum, 0).Add(static p => p.Maximum, 90).Add(static p => p.MaxLabelCount, 10))
            .AddChildContent<SecondaryNumericAxis>(static axis => axis.Add(static p => p.Minimum, -1).Add(static p => p.Maximum, 2))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, items, static x => x.Value, ChartAxisTarget.Primary))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, items, static x => x.Other, ChartAxisTarget.Secondary)));

        Assert.Equal(["0", "10", "20", "30", "40", "50", "60", "70", "80", "90"], PrimaryLabels(cut).Select(static x => x.TextContent));
        Assert.Equal(["-1", "-0.67", "-0.33", "0", "0.33", "0.67", "1", "1.33", "1.67", "2"], SecondaryLabels(cut).Select(static x => x.TextContent));
    }

    [Fact]
    public void EachAxisIncludesZeroOnlyForItsOwnBarsAndAreas()
    {
        Sample[] items = [new(Start, 50, 5), new(Start.AddSeconds(1), 60, 10)];

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, items, static x => x.Value, ChartAxisTarget.Primary))
            .AddChildContent<BarSeries<Sample>>(series => Bar(series, items, static x => x.Other, ChartAxisTarget.Secondary)));

        Assert.Equal(["50", "52", "54", "56", "58", "60"], PrimaryLabels(cut).Select(static x => x.TextContent));
        Assert.Equal(["0", "2", "4", "6", "8", "10"], SecondaryLabels(cut).Select(static x => x.TextContent));
    }

    [Fact]
    public void IndependentTicksTakeTheirOwnStepsWithShortMarksAtTheEdge()
    {
        Sample[] items = [new(Start, 0), new(Start.AddSeconds(1), 100, 3)];

        var cut = RenderPair(items, ChartTickAlignment.Independent);

        var labels = SecondaryLabels(cut);
        Assert.Equal(["0", "1", "2", "3"], labels.Select(static x => x.TextContent));
        var right = Number(cut.Find(".mussel-grid line"), "x2");
        var marks = cut.FindAll(".mussel-grid line").Where(x => Math.Abs(Number(x, "x1") - (right - 4)) < 0.01).ToList();
        Assert.Equal(labels.Select(static x => x.GetAttribute("y")), marks.Select(static x => x.GetAttribute("y1")));
        Assert.All(marks, x => Assert.Equal(right, Number(x, "x2")));
        Assert.Equal(6 + 4, cut.FindAll(".mussel-grid line").Count);
    }

    [Fact]
    public void StacksStayWithinTheirAxis()
    {
        Sample[] items = [new(Start, 3, 4), new(Start.AddSeconds(1), 3, 4)];

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<BarSeries<Sample>>(series => Bar(series, items, static x => x.Value, ChartAxisTarget.Primary).Add(static p => p.StackGroup, "s"))
            .AddChildContent<BarSeries<Sample>>(series => Bar(series, items, static x => x.Other, ChartAxisTarget.Secondary).Add(static p => p.StackGroup, "s")));

        var groups = cut.FindAll(".mussel-bars");
        Assert.NotEqual(groups[0].GetAttribute("data-offset"), groups[1].GetAttribute("data-offset"));
        Assert.All(groups[1].QuerySelectorAll("rect"), static x => Assert.Equal(("-4", "4"), (x.GetAttribute("y"), x.GetAttribute("height"))));
    }

    [Fact]
    public void BarsOfBothAxesShareTheSlotsOfAColumn()
    {
        Sample[] items = [new(Start, 3, 4), new(Start.AddSeconds(1), 5, 6)];

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<BarSeries<Sample>>(series => Bar(series, items, static x => x.Value, ChartAxisTarget.Primary))
            .AddChildContent<BarSeries<Sample>>(series => Bar(series, items, static x => x.Other, ChartAxisTarget.Secondary)));

        var offsets = cut.FindAll(".mussel-bars").Select(static x => Number(x, "data-offset")).ToList();
        Assert.True(offsets[0] < 0);
        Assert.Equal(-offsets[0], offsets[1], 6);
    }

    [Fact]
    public void ThresholdsAreDrawnOnTheScaleOfTheirAxis()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Thresholds, [new ChartThreshold { Value = 50 }, new ChartThreshold { Value = 0.5, YAxis = ChartAxisTarget.Secondary }])
            .Add(static p => p.ThresholdsMode, ChartThresholdsMode.Lines | ChartThresholdsMode.Bands)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Rising, static x => x.Value, ChartAxisTarget.Primary))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Rising, static x => x.Other, ChartAxisTarget.Secondary)));

        var lines = cut.FindAll(".mussel-threshold");
        Assert.Equal(["114", "114"], lines.Select(static x => x.GetAttribute("y1")));
        var bands = cut.FindAll(".mussel-band");
        Assert.Equal(["106", "106"], bands.Select(static x => x.GetAttribute("height")));
    }

    [Fact]
    public void ASecondaryThresholdWithoutASecondAxisUsesTheValueAxis()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Thresholds, [new ChartThreshold { Value = 50, YAxis = ChartAxisTarget.Secondary }])
            .Add(static p => p.ThresholdsMode, ChartThresholdsMode.Lines)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Rising, static x => x.Value, ChartAxisTarget.Primary)));

        Assert.Equal("114", cut.Find(".mussel-threshold").GetAttribute("y1"));
    }

    [Fact]
    public void ASeriesWithoutAFormatTakesTheFormatOfItsOwnAxis()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.LegendMode, ChartLegendMode.Table)
            .Add(static p => p.LegendValues, ChartLegendValues.Last)
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.LabelFormat, "{0:N0} °C"))
            .AddChildContent<SecondaryNumericAxis>(static axis => axis.Add(static p => p.LabelFormat, "{0:N1}%"))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Rising, static x => x.Value, ChartAxisTarget.Primary))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Rising, static x => x.Other, ChartAxisTarget.Secondary)));

        Assert.Equal(["{0:N0} °C", "{0:N1}%"], cut.FindAll(".mussel-series").Select(static x => x.GetAttribute("data-format")));
        Assert.Equal(["100 °C", "1.0%"], cut.FindAll(".mussel-legend-row td:last-child").Select(static x => x.TextContent));
        Assert.Equal("1.0%", SecondaryLabels(cut)[^1].TextContent);
    }

    [Fact]
    public void EachAxisLabelsPercentagesOnlyForItsOwnFullStacks()
    {
        Sample[] stack = [new(Start, 1, 3), new(Start.AddSeconds(1), 1, 3)];
        Sample[] line = [new(Start, 10), new(Start.AddSeconds(1), 20)];

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.StackMode, ChartStackMode.Percent)
            .AddChildContent<AreaSeries<Sample>>(series => series
                .Add(static p => p.Items, stack)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.StackGroup, "p"))
            .AddChildContent<AreaSeries<Sample>>(series => series
                .Add(static p => p.Items, stack)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Other)
                .Add(static p => p.StackGroup, "p"))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, line, static x => x.Value, ChartAxisTarget.Secondary)));

        Assert.Equal(["0%", "20%", "40%", "60%", "80%", "100%"], PrimaryLabels(cut).Select(static x => x.TextContent));
        Assert.Equal(["10", "12", "14", "16", "18", "20"], SecondaryLabels(cut).Select(static x => x.TextContent));
    }

    [Fact]
    public void AnAxisWithoutVisibleSeriesIsNotDrawn()
    {
        AssertOneAxis(Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Rising, static x => x.Value, ChartAxisTarget.Primary))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Rising, static x => x.Other, ChartAxisTarget.Secondary).Add(static p => p.IsVisible, false))));
        AssertOneAxis(Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<SecondaryNumericAxis>(static axis => axis.Add(static p => p.Minimum, 0))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Rising, static x => x.Value, ChartAxisTarget.Primary))));

        static void AssertOneAxis(IRenderedComponent<MusselChartView> cut)
        {
            Assert.Empty(cut.FindAll(".mussel-axis[data-axis]"));
            Assert.Equal("632", cut.Find(".mussel-grid line").GetAttribute("x2"));
            Assert.Single(cut.FindAll(".mussel-plot"));
        }
    }

    [Fact]
    public void ThePlotTakesBackTheRoomOfTheSecondAxisWhenTheAxisGoes()
    {
        var cut = Render<MusselChartView>(parameters => parameters.Add(static p => p.TimeZone, TimeZoneInfo.Utc).Add(static p => p.ChildContent, Children(ChartAxisTarget.Secondary, false)));
        var narrowed = PlotRight(cut);
        Assert.True(narrowed < 632, $"{narrowed}");

        cut.Render(parameters => parameters.Add(static p => p.ChildContent, Children(ChartAxisTarget.Primary, false)));
        Assert.Equal(632, PlotRight(cut));

        cut.Render(parameters => parameters.Add(static p => p.ChildContent, Children(ChartAxisTarget.Secondary, false)));
        Assert.Equal(narrowed, PlotRight(cut));

        cut.Render(parameters => parameters.Add(static p => p.ChildContent, Children(null, false)));
        Assert.Equal(632, PlotRight(cut));

        cut.Render(parameters => parameters.Add(static p => p.ChildContent, Children(ChartAxisTarget.Secondary, true)));
        Assert.Equal(narrowed, PlotRight(cut));

        cut.Render(parameters => parameters.Add(static p => p.ChildContent, Children(null, false)));
        Assert.Equal(632, PlotRight(cut));
        Assert.Empty(cut.FindAll(".mussel-axis[data-axis]"));

        static RenderFragment Children(ChartAxisTarget? second, bool axis) => builder =>
        {
            if (axis)
            {
                builder.OpenComponent<SecondaryNumericAxis>(0);
                builder.CloseComponent();
            }

            builder.OpenComponent<LineSeries<Sample>>(1);
            builder.AddAttribute(2, nameof(LineSeries<>.Items), Falling);
            builder.AddAttribute(3, nameof(LineSeries<>.X), (Func<Sample, DateTime>)(static x => x.Time));
            builder.AddAttribute(4, nameof(LineSeries<>.Y), (Func<Sample, double>)(static x => x.Value));
            builder.CloseComponent();
            if (second is { } target)
            {
                builder.OpenComponent<LineSeries<Sample>>(5);
                builder.AddAttribute(6, nameof(LineSeries<>.Items), Falling);
                builder.AddAttribute(7, nameof(LineSeries<>.X), (Func<Sample, DateTime>)(static x => x.Time));
                builder.AddAttribute(8, nameof(LineSeries<>.Y), (Func<Sample, double>)(static x => x.Other));
                builder.AddAttribute(9, nameof(LineSeries<>.YAxis), target);
                builder.CloseComponent();
            }
        };

        static double PlotRight(IRenderedComponent<MusselChartView> chart) => Number(chart.Find(".mussel-grid line"), "x2");
    }

    [Fact]
    public void WithoutVisibleSeriesOnTheValueAxisTheGridComesFromTheSecondAxis()
    {
        Sample[] items = [new(Start, 0), new(Start.AddSeconds(1), 100, 3)];

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Thresholds, [new ChartThreshold { Value = 50 }])
            .Add(static p => p.ThresholdsMode, ChartThresholdsMode.Lines)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, items, static x => x.Value, ChartAxisTarget.Primary).Add(static p => p.IsVisible, false))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, items, static x => x.Other, ChartAxisTarget.Secondary)));

        var labels = SecondaryLabels(cut);
        Assert.Empty(PrimaryLabels(cut));
        Assert.Equal(["0", "1", "2", "3"], labels.Select(static x => x.TextContent));
        Assert.Equal(labels.Select(static x => x.GetAttribute("y")), cut.FindAll(".mussel-grid line").Select(static x => x.GetAttribute("y1")));
        Assert.Equal("8", cut.Find(".mussel-grid line").GetAttribute("x1"));
        Assert.Empty(cut.FindAll(".mussel-threshold"));
    }

    [Fact]
    public void SeriesKeepTheirOrderAcrossThePlotsOfTheAxes()
    {
        var cut = RenderThree();

        var plots = cut.FindAll(".mussel-plot");
        Assert.Equal([null, "secondary", null], plots.Select(static x => x.GetAttribute("data-axis")));
        Assert.Equal(["a", "b", "c"], plots.Select(static x => x.QuerySelector(".mussel-series")!.GetAttribute("data-title")));
    }

    [Fact]
    public void TheLegendListsTheSeriesOfTheSecondAxisInASectionOnTheRight()
    {
        var cut = RenderThree();

        var sections = cut.FindAll(".mussel-legend > .mussel-legend-section");
        Assert.Equal([false, true], sections.Select(static x => x.ClassList.Contains("mussel-legend-right")));
        Assert.Equal(["a", "c"], sections[0].QuerySelectorAll(".mussel-legend-item").Select(static x => x.TextContent.Trim()));
        Assert.Equal(["b"], sections[1].QuerySelectorAll(".mussel-legend-item").Select(static x => x.TextContent.Trim()));
    }

    [Fact]
    public void TheLegendOfOneAxisHasOneSection()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Rising, static x => x.Value, ChartAxisTarget.Primary, "a"))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Rising, static x => x.Other, ChartAxisTarget.Primary, "b")));

        var section = Assert.Single(cut.FindAll(".mussel-legend > .mussel-legend-section"));
        Assert.False(section.ClassList.Contains("mussel-legend-right"));
        Assert.Equal(2, section.QuerySelectorAll(".mussel-legend-item").Length);
        Assert.Null(cut.Find("svg").GetAttribute("data-secondary-value-base"));
    }

    [Fact]
    public void PointsOfTheSecondAxisSitOnItsScaleWithAPlotForTheScript()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Rising, static x => x.Value, ChartAxisTarget.Primary))
            .AddChildContent<ScatterSeries<Sample>>(series => series
                .Add(static p => p.Items, Falling)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Other)
                .Add(static p => p.YAxis, ChartAxisTarget.Secondary)));

        var plot = cut.Find(".mussel-plot[data-axis='secondary']");
        var markers = cut.Find(".mussel-markers");
        var origin = markers.GetAttribute("transform")!;
        Assert.Empty(plot.Children);
        Assert.Equal("secondary", markers.ParentElement!.GetAttribute("data-axis"));
        Assert.All(cut.FindAll(".mussel-markers circle"), marker =>
        {
            var (x, y) = Transform(plot, Number(marker, "data-x"), Number(marker, "data-y"));
            var (cx, cy) = Translate(origin, Number(marker, "cx"), Number(marker, "cy"));
            Assert.Equal(x, cx, 0.01);
            Assert.Equal(y, cy, 0.01);
        });
        var top = Transform(cut.Find(".mussel-plot:not([data-axis])"), 1, 100).Y;
        Assert.Contains(cut.FindAll(".mussel-markers circle"), marker => Math.Abs(Translate(origin, 0, Number(marker, "cy")).Y - top) < 0.01);
    }

    [Fact]
    public void DataLabelsOfTheSecondAxisArePlacedOnItsScale()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.Last)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Falling, static x => x.Value, ChartAxisTarget.Primary))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Falling, static x => x.Other, ChartAxisTarget.Secondary)));

        var group = cut.Find(".mussel-data-labels[data-axis='secondary']");
        var plot = cut.Find(".mussel-plot[data-axis='secondary']");
        var origin = group.GetAttribute("transform")!;
        var label = group.QuerySelector("text")!;
        Assert.Equal("0.5", label.TextContent);
        Assert.Equal(Transform(plot, 0, 0).Y, Translate(origin, 0, 0).Y, 0.01);
        var (pointX, pointY) = Transform(plot, 1, 0);
        var (x, y) = Translate(origin, Number(label, "x"), Number(label, "y"));
        Assert.True(y < pointY);
        Assert.True(Math.Abs(x - pointX) < 20);
    }

    [Fact]
    public void TheLivePointOfTheSecondAxisSitsOnItsLine()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Falling, static x => x.Value, ChartAxisTarget.Primary))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Falling, static x => x.Other, ChartAxisTarget.Secondary).Add(static p => p.LiveIndicatorVisible, true)));

        var (x, y) = Transform(cut.Find(".mussel-plot[data-axis='secondary']"), 1, 0);
        var live = cut.Find(".mussel-live circle:not(.mussel-live-ring)");
        Assert.Equal(x, Number(live, "cx"), 0.06);
        Assert.Equal(y, Number(live, "cy"), 0.06);
    }

    [Fact]
    public void EachAxisKeepsItsOwnValueBase()
    {
        Sample[] items = [new(Start, 1000000000), new(Start.AddSeconds(1), 1000000100, 1)];

        var cut = RenderPair(items);

        var svg = cut.Find("svg");
        Assert.Equal("1000000000", svg.GetAttribute("data-value-base"));
        Assert.Equal("0", svg.GetAttribute("data-secondary-value-base"));
        Assert.Equal("M0,0 1,100", cut.Find(".mussel-plot:not([data-axis]) .mussel-stroke path").GetAttribute("d"));
        Assert.Equal("M0,0 1,1", cut.Find(".mussel-plot[data-axis='secondary'] .mussel-stroke path").GetAttribute("d"));
    }

    [Fact]
    public void TheSecondAxisOfAHorizontalChartIsAtTheTop()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Orientation, ChartOrientation.Horizontal)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Rising, static x => x.Value, ChartAxisTarget.Primary))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Rising, static x => x.Other, ChartAxisTarget.Secondary)));

        var primary = cut.FindAll(".mussel-axis:not([data-axis]) text[text-anchor='middle']");
        var secondary = SecondaryLabels(cut);
        Assert.All(secondary, static x => Assert.Equal(("14", "middle"), (x.GetAttribute("y"), x.GetAttribute("text-anchor"))));
        Assert.Equal(primary.Select(static x => x.GetAttribute("x")), secondary.Select(static x => x.GetAttribute("x")));
        Assert.Equal("20", cut.Find(".mussel-cross").GetAttribute("y1"));
    }

    private static ComponentParameterCollectionBuilder<LineSeries<Sample>> Line(ComponentParameterCollectionBuilder<LineSeries<Sample>> series, Sample[] items, Func<Sample, double> y, ChartAxisTarget axis, string? title = null) =>
        series
            .Add(static p => p.Items, items)
            .Add(static p => p.X, static x => x.Time)
            .Add(static p => p.Y, y)
            .Add(static p => p.YAxis, axis)
            .Add(static p => p.Title, title ?? axis.ToString());

    private static ComponentParameterCollectionBuilder<BarSeries<Sample>> Bar(ComponentParameterCollectionBuilder<BarSeries<Sample>> series, Sample[] items, Func<Sample, double> y, ChartAxisTarget axis) =>
        series
            .Add(static p => p.Items, items)
            .Add(static p => p.X, static x => x.Time)
            .Add(static p => p.Y, y)
            .Add(static p => p.YAxis, axis)
            .Add(static p => p.Title, axis.ToString());

    private static IReadOnlyList<IElement> PrimaryLabels(IRenderedComponent<MusselChartView> cut) => cut.FindAll(".mussel-axis:not([data-axis]) text[text-anchor='end']");

    private static IReadOnlyList<IElement> SecondaryLabels(IRenderedComponent<MusselChartView> cut) => cut.FindAll(".mussel-axis[data-axis='secondary'] text");

    private static (double X, double Y) Transform(IElement plot, double x, double y)
    {
        var m = plot.GetAttribute("transform")!["matrix(".Length..^1].Split(' ').Select(static v => Double.Parse(v, CultureInfo.InvariantCulture)).ToArray();
        return ((m[0] * x) + (m[2] * y) + m[4], (m[1] * x) + (m[3] * y) + m[5]);
    }

    private static (double X, double Y) Translate(string transform, double x, double y)
    {
        var t = transform["translate(".Length..^1].Split(' ').Select(static v => Double.Parse(v, CultureInfo.InvariantCulture)).ToArray();
        return (x + t[0], y + t[1]);
    }

    private static double Number(IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);

    private IRenderedComponent<MusselChartView> RenderPair(Sample[] items, ChartTickAlignment? alignment = null) =>
        Render<MusselChartView>(parameters =>
        {
            parameters
                .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
                .AddChildContent<LineSeries<Sample>>(series => Line(series, items, static x => x.Value, ChartAxisTarget.Primary))
                .AddChildContent<LineSeries<Sample>>(series => Line(series, items, static x => x.Other, ChartAxisTarget.Secondary));
            if (alignment is { } value)
            {
                parameters.AddChildContent<SecondaryNumericAxis>(axis => axis.Add(static p => p.TickAlignment, value));
            }
        });

    private IRenderedComponent<MusselChartView> RenderThree() =>
        Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Rising, static x => x.Value, ChartAxisTarget.Primary, "a"))
            .AddChildContent<AreaSeries<Sample>>(series => series
                .Add(static p => p.Items, Rising)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Other)
                .Add(static p => p.YAxis, ChartAxisTarget.Secondary)
                .Add(static p => p.Title, "b"))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Rising, static x => x.Value, ChartAxisTarget.Primary, "c")));
}
