namespace MusselChart;

using Microsoft.AspNetCore.Components.Web;

using MusselChart.Internal;

public sealed class MusselChartSpaceTests : BunitContext
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly CategoryItem[] Items = [new("a", 3000, 5000), new("b", 1000, 2000)];

    public MusselChartSpaceTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(ChartAxisTarget.Primary)]
    [InlineData(ChartAxisTarget.Secondary)]
    public void ValueLabelsOfFullWidthLettersFitBesideThePlot(ChartAxisTarget target)
    {
        var cut = RenderValues(target, static x => x.ToString("N0", CultureInfo.InvariantCulture) + "リットル毎分");
        var labels = cut.FindAll("text").Where(static x => x.TextContent.EndsWith("リットル毎分", StringComparison.Ordinal)).ToList();

        Assert.NotEmpty(labels);
        Assert.All(labels, x =>
        {
            var position = Number(x, "x");
            var width = ChartText.Measure(x.TextContent, 11);
            Assert.InRange(target == ChartAxisTarget.Primary ? position - width : 640 - position - width, 0, 20);
        });
    }

    [Theory]
    [InlineData(" m³/h")]
    [InlineData(" WWW%")]
    [InlineData("")]
    public void ValueLabelsWithoutFullWidthLettersKeepTheirSpace(string unit)
    {
        var cut = RenderValues(ChartAxisTarget.Primary, x => x.ToString("N0", CultureInfo.InvariantCulture) + unit);

        Assert.Equal(8 + ((5 + unit.Length) * 6.6), Number(cut.FindAll("text").First(x => x.TextContent == "3,000" + unit), "x"), 0.001);
    }

    [Theory]
    [InlineData("十二時間十二", 72)]
    [InlineData("1200 rpm", 60)]
    [InlineData("1", 22.5)]
    public void BarGaugesLeaveSpaceForFullWidthValues(string text, double width)
    {
        var cut = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, [new ChartEntry("a", 1)])
            .Add(static p => p.ValueMode, ChartBarGaugeValueMode.Value)
            .Add(static p => p.ValueFormatter, _ => text));

        Assert.Equal(width, Number(cut.Find(".mussel-gauge-value"), "width"), 0.001);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LegendOfASeriesTheAppHidesDoesNothing(bool hiddenBefore)
    {
        var cut = Render<MusselChartView>(static parameters => parameters
            .Add(static p => p.LegendToggleEnabled, true)
            .AddChildContent<LineSeries<CategoryItem>>(static series => series.Add(static p => p.Title, "one").Add(static p => p.Items, Items).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Value))
            .AddChildContent<LineSeries<CategoryItem>>(static series => series.Add(static p => p.Title, "two").Add(static p => p.Items, Items).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Other))
            .AddChildContent<LineSeries<CategoryItem>>(static series => series.Add(static p => p.Title, "three").Add(static p => p.Items, Items).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Other)));
        var first = cut.FindComponents<LineSeries<CategoryItem>>()[0];
        if (hiddenBefore)
        {
            await cut.FindAll(".mussel-legend-item")[0].ClickAsync(new MouseEventArgs());
        }

        first.Render(static parameters => parameters.Add(static p => p.IsVisible, false));
        Assert.Equal(2, cut.FindAll(".mussel-series").Count);
        await cut.FindAll(".mussel-legend-item")[0].ClickAsync(new MouseEventArgs());
        Assert.Equal(2, cut.FindAll(".mussel-series").Count);
        first.Render(static parameters => parameters.Add(static p => p.IsVisible, true));

        Assert.Equal(hiddenBefore ? 2 : 3, cut.FindAll(".mussel-series").Count);
    }

    [Fact]
    public async Task RadarLegendOfASeriesTheAppHidesDoesNothing()
    {
        var cut = Render<MusselRadarChartView>(static parameters => parameters
            .Add(static p => p.LegendToggleEnabled, true)
            .AddChildContent<RadarSeries<CategoryItem>>(static series => series.Add(static p => p.Title, "one").Add(static p => p.Items, Items).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Value))
            .AddChildContent<RadarSeries<CategoryItem>>(static series => series.Add(static p => p.Title, "two").Add(static p => p.Items, Items).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Other))
            .AddChildContent<RadarSeries<CategoryItem>>(static series => series.Add(static p => p.Title, "three").Add(static p => p.Items, Items).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Other)));
        var first = cut.FindComponents<RadarSeries<CategoryItem>>()[0];
        var all = cut.FindAll("polygon.mussel-radar-fill").Count;
        first.Render(static parameters => parameters.Add(static p => p.IsVisible, false));
        var hidden = cut.FindAll("polygon.mussel-radar-fill").Count;

        await cut.FindAll(".mussel-view-legend-item")[0].ClickAsync(new MouseEventArgs());
        first.Render(static parameters => parameters.Add(static p => p.IsVisible, true));

        Assert.Equal(all - 1, hidden);
        Assert.Equal(all, cut.FindAll("polygon.mussel-radar-fill").Count);
    }

    [Theory]
    [InlineData(ChartOrientation.Vertical)]
    [InlineData(ChartOrientation.Horizontal)]
    public void PointsLeftOfAWindowThatBubblesMoveAreNotInTheValueRange(ChartOrientation orientation)
    {
        Sample[] items = [new(Start, 1000), new(Start.AddSeconds(30), 10), new(Start.AddSeconds(60), 20)];
        Sample[] shown = [new(Start, Double.NaN), .. items[1..]];

        Assert.Equal(Matrix(RenderBubbles(shown)), Matrix(RenderBubbles(items)));

        string Matrix(IRenderedComponent<MusselChartView> cut) => cut.Find(".mussel-plot").GetAttribute("transform")!;

        IRenderedComponent<MusselChartView> RenderBubbles(Sample[] values) => Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(p => p.Orientation, orientation)
            .AddChildContent<DateTimeAxis>(static axis => axis.Add(static p => p.WindowSize, TimeSpan.FromSeconds(60)))
            .AddChildContent<BubbleSeries<Sample>>(series => series.Add(static p => p.Items, values).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value).Add(static p => p.Size, static _ => 5d)));
    }

    private IRenderedComponent<MusselChartView> RenderValues(ChartAxisTarget target, Func<double, string> formatter) => Render<MusselChartView>(parameters =>
    {
        parameters
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .AddChildContent<BarSeries<CategoryItem>>(series => series.Add(static p => p.Items, Items).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Value).Add(static p => p.YAxis, target));
        if (target == ChartAxisTarget.Primary)
        {
            parameters.AddChildContent<NumericAxis>(axis => axis.Add(static p => p.LabelFormatter, formatter).Add(static p => p.Minimum, 1000d).Add(static p => p.Maximum, 5000d));
        }
        else
        {
            parameters.AddChildContent<SecondaryNumericAxis>(axis => axis.Add(static p => p.LabelFormatter, formatter).Add(static p => p.Minimum, 1000d).Add(static p => p.Maximum, 5000d));
        }
    });

    private static double Number(AngleSharp.Dom.IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);
}
