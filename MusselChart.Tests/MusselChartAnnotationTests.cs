namespace MusselChart;

using AngleSharp.Dom;

using MusselChart.Internal;

public sealed class MusselChartAnnotationTests : BunitContext
{
    private const string LongLabel = "Planned maintenance of the primary database";

    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public MusselChartAnnotationTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void AReferenceLineIsADashedLineAcrossThePlotWithItsLabelAboveTheRightEnd()
    {
        var cut = RenderTime(Samples(10), [new ChartReferenceLine { Value = 50, Label = "Target" }], thresholds: [new ChartThreshold { Value = 50 }]);

        var threshold = cut.Find(".mussel-threshold");
        var line = cut.Find(".mussel-annotation-line");
        Assert.Equal(threshold.GetAttribute("y1"), line.GetAttribute("y1"));
        Assert.Equal(threshold.GetAttribute("y1"), line.GetAttribute("y2"));
        Assert.Equal(threshold.GetAttribute("x1"), line.GetAttribute("x1"));
        Assert.Equal(threshold.GetAttribute("x2"), line.GetAttribute("x2"));
        Assert.Equal("4 4", line.GetAttribute("stroke-dasharray"));
        Assert.Null(line.GetAttribute("stroke"));

        var label = cut.Find(".mussel-annotation-label");
        Assert.Equal("Target", label.TextContent);
        Assert.Equal("end", label.GetAttribute("text-anchor"));
        Assert.Equal(threshold.GetAttribute("x2"), label.GetAttribute("x"));
        Assert.Equal(Number(threshold, "y1") - 4, Number(label, "y"), 1);
        Assert.Null(label.GetAttribute("fill"));
    }

