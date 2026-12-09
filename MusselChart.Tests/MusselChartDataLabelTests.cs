namespace MusselChart;

using MusselChart.Internal;

public sealed class MusselChartDataLabelTests : BunitContext
{
    private const double BarLabelShift = 4 + 6.6;

    private const double LineLabelShift = 1 + 4 + 6.6;

    private const string DarkBar = "#1F3A93";

    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly CategoryItem[] Items =
    [
        new("A", 10, 30),
        new("B", 20, 20),
        new("C", 30, 10)
    ];

    public MusselChartDataLabelTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void ChartsHaveNoDataLabelsUnlessAsked()
    {
        var cut = RenderBars(ChartDataLabelsMode.None, Items, DarkBar);

        Assert.Empty(cut.FindAll(".mussel-data-labels"));
    }

    [Fact]
    public void BarLabelsSitOutsideTheEndOrInsideWhenThereIsNoRoom()
    {
        var cut = RenderBars(ChartDataLabelsMode.All, Items, DarkBar);
        var bars = Bars(cut);
        var labels = Labels(cut);

        Assert.Equal(["10", "20", "30"], labels.Select(static x => x.Text));
        Assert.Equal(bars[0].Top - BarLabelShift, labels[0].Y, 0.02);
        Assert.Equal(bars[1].Top - BarLabelShift, labels[1].Y, 0.02);
        Assert.Equal(bars[2].Top + BarLabelShift, labels[2].Y, 0.02);
        Assert.Equal([null, null, "#FFFFFF"], labels.Select(static x => x.Fill));
        Assert.All(labels.Zip(bars), static x => Assert.Equal((x.Second.Left + x.Second.Right) / 2, x.First.X, 0.02));
    }

    [Fact]
    public void LabelsInsideBarsTakeTheTextColorOfTheBar()
    {
        var cut = RenderBars(ChartDataLabelsMode.All, Items, "#FFE066");

        Assert.Equal("#0B0B0B", Labels(cut)[2].Fill);
    }

    [Fact]
    public void NegativeBarsPutTheirLabelsBelowTheEnd()
    {
        CategoryItem[] items = [new("A", -10), new("B", 20)];
        var cut = RenderBars(ChartDataLabelsMode.All, items, DarkBar, -20);
        var bars = Bars(cut);
        var labels = Labels(cut);

        Assert.Equal(bars[0].Bottom + BarLabelShift, labels[0].Y, 0.02);
        Assert.Equal(bars[1].Top - BarLabelShift, labels[1].Y, 0.02);
    }

