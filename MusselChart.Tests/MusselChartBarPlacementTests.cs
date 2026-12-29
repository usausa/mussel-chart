namespace MusselChart;

using System.Collections.ObjectModel;

public sealed class MusselChartBarPlacementTests : BunitContext
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public MusselChartBarPlacementTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LabelsFollowTheirBarsAtAnyLengthOfTime(bool stacked)
    {
        var hourly = LabelsOf(RenderTimes(TimeSpan.FromHours(1), stacked));

        Assert.Equal(12, hourly.Count);
        Assert.Equal(hourly, LabelsOf(RenderTimes(TimeSpan.FromDays(1), stacked)));
        Assert.Equal(hourly, LabelsOf(RenderTimes(TimeSpan.FromDays(30), stacked)));
        Assert.Equal(hourly, LabelsOf(RenderTimes(TimeSpan.FromSeconds(0.02), stacked)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LabelsSitAtTheCenterOfTheirBarsOverManyDays(bool stacked)
    {
        var cut = RenderTimes(TimeSpan.FromDays(1), stacked);

        AssertCentered(cut, 12);
    }

    [Theory]
    [InlineData(0.001)]
    [InlineData(0.1)]
    [InlineData(100_000d)]
    public void LabelsSitAtTheCenterOfTheirBarsAtAnyStepOfNumbers(double step)
    {
        var items = Enumerable.Range(1, 5).Select(x => new Measure(x * step, x, 6 - x)).ToArray();
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.All)
            .AddChildContent<NumericXAxis>()
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.Maximum, 20d))
            .AddChildContent<BarSeries<Measure>>(series => series.Add(static p => p.Items, items).Add(static p => p.XValue, static x => x.X).Add(static p => p.Y, static x => x.First))
            .AddChildContent<BarSeries<Measure>>(series => series.Add(static p => p.Items, items).Add(static p => p.XValue, static x => x.X).Add(static p => p.Y, static x => x.Second)));

        AssertCentered(cut, 10);
    }

    [Theory]
    [InlineData(1, 240)]
    [InlineData(24, 240)]
    [InlineData(240, 2400)]
    public void LabelsFollowTheirBarsWhenTheLengthOfTimeChanges(int hours, int later)
    {
        var cut = RenderTimes(TimeSpan.FromHours(hours), false);
        var labels = LabelsOf(cut);
        var width = cut.Find(".mussel-bars rect").GetAttribute("width");
        var items = Times(TimeSpan.FromHours(later));

        foreach (var series in cut.FindComponents<BarSeries<Sample>>())
        {
            series.Render(parameters => parameters.Add(static p => p.Items, items));
        }

        Assert.Equal(labels, LabelsOf(cut));
        Assert.Equal(hours > 1, width == cut.Find(".mussel-bars rect").GetAttribute("width"));
    }

    [Theory]
    [InlineData(6, 86400)]
    [InlineData(40, 600)]
    [InlineData(3, 1)]
    public void BarsOfNewestFirstItemsAreDrawnAsOldestFirst(int count, int seconds)
    {
        var items = Enumerable.Range(0, count).Select(x => new Sample(Start.AddSeconds(x * seconds), x + 1)).ToArray();
        var ascending = RenderBars(items);
        var descending = RenderBars([.. items.Reverse()]);

        Assert.Equal(DrawnBars(ascending), DrawnBars(descending));
    }

    [Fact]
    public void BarsAtTheSameTimeDoNotChangeTheWidth()
    {
        Sample[] single = [.. Enumerable.Range(0, 40).Select(static x => new Sample(Start.AddMinutes(x * 10), x + 1))];
        Sample[] doubled = [.. single.SelectMany(static x => new[] { x, x, x })];

        Assert.Equal(DrawnBars(RenderBars(single)).Select(static x => x.Right - x.Left).Distinct(), DrawnBars(RenderBars(doubled)).Select(static x => x.Right - x.Left).Distinct());
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(10, 0)]
    [InlineData(86400, 9)]
    public void TooltipsOfNewestFirstLinesHaveTheTimeOfOldestFirst(int seconds, int hour)
    {
        var items = Enumerable.Range(0, 5).Select(x => new Sample(Start.AddHours(hour).AddSeconds(x * seconds), x + 1)).ToArray();

        Assert.Equal(TitleOfThird(items), TitleOfThird([.. items.Reverse()]));

        string TitleOfThird(Sample[] ordered)
        {
            var cut = Render<MusselChartView>(parameters => parameters
                .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
                .Add(static p => p.Culture, CultureInfo.InvariantCulture)
                .AddChildContent<DateTimeAxis>()
                .AddChildContent<LineSeries<Sample>>(series => series.Add(static p => p.Items, ordered).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value)));
            return cut.Tip((ordered[2].Time - ordered[0].Time).TotalSeconds)!.Title;
        }
    }

    [Fact]
    public void LastLabelIsLeftOutWhenTheLastStackedBarHasNoHeight()
    {
        CategoryItem[] items = [new("a", 3, 2), new("b", 5, 1), new("c", 0, 4)];
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.Last)
            .AddChildContent<BarSeries<CategoryItem>>(series => series.Add(static p => p.Items, items).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Value).Add(static p => p.StackGroup, "s"))
            .AddChildContent<BarSeries<CategoryItem>>(series => series.Add(static p => p.Items, items).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Other).Add(static p => p.StackGroup, "s")));

        Assert.Equal(["4"], cut.FindAll(".mussel-data-label").Select(static x => x.TextContent));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ItemsWithoutANameShareOneCategoryAmongNamedItems(bool first)
    {
        List<NamedItem> items = [new("a", 3), new(null, 5), new("b", 7), new(null, 6)];
        if (first)
        {
            items.Reverse(0, 2);
        }

        var cut = RenderNames(items);

        Assert.Equal(first ? [string.Empty, "a", "b"] : ["a", string.Empty, "b"], Enumerable.Range(0, 3).Select(x => cut.Tip(x)!.Title));
        Assert.Equal(first ? ["0", "1", "2", "0"] : ["0", "1", "2", "1"], cut.FindAll(".mussel-bars rect").Select(static x => x.GetAttribute("x")));
        Assert.Null(cut.Tip(3));
    }

    [Fact]
    public void ItemsWithoutAnyNameKeepTheirPlaces()
    {
        var cut = RenderNames([new(null, 3), new(null, 5), new(null, 7)]);

        Assert.Equal(["0", "1", "2"], cut.FindAll(".mussel-bars rect").Select(static x => x.GetAttribute("x")));
    }

    [Fact]
    public void SeriesWithoutNamesFollowsThePlacesOfTheNamesOfAnother()
    {
        CategoryItem[] items = [new("a", 3, 1), new("b", 5, 2), new("c", 7, 3)];
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .AddChildContent<BarSeries<CategoryItem>>(series => series.Add(static p => p.Items, items).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Value))
            .AddChildContent<BarSeries<CategoryItem>>(series => series.Add(static p => p.Items, items).Add(static p => p.Y, static x => x.Other).Add(static p => p.Category, static _ => null)));

        Assert.Equal(["5", "2"], cut.Tip(1)!.Values);
        Assert.Equal("b", cut.Tip(1)!.Title);
    }

    [Theory]
    [InlineData(ChartOrientation.Vertical)]
    [InlineData(ChartOrientation.Horizontal)]
    public void LabelOfZeroStaysOnAChartThatGrows(ChartOrientation orientation)
    {
        double[] tops = [1.5, 2.2, 4, 7.7];
        double[] firsts = [1, 3, 7, 12, 37, 88, 333, 0.3];
        foreach (var first in firsts)
        {
            foreach (var top in tops)
            {
                var items = new ObservableCollection<Sample> { new(Start, first), new(Start.AddHours(1), first * top), new(Start.AddHours(2), first * 1.2) };
                var cut = Render<MusselChartView>(parameters => parameters
                    .Add(static p => p.Culture, CultureInfo.InvariantCulture)
                    .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
                    .Add(p => p.Orientation, orientation)
                    .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.All)
                    .AddChildContent<DateTimeAxis>()
                    .AddChildContent<BarSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value)));

                items.Add(new Sample(Start.AddHours(3), 0));
                cut.Render();

                Assert.Contains(cut.FindAll(".mussel-data-label"), static x => x.TextContent == "0");
            }
        }
    }

    [Theory]
    [InlineData(false, ChartScaleDistribution.Linear)]
    [InlineData(true, ChartScaleDistribution.Linear)]
    [InlineData(false, ChartScaleDistribution.Log)]
    public void RangeBarsShorterThanAPixelAreDrawnAsALineOfOnePixel(bool horizontal, ChartScaleDistribution distribution)
    {
        CategoryItem[] items = [new("a", 50, 50), new("b", 20, 80), new("c", 40, 40.001)];
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.All)
            .Add(p => p.Orientation, horizontal ? ChartOrientation.Horizontal : ChartOrientation.Vertical)
            .AddChildContent<NumericAxis>(axis => axis.Add(static p => p.Minimum, 10d).Add(static p => p.Maximum, 100d).Add(p => p.ScaleDistribution, distribution))
            .AddChildContent<RangeBarSeries<CategoryItem>>(series => series.Add(static p => p.Items, items).Add(static p => p.Category, static x => x.Name).Add(static p => p.Low, static x => x.Value).Add(static p => p.High, static x => x.Other)));

        var matrix = Matrix(cut);
        var bars = cut.FindAll(".mussel-bars rect");
        Assert.Equal(3, bars.Count);
        foreach (var (bar, value) in new[] { (bars[0], 50d), (bars[2], 40.0005d) })
        {
            var y = Number(bar, "y");
            var height = Number(bar, "height");
            var length = Math.Abs(horizontal ? matrix[2] : matrix[3]);
            Assert.Equal(1, height * length, 0.01);
            var center = distribution == ChartScaleDistribution.Log ? Math.Log10(value) : value;
            Assert.Equal((center - cut.ValueBase()) * cut.ValueScale(), y + (height / 2), 0.001);
        }

        if (!horizontal)
        {
            var top = matrix[5] + (matrix[3] * (Number(bars[0], "y") + Number(bars[0], "height")));
            Assert.Equal(top - 4 - 6.6, LabelsOf(cut).Where(static x => x.Text == "50").Min(static x => x.Y), 0.1);
        }

        Assert.Null(bars[1].GetAttribute("data-y"));
        Assert.Contains(cut.FindAll(".mussel-data-label"), static x => x.TextContent == "50");
        Assert.Equal(["50 - 50"], cut.Tip(0)!.Values.Select(static x => x!.Replace("–", "-", StringComparison.Ordinal)));
    }

    [Fact]
    public void BarsWithoutHeightStayWithoutALine()
    {
        var cut = RenderNames([new("a", 0), new("b", 7)]);

        Assert.Equal("0", cut.FindAll(".mussel-bars rect")[0].GetAttribute("height"));
    }

    private IRenderedComponent<MusselChartView> RenderNames(List<NamedItem> items) => Render<MusselChartView>(parameters => parameters
        .Add(static p => p.Culture, CultureInfo.InvariantCulture)
        .AddChildContent<CategoryAxis>()
        .AddChildContent<BarSeries<NamedItem>>(series => series.Add(static p => p.Items, items).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Value)));

    private IRenderedComponent<MusselChartView> RenderBars(Sample[] items) => Render<MusselChartView>(parameters => parameters
        .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
        .Add(static p => p.Culture, CultureInfo.InvariantCulture)
        .AddChildContent<DateTimeAxis>()
        .AddChildContent<BarSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value)));

    private IRenderedComponent<MusselChartView> RenderTimes(TimeSpan step, bool stacked) =>
        Render<MusselChartView>(parameters => Arrange(parameters, Times(step), stacked));

    private static Sample[] Times(TimeSpan step) => [.. Enumerable.Range(0, 6).Select(x => new Sample(Start + (step * x), 10 + x, 20 - x))];

    private static void Arrange(ComponentParameterCollectionBuilder<MusselChartView> parameters, Sample[] items, bool stacked) => parameters
        .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
        .Add(static p => p.Culture, CultureInfo.InvariantCulture)
        .Add(static p => p.DataLabelsMode, ChartDataLabelsMode.All)
        .AddChildContent<DateTimeAxis>()
        .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.Maximum, 40d))
        .AddChildContent<BarSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Value).Add(static p => p.StackGroup, stacked ? "s" : null))
        .AddChildContent<BarSeries<Sample>>(series => series.Add(static p => p.Items, items).Add(static p => p.X, static x => x.Time).Add(static p => p.Y, static x => x.Other).Add(static p => p.StackGroup, stacked ? "s" : null));

    private static void AssertCentered(IRenderedComponent<MusselChartView> cut, int count)
    {
        var bars = DrawnBars(cut);
        var labels = LabelsOf(cut);

        Assert.Equal(count, bars.Count);
        Assert.Equal(count, labels.Count);
        Assert.All(labels.OrderBy(static x => x.X).Zip(bars.OrderBy(static x => x.Left)), static x => Assert.Equal((x.Second.Left + x.Second.Right) / 2, x.First.X, 0.03));
    }

    private static List<(string Text, double X, double Y)> LabelsOf(IRenderedComponent<MusselChartView> cut)
    {
        var (dx, dy) = Translation(cut.Find(".mussel-data-labels").GetAttribute("transform")!);
        return [.. cut.FindAll(".mussel-data-label").Select(x => (x.TextContent, Math.Round(Number(x, "x") + dx, 1), Math.Round(Number(x, "y") + dy, 1)))];
    }

    private static List<(double Left, double Right, double Length)> DrawnBars(IRenderedComponent<MusselChartView> cut)
    {
        var matrix = Matrix(cut);
        var bars = new List<(double Left, double Right, double Length)>();
        foreach (var group in cut.FindAll(".mussel-bars"))
        {
            var offset = Translation(group.GetAttribute("transform")!).X;
            foreach (var rect in group.QuerySelectorAll("rect"))
            {
                var left = ((Number(rect, "x") + offset) * matrix[0]) + matrix[4];
                bars.Add((Math.Round(left, 2), Math.Round(left + (Number(rect, "width") * matrix[0]), 2), Math.Round(Number(rect, "height"), 3)));
            }
        }

        return [.. bars.OrderBy(static x => x.Left)];
    }

    private static double[] Matrix(IRenderedComponent<MusselChartView> cut) =>
        [.. cut.Find(".mussel-plot").GetAttribute("transform")!["matrix(".Length..^1].Split(' ').Select(static x => Double.Parse(x, CultureInfo.InvariantCulture))];

    private static (double X, double Y) Translation(string transform)
    {
        var values = transform["translate(".Length..^1].Split(' ').Select(static x => Double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        return (values[0], values[1]);
    }

    private static double Number(AngleSharp.Dom.IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);

    private sealed record Measure(double X, double First, double Second);

    private sealed record NamedItem(string? Name, double Value);
}