    [Fact]
    public void AColorPaintsTheLineTheBandAndTheirLabels()
    {
        var cut = RenderTime(Samples(10), [new ChartReferenceLine { Value = 50, Label = "Target", Color = "#8F3BB8" }, new ChartReferenceBand { Start = 10, End = 20, Label = "Normal", Color = "#3B8FB8" }]);

        Assert.Equal("#8F3BB8", cut.Find(".mussel-annotation-line").GetAttribute("stroke"));
        Assert.Equal("#3B8FB8", cut.Find(".mussel-annotation-band").GetAttribute("fill"));
        Assert.Equal(["#3B8FB8", "#8F3BB8"], cut.FindAll(".mussel-annotation-label").Select(static x => x.GetAttribute("fill")).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(new double[] { }, null)]
    [InlineData(new[] { 2d }, "2")]
    [InlineData(new[] { 8d, 2d, 1d, 2d }, "8 2 1 2")]
    [InlineData(new[] { 3d, -1d }, "3 0")]
    [InlineData(new[] { Double.NaN, 2d, Double.PositiveInfinity }, "0 2 0")]
    [InlineData(new[] { 0d, -2d }, null)]
    public void TheDashPatternIsInPixelsOfTheOnePixelLine(double[] pattern, string? expected)
    {
        var cut = RenderTime(Samples(10), [new ChartReferenceLine { Value = 5, DashPattern = pattern }]);

        Assert.Equal(expected, cut.Find(".mussel-annotation-line").GetAttribute("stroke-dasharray"));
    }

    [Fact]
    public void ValueAnnotationsWidenTheAutomaticRange()
    {
        var cut = RenderTime(Samples(10), [new ChartReferenceLine { Value = 80 }, new ChartReferenceBand { Start = -20, End = -10 }]);

        Assert.Single(cut.FindAll(".mussel-annotation-line"));
        Assert.Single(cut.FindAll(".mussel-annotation-band"));
        var labels = cut.FindAll(".mussel-axis text[text-anchor='end']").Select(static x => Double.Parse(x.TextContent, CultureInfo.InvariantCulture)).ToList();
        Assert.True(labels.Max() >= 80);
        Assert.True(labels.Min() <= -20);
    }

    [Fact]
    public void AFixedRangeKeepsTheAnnotationsOutside()
    {
        var cut = RenderTime(Samples(10), [new ChartReferenceLine { Value = 200, Label = "Far" }], axis: static axis => axis.Add(static p => p.Minimum, 0).Add(static p => p.Maximum, 100));

        Assert.Empty(cut.FindAll(".mussel-annotation-line"));
        Assert.Empty(cut.FindAll(".mussel-annotation-label"));
    }

    [Fact]
    public void AnnotationsWithoutFiniteValuesAreNeitherDrawnNorInTheRange()
    {
        var plain = RenderTime(Samples(10), []);
        var cut = RenderTime(Samples(10), [new ChartReferenceLine { Label = "None" }, new ChartReferenceBand { Start = 1000, Label = "Half" }, new ChartReferenceLine { Value = Double.PositiveInfinity }]);

        Assert.Empty(cut.FindAll(".mussel-annotation-line, .mussel-annotation-band, .mussel-annotation-label"));
        Assert.Equal(plain.Find(".mussel-plot").GetAttribute("transform"), cut.Find(".mussel-plot").GetAttribute("transform"));
    }

    [Fact]
    public void ABandIsCutToTheScaleWithItsLabelInsideTheTopLeft()
    {
        var cut = RenderTime(
            Samples(10),
            [new ChartReferenceBand { Start = 200, End = 80, Label = "High" }],
            thresholds: [new ChartThreshold { Value = 80 }, new ChartThreshold { Value = 100 }],
            axis: static axis => axis.Add(static p => p.Minimum, 0).Add(static p => p.Maximum, 100));

        var lines = cut.FindAll(".mussel-threshold");
        var top = Number(lines[1], "y1");
        var bottom = Number(lines[0], "y1");
        var path = cut.Find(".mussel-annotation-band").GetAttribute("d")!;
        var parts = path[1..^1].Split('H', 'v', ',');
        Assert.Equal([lines[0].GetAttribute("x1"), lines[1].GetAttribute("y1"), lines[0].GetAttribute("x2"), parts[3], lines[0].GetAttribute("x1")], parts);
        Assert.Equal(bottom - top, Double.Parse(parts[3], CultureInfo.InvariantCulture), 0.15);

        var label = cut.Find(".mussel-annotation-label");
        Assert.Equal("start", label.GetAttribute("text-anchor"));
        Assert.Equal(Number(lines[0], "x1") + 4, Number(label, "x"), 1);
        Assert.Equal(top + 12, Number(label, "y"), 1);
    }

    [Fact]
    public void TheSecondaryAxisMapsItsAnnotations()
    {
        var items = Enumerable.Range(0, 10).Select(static x => new Sample(Start.AddSeconds(x), x, x * 100)).ToArray();

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Annotations, [new ChartReferenceLine { Value = 450, YAxis = ChartAxisTarget.Secondary }])
            .Add(static p => p.Thresholds, [new ChartThreshold { Value = 450, YAxis = ChartAxisTarget.Secondary }])
            .Add(static p => p.ThresholdsMode, ChartThresholdsMode.Lines)
            .AddChildContent<LineSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value))
            .AddChildContent<LineSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Other).Add(static p => p.YAxis, ChartAxisTarget.Secondary)));

        Assert.Equal(cut.Find(".mussel-threshold").GetAttribute("y1"), cut.Find(".mussel-annotation-line").GetAttribute("y1"));
    }

    [Fact]
    public void ASecondaryAnnotationWithoutASecondaryAxisFallsBackToThePrimary()
    {
        var cut = RenderTime(Samples(10), [new ChartReferenceLine { Value = 5, YAxis = ChartAxisTarget.Secondary }], thresholds: [new ChartThreshold { Value = 5 }]);

        Assert.Equal(cut.Find(".mussel-threshold").GetAttribute("y1"), cut.Find(".mussel-annotation-line").GetAttribute("y1"));
    }

    [Fact]
    public void ATimeLineSitsAtItsTimeInAGroupThatTakesOnlyThePositionScale()
    {
        var cut = RenderTime(Samples(10), [new ChartReferenceLine { Axis = ChartAnnotationAxis.X, Time = Start.AddSeconds(2), Label = "Deploy" }]);

        var plot = Matrix(cut.Find(".mussel-plot"));
        var groups = cut.FindAll(".mussel-annotations");
        Assert.Equal(2, groups.Count);
        var group = Matrix(groups[0]);
        Assert.Equal([plot[0], 0, 0, 1, plot[4], 0], group);
        Assert.Equal(groups[0].GetAttribute("transform"), groups[1].GetAttribute("transform"));
        Assert.Equal(1 / plot[0], Double.Parse(groups[1].GetAttribute("style")!["--mussel-inverse-x:".Length..], CultureInfo.InvariantCulture), 9);

        var line = cut.Find(".mussel-annotations .mussel-annotation-line");
        Assert.Equal("2", line.GetAttribute("x1"));
        Assert.Equal("2", line.GetAttribute("x2"));
        var clip = cut.FindAll("clipPath")[1].QuerySelector("rect")!;
        Assert.Equal(clip.GetAttribute("y"), line.GetAttribute("y1"));
        Assert.Equal(Number(clip, "y") + Number(clip, "height"), Number(line, "y2"), 1);

        var label = cut.Find(".mussel-annotations .mussel-annotation-label");
        Assert.Equal("Deploy", label.TextContent);
        Assert.Equal("translate:2px 0px", label.GetAttribute("style"));
        Assert.Equal("4", label.GetAttribute("x"));
        Assert.Equal("start", label.GetAttribute("text-anchor"));
        Assert.Equal(Number(line, "y1") + 12, Number(label, "y"), 1);
    }

    [Fact]
    public void ALineWithoutATimeIsNotDrawnOnATimeAxis()
    {
        var cut = RenderTime(Samples(10), [new ChartReferenceLine { Axis = ChartAnnotationAxis.X, Value = 2 }]);

        Assert.Empty(cut.FindAll(".mussel-annotations"));
        Assert.Single(cut.FindAll("clipPath"));
    }

    [Fact]
    public void PositionAnnotationsStayOutOfTheRange()
    {
        var plain = RenderTime(Samples(10), []);
        var cut = RenderTime(Samples(10), [new ChartReferenceLine { Axis = ChartAnnotationAxis.X, Time = Start.AddSeconds(100) }, new ChartReferenceLine { Axis = ChartAnnotationAxis.X, Value = 1000 }]);

        Assert.Empty(cut.FindAll(".mussel-annotation-line"));
        Assert.Equal(plain.Find(".mussel-plot").GetAttribute("transform"), cut.Find(".mussel-plot").GetAttribute("transform"));
    }

    [Fact]
    public void ANumericAxisPlacesTheAnnotationsByTheirNumberFromTheBase()
    {
        PointItem[] items = [new(100, 1), new(105, 3), new(110, 2)];

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Annotations, [new ChartReferenceLine { Axis = ChartAnnotationAxis.X, Value = 104.5, Time = Start }, new ChartReferenceBand { Axis = ChartAnnotationAxis.X, Start = 106, End = 108 }])
            .AddChildContent<LineSeries<PointItem>>(series => series.Add(static p => p.Items, items).Add(static p => p.XValue, static x => x.X).Add(static p => p.Y, static x => x.Y)));

        Assert.Equal("4.5", cut.Find(".mussel-annotations .mussel-annotation-line").GetAttribute("x1"));
        Assert.StartsWith("M6,", cut.Find(".mussel-annotations .mussel-annotation-band").GetAttribute("d"), StringComparison.Ordinal);
        Assert.Contains("H8V", cut.Find(".mussel-annotations .mussel-annotation-band").GetAttribute("d"), StringComparison.Ordinal);
    }

    [Fact]
    public void ACategoryAxisPlacesTheAnnotationsByTheIndex()
    {
        CategoryItem[] items = [new("A", 1), new("B", 3), new("C", 2)];

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Annotations, [new ChartReferenceLine { Axis = ChartAnnotationAxis.X, Value = 1, Label = "B" }])
            .AddChildContent<CategoryAxis>()
            .AddChildContent<LineSeries<CategoryItem>>(series => series.Add(static p => p.Items, items).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Value)));

        Assert.Equal("1", cut.Find(".mussel-annotations .mussel-annotation-line").GetAttribute("x1"));
    }

    [Fact]
    public void ACategoryAxisWithoutCategoriesDrawsNoPositionAnnotations()
    {
        var annotations = new ChartAnnotation[] { new ChartReferenceLine { Axis = ChartAnnotationAxis.X, Value = 0, Label = "Zero" }, new ChartReferenceBand { Axis = ChartAnnotationAxis.X, Start = -0.5, End = 0.5, Label = "Around" } };

        var empty = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Annotations, annotations)
            .AddChildContent<CategoryAxis>()
            .AddChildContent<LineSeries<CategoryItem>>(static series => series.Add(static p => p.Items, []).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Value)));
        var none = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Annotations, annotations)
            .AddChildContent<CategoryAxis>());

        Assert.Empty(empty.FindAll(".mussel-annotations"));
        Assert.Single(empty.FindAll("clipPath"));
        Assert.Empty(none.FindAll(".mussel-annotations"));

        var one = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Annotations, annotations)
            .AddChildContent<CategoryAxis>()
            .AddChildContent<LineSeries<CategoryItem>>(static series => series.Add(static p => p.Items, [new("A", 1)]).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Value)));
        Assert.Equal(["Around", "Zero"], one.FindAll(".mussel-annotations .mussel-annotation-label").Select(static x => x.TextContent).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(4, true)]
    [InlineData(7, true)]
    [InlineData(9, true)]
    public void ALineIsDrawnOnlyWhileTheWindowShowsIt(int second, bool shown)
    {
        var cut = RenderWindow(Samples(10), [new ChartReferenceLine { Axis = ChartAnnotationAxis.X, Time = Start.AddSeconds(second), Label = "Mark" }]);

        Assert.Equal(shown ? 1 : 0, cut.FindAll(".mussel-annotation-line").Count);
        Assert.Equal(shown ? 1 : 0, cut.FindAll(".mussel-annotation-label").Count);
    }

    [Fact]
    public void AScrollingWindowLeavesTheLinesAndTheirLabelsAsTheyAre()
    {
        var buffer = new ChartRingBuffer<Sample>(100);
        foreach (var item in Samples(10))
        {
            buffer.Push(item);
        }

        var cut = RenderWindow(buffer, [new ChartReferenceLine { Axis = ChartAnnotationAxis.X, Time = Start.AddSeconds(8), Label = "Deploy" }, new ChartReferenceBand { Axis = ChartAnnotationAxis.X, StartTime = Start.AddSeconds(7), EndTime = Start.AddSeconds(20), Label = "Rollout" }]);
        var before = Snapshot(cut);
        var transform = cut.Find(".mussel-annotations").GetAttribute("transform");

        buffer.Push(new Sample(Start.AddSeconds(10), 1));
        buffer.Push(new Sample(Start.AddSeconds(11), 1));
        cut.Render();

        Assert.Equal(before, Snapshot(cut));
        Assert.NotEqual(transform, cut.Find(".mussel-annotations").GetAttribute("transform"));
    }

    [Fact]
    public void ABandAcrossTheLeftEdgeMovesItsLabelToTheVisiblePartAndCutsItToTheVisibleWidth()
    {
        var cut = RenderWindow(Samples(10), [new ChartReferenceBand { Axis = ChartAnnotationAxis.X, StartTime = Start.AddSeconds(1), EndTime = Start.AddSeconds(4.5), Label = LongLabel }]);

        Assert.Equal("M1,", cut.Find(".mussel-annotation-band").GetAttribute("d")![..3]);
        var label = cut.Find(".mussel-annotation-label");
        Assert.Equal("translate:4px 0px", label.GetAttribute("style"));
        var scale = Matrix(cut.Find(".mussel-plot"))[0];
        Assert.Equal(ChartText.Truncate(LongLabel, 11, (0.5 * scale) - 8), label.TextContent);
        Assert.NotEqual(LongLabel, label.TextContent);
    }

    [Fact]
    public void ABandAcrossTheRightEdgeKeepsItsLabelAtItsStart()
    {
        var cut = RenderWindow(Samples(10), [new ChartReferenceBand { Axis = ChartAnnotationAxis.X, StartTime = Start.AddSeconds(8.5), EndTime = Start.AddSeconds(30), Label = LongLabel }]);

        var label = cut.Find(".mussel-annotation-label");
        Assert.Equal("translate:8.5px 0px", label.GetAttribute("style"));
        var scale = Matrix(cut.Find(".mussel-plot"))[0];
        Assert.Equal(ChartText.Truncate(LongLabel, 11, (0.5 * scale) - 8), label.TextContent);
    }

    [Fact]
    public void ABandOutsideTheWindowIsNotDrawn()
    {
        var cut = RenderWindow(Samples(10), [new ChartReferenceBand { Axis = ChartAnnotationAxis.X, StartTime = Start, EndTime = Start.AddSeconds(4), Label = "Before" }]);

        Assert.Empty(cut.FindAll(".mussel-annotation-band"));
        Assert.Empty(cut.FindAll(".mussel-annotation-label"));
    }

    [Fact]
    public void PositionAnnotationsAreCutAtThePlotEdges()
    {
        var cut = RenderWindow(Samples(10), [new ChartReferenceBand { Axis = ChartAnnotationAxis.X, StartTime = Start, EndTime = Start.AddSeconds(30) }]);

        var clips = cut.FindAll("clipPath");
        Assert.Equal(2, clips.Count);
        var rect = clips[1].QuerySelector("rect")!;
        var grid = cut.FindAll(".mussel-grid line");
        Assert.Equal(grid[0].GetAttribute("x1"), rect.GetAttribute("x"));
        Assert.Equal(Number(grid[0], "x2") - Number(grid[0], "x1"), Number(rect, "width"), 1);
        Assert.Equal($"url(#{clips[1].GetAttribute("id")})", cut.Find(".mussel-annotations").ParentElement!.GetAttribute("clip-path"));
    }

    [Fact]
    public void LineLabelsRunPastThePlotEdgesWhileLinesAndBandsAreCut()
    {
        var cut = RenderWindow(Samples(10), [new ChartReferenceLine { Axis = ChartAnnotationAxis.X, Time = Start.AddSeconds(9), Label = "Deploy" }, new ChartReferenceBand { Axis = ChartAnnotationAxis.X, StartTime = Start.AddSeconds(6), EndTime = Start.AddSeconds(7), Label = "Window" }]);

        var labels = cut.FindAll(".mussel-annotation-label");
        Assert.Equal(["Deploy", "Window"], labels.Select(static x => x.TextContent).Order(StringComparer.Ordinal));
        Assert.All(labels, static x => Assert.Null(x.Closest("[clip-path]")));
        Assert.Equal("translate:9px 0px", labels.Single(static x => x.TextContent == "Deploy").GetAttribute("style"));
        var clip = $"url(#{cut.FindAll("clipPath")[1].GetAttribute("id")})";
        Assert.Equal(clip, cut.Find(".mussel-annotation-line").Closest("[clip-path]")!.GetAttribute("clip-path"));
        Assert.Equal(clip, cut.Find(".mussel-annotation-band").Closest("[clip-path]")!.GetAttribute("clip-path"));
    }

    [Fact]
    public void AnEmptyTimeAxisKeepsThePositionAnnotationsNearTheOrigin()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Annotations, [new ChartReferenceLine { Axis = ChartAnnotationAxis.X, Time = Start.AddSeconds(30) }])
            .AddChildContent<DateTimeAxis>(static axis => axis.Add(static p => p.Minimum, Start).Add(static p => p.Maximum, Start.AddMinutes(1))));

        Assert.Equal("30", cut.Find(".mussel-annotation-line").GetAttribute("x1"));
        var group = Matrix(cut.Find(".mussel-annotations"));
        Assert.Equal(Number(cut.Find(".mussel-grid line"), "x1"), group[4], 1);
    }

    [Fact]
    public void AHorizontalChartTurnsTheAnnotationsWithTheAxes()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Orientation, ChartOrientation.Horizontal)
            .Add(static p => p.Annotations, [new ChartReferenceLine { Value = 5, Label = "Target" }, new ChartReferenceLine { Axis = ChartAnnotationAxis.X, Time = Start.AddSeconds(2), Label = "Deploy" }])
            .AddChildContent<LineSeries<Sample>>(series => series.Add(static p => p.Items, Samples(10)).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value)));

        var lines = cut.FindAll(".mussel-annotation-line");
        var value = lines.Single(static x => !x.ParentElement!.ClassList.Contains("mussel-annotations"));
        Assert.Equal(value.GetAttribute("x1"), value.GetAttribute("x2"));
        var labels = cut.FindAll(".mussel-annotation-label");
        var valueLabel = labels.Single(static x => x.TextContent == "Target");
        Assert.Equal(Number(value, "x1") + 4, Number(valueLabel, "x"), 1);
        Assert.Equal(Number(value, "y1") + 12, Number(valueLabel, "y"), 1);
        Assert.Equal("start", valueLabel.GetAttribute("text-anchor"));

        var plot = Matrix(cut.Find(".mussel-plot"));
        var groups = cut.FindAll(".mussel-annotations");
        Assert.Equal([1, 0, 0, plot[1], 0, plot[5]], Matrix(groups[0]));
        Assert.Equal(1 / plot[1], Double.Parse(groups[1].GetAttribute("style")!["--mussel-inverse-y:".Length..], CultureInfo.InvariantCulture), 9);
        var position = cut.Find(".mussel-annotations .mussel-annotation-line");
        Assert.Equal("2", position.GetAttribute("y1"));
        Assert.Equal("2", position.GetAttribute("y2"));
        var positionLabel = labels.Single(static x => x.TextContent == "Deploy");
        Assert.Equal("translate:0px 2px", positionLabel.GetAttribute("style"));
        Assert.Equal("-4", positionLabel.GetAttribute("y"));
        Assert.Equal("end", positionLabel.GetAttribute("text-anchor"));
        Assert.Equal(position.GetAttribute("x2"), positionLabel.GetAttribute("x"));
    }

    [Fact]
    public void BandsLieUnderTheGridAndLinesAndLabelsOverTheSeries()
    {
        var cut = RenderTime(
            Samples(10),
            [new ChartReferenceBand { Start = 2, End = 4, Label = "Low" }, new ChartReferenceLine { Value = 5, Label = "Mid" }, new ChartReferenceBand { Axis = ChartAnnotationAxis.X, StartTime = Start.AddSeconds(2), EndTime = Start.AddSeconds(4), Label = "Window" }, new ChartReferenceLine { Axis = ChartAnnotationAxis.X, Time = Start.AddSeconds(6), Label = "Deploy" }],
            thresholds: [new ChartThreshold { Value = 8 }]);

        var order = cut.FindAll(".mussel-grid, .mussel-plot, .mussel-threshold, .mussel-annotation-band, .mussel-annotation-line, .mussel-annotation-label").Select(static x => x.GetAttribute("class")!.Split(' ')[0]).ToList();
        var grid = order.IndexOf("mussel-grid");
        var plot = order.LastIndexOf("mussel-plot");
        var threshold = order.IndexOf("mussel-threshold");
        var bands = Indexes(order, "mussel-annotation-band");
        var lines = Indexes(order, "mussel-annotation-line");
        var labels = Indexes(order, "mussel-annotation-label");
        Assert.Equal(2, bands.Count);
        Assert.All(bands, x => Assert.True(x < grid));
        Assert.Equal(2, lines.Count);
        Assert.All(lines, x => Assert.True((x > plot) && (x > threshold)));
        Assert.Equal(4, labels.Count);
        Assert.All(labels, x => Assert.True(x > lines.Max()));
    }

    [Fact]
    public void ALineLeavingTheWindowTakesOnlyItsOwnLabel()
    {
        var buffer = new ChartRingBuffer<Sample>(100);
        foreach (var item in Samples(10))
        {
            buffer.Push(item);
        }

        var cut = RenderWindow(buffer, [new ChartReferenceLine { Axis = ChartAnnotationAxis.X, Time = Start.AddSeconds(5), Label = "First" }, new ChartReferenceLine { Axis = ChartAnnotationAxis.X, Time = Start.AddSeconds(8), Label = "Second" }]);
        Assert.Equal(2, cut.FindAll(".mussel-annotation-line").Count);

        buffer.Push(new Sample(Start.AddSeconds(10), 1));
        buffer.Push(new Sample(Start.AddSeconds(11), 1));
        cut.Render();

        var line = Assert.Single(cut.FindAll(".mussel-annotation-line"));
        Assert.Equal("8", line.GetAttribute("x1"));
        Assert.Equal("Second", Assert.Single(cut.FindAll(".mussel-annotation-label")).TextContent);
    }

    [Theory]
    [InlineData(ChartOrientation.Vertical)]
    [InlineData(ChartOrientation.Horizontal)]
    public void LabelledValueAnnotationsAreDrawnAgainOnTheNextRender(ChartOrientation orientation)
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Orientation, orientation)
            .Add(static p => p.Annotations, [new ChartReferenceLine { Value = 3, Label = "Target" }, new ChartReferenceBand { Start = 5, End = 7, Label = "Normal" }])
            .AddChildContent<LineSeries<Sample>>(series => series.Add(static p => p.Items, Samples(10)).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value)));
        var before = cut.FindAll(".mussel-annotation-band, .mussel-annotation-line, .mussel-annotation-label").Select(static x => x.OuterHtml).ToList();

        cut.Render();

        Assert.Equal(4, before.Count);
        Assert.Equal(before, cut.FindAll(".mussel-annotation-band, .mussel-annotation-line, .mussel-annotation-label").Select(static x => x.OuterHtml));
    }

    [Fact]
    public void LabelledValueAnnotationsStayThroughALegendToggle()
    {
        Sample[] items = [.. Enumerable.Range(0, 10).Select(static x => new Sample(Start.AddSeconds(x), x, x * 2))];
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.LegendToggleEnabled, true)
            .Add(static p => p.Annotations, [new ChartReferenceLine { Value = 3, Label = "Target" }, new ChartReferenceBand { Start = 5, End = 7, Label = "Normal" }])
            .AddChildContent<LineSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value).Add(static p => p.Title, "A"))
            .AddChildContent<LineSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Other).Add(static p => p.Title, "B")));

        cut.FindAll(".mussel-legend-item")[1].Click();

        Assert.Single(cut.FindAll(".mussel-series"));
        Assert.Equal(["Normal", "Target"], cut.FindAll(".mussel-annotation-label").Select(static x => x.TextContent).Order(StringComparer.Ordinal));

        cut.FindAll(".mussel-legend-item")[1].Click();

        Assert.Equal(2, cut.FindAll(".mussel-series").Count);
        Assert.Equal(["Normal", "Target"], cut.FindAll(".mussel-annotation-label").Select(static x => x.TextContent).Order(StringComparer.Ordinal));
    }

    private static Sample[] Samples(int count) => [.. Enumerable.Range(0, count).Select(static x => new Sample(Start.AddSeconds(x), x))];

    private static List<int> Indexes(IEnumerable<string> order, string name) => [.. order.Select(static (x, i) => (x, i)).Where(x => x.x == name).Select(static x => x.i)];

    private static double[] Matrix(IElement element) =>
        [.. element.GetAttribute("transform")!["matrix(".Length..^1].Split(' ').Select(static x => Double.Parse(x, CultureInfo.InvariantCulture))];

    private static double Number(IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);

    private static List<string> Snapshot(IRenderedComponent<MusselChartView> cut) =>
        [.. cut.FindAll(".mussel-annotations > *").Select(static x => x.OuterHtml)];

    private IRenderedComponent<MusselChartView> RenderTime(IReadOnlyList<Sample> items, IReadOnlyList<ChartAnnotation> annotations, IReadOnlyList<ChartThreshold>? thresholds = null, Action<ComponentParameterCollectionBuilder<NumericAxis>>? axis = null) =>
        Render<MusselChartView>(parameters =>
        {
            parameters
                .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
                .Add(static p => p.Culture, CultureInfo.InvariantCulture)
                .Add(static p => p.Annotations, annotations)
                .Add(static p => p.Thresholds, thresholds)
                .Add(static p => p.ThresholdsMode, ChartThresholdsMode.Lines);
            if (axis is not null)
            {
                parameters.AddChildContent(axis);
            }

            parameters.AddChildContent<LineSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value));
        });

    private IRenderedComponent<MusselChartView> RenderWindow(IReadOnlyList<Sample> items, IReadOnlyList<ChartAnnotation> annotations) =>
        Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Annotations, annotations)
            .AddChildContent<DateTimeAxis>(static axis => axis.Add(static p => p.WindowSize, TimeSpan.FromSeconds(5)))
            .AddChildContent<LineSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value)));
}