    [Fact]
    public void HorizontalBarsPutTheirLabelsRightOfTheEnd()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.Orientation, ChartOrientation.Horizontal)
            .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.All)
            .AddChildContent<NumericAxis>(axis => axis.Add(static p => p.Maximum, 40d))
            .AddChildContent<BarSeries<CategoryItem>>(series => series
                .Add(static p => p.Items, Items)
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Value)));
        var bars = Bars(cut).OrderBy(static x => x.Top).ToList();
        var labels = Labels(cut).OrderBy(static x => x.Y).ToList();

        Assert.Equal(["10", "20", "30"], labels.Select(static x => x.Text));
        Assert.All(labels.Zip(bars), static x =>
        {
            Assert.Equal(x.Second.Right + 4 + (ChartText.Measure(x.First.Text, 11) / 2), x.First.X, 0.02);
            Assert.Equal((x.Second.Top + x.Second.Bottom) / 2, x.First.Y, 0.02);
        });
    }

    [Fact]
    public void StackedSegmentsGetTheirLabelsInTheMiddleOnlyWhenTheyFit()
    {
        CategoryItem[] items = [.. Items, new("D", 39, 1)];
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.All)
            .AddChildContent<BarSeries<CategoryItem>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.Color, DarkBar)
                .Add(static p => p.StackGroup, "s"))
            .AddChildContent<BarSeries<CategoryItem>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Other)
                .Add(static p => p.Color, DarkBar)
                .Add(static p => p.StackGroup, "s")));
        var bars = Bars(cut);
        var labels = Labels(cut);

        Assert.Equal(7, labels.Count);
        Assert.DoesNotContain(labels, static x => x.Text == "1");
        var centers = bars.Select(static x => (X: (x.Left + x.Right) / 2, Y: (x.Top + x.Bottom) / 2)).ToList();
        Assert.All(labels, label =>
        {
            Assert.True(centers.Exists(center => (Math.Abs(center.X - label.X) < 0.02) && (Math.Abs(center.Y - label.Y) < 0.02)));
            Assert.Equal("#FFFFFF", label.Fill);
        });
    }

    [Fact]
    public void RangeBarsGetLabelsAtBothEnds()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.All)
            .AddChildContent<NumericAxis>(axis => axis.Add(static p => p.Minimum, 0d).Add(static p => p.Maximum, 40d))
            .AddChildContent<RangeBarSeries<CategoryItem>>(series => series
                .Add(static p => p.Items, [new("A", 10, 30)])
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Low, static x => x.Value)
                .Add(static p => p.High, static x => x.Other)));
        var (_, top, _, bottom) = Bars(cut)[0];
        var labels = Labels(cut).OrderBy(static x => x.Y).ToList();

        Assert.Equal(["30", "10"], labels.Select(static x => x.Text));
        Assert.Equal(top - BarLabelShift, labels[0].Y, 0.02);
        Assert.Equal(bottom + BarLabelShift, labels[1].Y, 0.02);
    }

    [Fact]
    public void LineLabelsSitAboveThePointsOrBelowWhenThereIsNoRoom()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.All)
            .AddChildContent<NumericAxis>(axis => axis.Add(static p => p.Maximum, 30d))
            .AddChildContent<LineSeries<CategoryItem>>(series => series
                .Add(static p => p.Items, Items)
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.ShowMarkers, ChartVisibilityMode.Never)));
        var points = LinePoints(cut);
        var labels = Labels(cut);

        Assert.Equal(["10", "20", "30"], labels.Select(static x => x.Text));
        Assert.Equal(points[0].Y - LineLabelShift, labels[0].Y, 0.02);
        Assert.Equal(points[1].Y - LineLabelShift, labels[1].Y, 0.02);
        Assert.Equal(points[2].Y + LineLabelShift, labels[2].Y, 0.02);
        Assert.All(labels, static x => Assert.Null(x.Fill));
    }

    [Theory]
    [InlineData(ChartMarkerShape.Circle, 5)]
    [InlineData(ChartMarkerShape.Diamond, 7.07)]
    public void LineLabelsKeepClearOfTheMarkers(ChartMarkerShape shape, double extent)
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.All)
            .AddChildContent<NumericAxis>(axis => axis.Add(static p => p.Maximum, 30d))
            .AddChildContent<LineSeries<CategoryItem>>(series => series
                .Add(static p => p.Items, Items)
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.MarkerSize, 10d)
                .Add(static p => p.MarkerShape, shape)));
        var points = LinePoints(cut);
        var labels = Labels(cut);

        Assert.Single(cut.FindAll(".mussel-point-markers"));
        Assert.Equal(points[0].Y - (LineLabelShift - 1 + extent), labels[0].Y, 0.02);
        Assert.Equal(points[2].Y + (LineLabelShift - 1 + extent), labels[2].Y, 0.02);
    }

    [Theory]
    [InlineData(ChartDataLabelsMode.Last, new[] { "5" })]
    [InlineData(ChartDataLabelsMode.MinMax, new[] { "9", "1" })]
    [InlineData(ChartDataLabelsMode.All, new[] { "3", "9", "1", "5" })]
    public void ModesPickTheLastPointTheExtremesOrAll(ChartDataLabelsMode mode, string[] expected)
    {
        CategoryItem[] items = [new("A", 3), new("B", 9), new("C", 1), new("D", 5)];
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.DataLabelsMode, mode)
            .AddChildContent<NumericAxis>(axis => axis.Add(static p => p.Maximum, 20d))
            .AddChildContent<LineSeries<CategoryItem>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Value)));

        Assert.Equal(expected, Labels(cut).Select(static x => x.Text));
    }

    [Fact]
    public void OverlappingLabelsGiveWayToTheLastPointAndTheExtremes()
    {
        var items = Enumerable.Range(0, 200).Select(static i => new CategoryItem(i.ToString(CultureInfo.InvariantCulture), i switch { 50 => -50, 100 => 100, _ => 20 + (i % 3) })).ToArray();
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.All)
            .AddChildContent<LineSeries<CategoryItem>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Value)));
        var labels = Labels(cut);

        Assert.InRange(labels.Count, 3, 199);
        Assert.Contains(labels, static x => x.Text == "100");
        Assert.Contains(labels, static x => x.Text == "-50");
        Assert.True(Math.Abs(labels[^1].X - LinePoints(cut)[^1].X) < 10);
        for (var i = 0; i < labels.Count; i++)
        {
            for (var j = i + 1; j < labels.Count; j++)
            {
                var apart = (Math.Abs(labels[i].X - labels[j].X) >= (ChartText.Measure(labels[i].Text, 11) + ChartText.Measure(labels[j].Text, 11)) / 2) || (Math.Abs(labels[i].Y - labels[j].Y) >= 13.2);
                Assert.True(apart);
            }
        }
    }

    [Fact]
    public void PercentStacksShowTheShareOfTheStack()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.GetCultureInfo("en-US"))
            .Add(static p => p.StackMode, ChartStackMode.Percent)
            .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.All)
            .AddChildContent<BarSeries<CategoryItem>>(series => series
                .Add(static p => p.Items, [new("A", 30, 10)])
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.StackGroup, "s"))
            .AddChildContent<BarSeries<CategoryItem>>(series => series
                .Add(static p => p.Items, [new("A", 30, 10)])
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Other)
                .Add(static p => p.StackGroup, "s")));

        Assert.Equal(["25%", "75%"], Labels(cut).OrderBy(static x => x.Y).Select(static x => x.Text));
    }

    [Fact]
    public void LabelsTakeTheFormatsOfTheLegend()
    {
        Assert.Equal("10.0 kWh", FormattedLabel(series => series.Add(static p => p.ValueFormat, "{0:N1} kWh"), null));
        Assert.Equal("<10>", FormattedLabel(series => series.Add(static p => p.ValueFormatter, static x => $"<{x}>"), "0.00"));
        Assert.Equal("10.00", FormattedLabel(static _ => { }, "0.00"));
    }

    [Fact]
    public void ScatterAndBubbleSeriesGetNoLabels()
    {
        PointItem[] items = [new(1, 2, 3), new(2, 3, 4)];
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.All)
            .AddChildContent<ScatterSeries<PointItem>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.XValue, static x => x.X)
                .Add(static p => p.Y, static x => x.Y))
            .AddChildContent<BubbleSeries<PointItem>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.XValue, static x => x.X)
                .Add(static p => p.Y, static x => x.Y)
                .Add(static p => p.Size, static x => x.Size)));

        Assert.Empty(cut.FindAll(".mussel-data-label"));
    }

    [Fact]
    public void LabelsOfOldPointsKeepTheirAttributesWhenTheWindowMoves()
    {
        var buffer = new ChartRingBuffer<Sample>(20);
        for (var i = 0; i < 5; i++)
        {
            buffer.Push(new Sample(Start.AddSeconds(i), i + 1));
        }

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.All)
            .AddChildContent<DateTimeAxis>(axis => axis.Add(static p => p.WindowSize, TimeSpan.FromSeconds(30)))
            .AddChildContent<NumericAxis>(axis => axis.Add(static p => p.Minimum, 0d).Add(static p => p.Maximum, 10d))
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, buffer)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)));
        var before = cut.FindAll(".mussel-data-label").Single(static x => x.TextContent == "2");
        var position = (before.GetAttribute("x"), before.GetAttribute("y"));
        var transform = cut.Find(".mussel-data-labels").GetAttribute("transform");

        buffer.Push(new Sample(Start.AddSeconds(5), 6));
        cut.Render();

        var after = cut.FindAll(".mussel-data-label").Single(static x => x.TextContent == "2");
        Assert.Equal(position, (after.GetAttribute("x"), after.GetAttribute("y")));
        Assert.NotEqual(transform, cut.Find(".mussel-data-labels").GetAttribute("transform"));
        Assert.Contains(cut.FindAll(".mussel-data-label"), static x => x.TextContent == "6");
    }

    private IRenderedComponent<MusselChartView> RenderBars(ChartDataLabelsMode mode, CategoryItem[] items, string color, double? minimum = null) =>
        Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.DataLabelsMode, mode)
            .AddChildContent<NumericAxis>(axis => axis.Add(static p => p.Minimum, minimum).Add(static p => p.Maximum, 30d))
            .AddChildContent<BarSeries<CategoryItem>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.Color, color)));

    private string FormattedLabel(Action<ComponentParameterCollectionBuilder<BarSeries<CategoryItem>>> format, string? axisFormat)
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.Last)
            .AddChildContent<NumericAxis>(axis => axis.Add(static p => p.Maximum, 20d).Add(static p => p.LabelFormat, axisFormat))
            .AddChildContent<BarSeries<CategoryItem>>(series =>
            {
                series
                    .Add(static p => p.Items, [new("A", 10)])
                    .Add(static p => p.Category, static x => x.Name)
                    .Add(static p => p.Y, static x => x.Value);
                format(series);
            }));

        return Labels(cut).Single().Text;
    }

    private static List<(string Text, double X, double Y, string? Fill)> Labels(IRenderedComponent<MusselChartView> cut)
    {
        var (dx, dy) = Translation(cut.Find(".mussel-data-labels").GetAttribute("transform")!);
        var labels = cut.FindAll(".mussel-data-label")
            .Select(x => (x.TextContent, Number(x, "x") + dx, Number(x, "y") + dy, x.GetAttribute("fill")))
            .OrderBy(static x => x.Item2);
        return [.. labels];
    }

    private static List<(double Left, double Top, double Right, double Bottom)> Bars(IRenderedComponent<MusselChartView> cut)
    {
        var matrix = Matrix(cut);
        var bars = new List<(double Left, double Top, double Right, double Bottom)>();
        foreach (var group in cut.FindAll(".mussel-bars"))
        {
            var offset = Translation(group.GetAttribute("transform")!).X;
            foreach (var rect in group.QuerySelectorAll("rect"))
            {
                var x = Number(rect, "x") + offset;
                var y = Number(rect, "y");
                var (x1, y1) = Apply(matrix, x, y);
                var (x2, y2) = Apply(matrix, x + Number(rect, "width"), y + Number(rect, "height"));
                bars.Add((Math.Min(x1, x2), Math.Min(y1, y2), Math.Max(x1, x2), Math.Max(y1, y2)));
            }
        }

        return [.. bars.OrderBy(static x => x.Left + x.Right)];
    }

    private static List<(double X, double Y)> LinePoints(IRenderedComponent<MusselChartView> cut)
    {
        var matrix = Matrix(cut);
        var points = cut.FindAll(".mussel-stroke path").SelectMany(static x => x.GetAttribute("d")![1..].Split(' '))
            .Select(static x => x.Split(','))
            .Select(x => Apply(matrix, Double.Parse(x[0], CultureInfo.InvariantCulture), Double.Parse(x[1], CultureInfo.InvariantCulture)));
        return [.. points];
    }

    private static double[] Matrix(IRenderedComponent<MusselChartView> cut) =>
        [.. cut.Find(".mussel-plot").GetAttribute("transform")!["matrix(".Length..^1].Split(' ').Select(static x => Double.Parse(x, CultureInfo.InvariantCulture))];

    private static (double X, double Y) Apply(double[] m, double x, double y) => ((m[0] * x) + (m[2] * y) + m[4], (m[1] * x) + (m[3] * y) + m[5]);

    private static (double X, double Y) Translation(string transform)
    {
        var values = transform["translate(".Length..^1].Split(' ').Select(static x => Double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        return (values[0], values[1]);
    }

    private static double Number(AngleSharp.Dom.IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);
}
