namespace MusselChart;

using AngleSharp.Dom;

using MusselChart.Internal;

public sealed class MusselChartLabelRotationTests : BunitContext
{
    private static readonly string[] Short = ["Tokyo", "Osaka", "Kyoto"];

    private static readonly string[] Long = ["Yokohama Station West", "Shin-Osaka Station North", "Kyoto Station Central"];

    public MusselChartLabelRotationTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(Double.NaN)]
    public void LabelsAreLevelByDefault(double angle)
    {
        var plain = RenderBars(Short, null);
        var cut = RenderBars(Short, angle);

        var label = Labels(cut)[0];
        Assert.Equal("middle", label.GetAttribute("text-anchor"));
        Assert.False(label.HasAttribute("transform"));
        Assert.False(label.HasAttribute("dominant-baseline"));
        Assert.Equal(plain.Find(".mussel-axis").InnerHtml, cut.Find(".mussel-axis").InnerHtml);
    }

    [Theory]
    [InlineData(45, "start", "45")]
    [InlineData(-45, "end", "-45")]
    [InlineData(90, "start", "90")]
    [InlineData(120, "start", "90")]
    [InlineData(-300, "end", "-90")]
    public void LabelsTurnAroundTheirPlaceUnderTheAxis(double angle, string anchor, string written)
    {
        var cut = RenderBars(Short, angle);
        var level = RenderBars(Short, 0);

        var labels = Labels(cut);
        Assert.Equal(Short, labels.Select(static x => x.TextContent));
        Assert.Equal(Labels(level).Select(static x => x.GetAttribute("x")), labels.Select(static x => x.GetAttribute("x")));
        Assert.All(labels, x =>
        {
            Assert.Equal([anchor, "middle"], [x.GetAttribute("text-anchor"), x.GetAttribute("dominant-baseline")]);
            Assert.Equal($"rotate({written} {x.GetAttribute("x")} {x.GetAttribute("y")})", x.GetAttribute("transform"));
        });
    }

    [Fact]
    public void ThePlotMakesRoomForTheLongestLabelUpToAThirdOfTheHeight()
    {
        var level = PlotBottom(RenderBars(Short, 0, 600));
        var few = PlotBottom(RenderBars(Short, 90, 600));
        var many = PlotBottom(RenderBars(Long, 90, 600));

        Assert.True(few < level);
        Assert.Equal(few - (Widest(Long) - Widest(Short)), many, 0.5);

        var small = RenderBars(Long, 90, 120);
        Assert.InRange(PlotBottom(small), 80, 82);
        Assert.All(Labels(small), static x => Assert.EndsWith("…", x.TextContent, StringComparison.Ordinal));
        Assert.All(Labels(small), static x => Assert.InRange(ChartText.Measure(x.TextContent, 11), 10, 40));
    }

    [Theory]
    [InlineData(-30)]
    [InlineData(30)]
    public void ALabelIsCutAtTheEndOfTheView(double angle)
    {
        string[] names = [new('W', 10), "a", "b", "c", "d", "e", "f", new('M', 10)];

        var labels = Labels(RenderBars(names, angle));

        var (inside, outside) = angle > 0 ? (labels[0], labels[^1]) : (labels[^1], labels[0]);
        Assert.Equal(angle > 0 ? names[0] : names[^1], inside.TextContent);
        Assert.EndsWith("…", outside.TextContent, StringComparison.Ordinal);
        var reach = ChartText.Measure(outside.TextContent, 11) * Math.Cos(Math.PI / 6);
        var place = Double.Parse(outside.GetAttribute("x")!, CultureInfo.InvariantCulture);
        Assert.InRange(angle > 0 ? 640 - place - reach : place - reach, -0.1, 12);
    }

    [Fact]
    public void TurnedLabelsAreThinnedByTheirHeight()
    {
        var names = Enumerable.Range(0, 60).Select(static i => $"Station {i:000}").ToArray();

        var level = Labels(RenderBars(names, 0)).Count;
        var tilted = Labels(RenderBars(names, 45)).Count;
        var upright = Labels(RenderBars(names, 90)).Count;

        Assert.True(level * 2 <= tilted);
        Assert.True(tilted <= upright);
        Assert.InRange(upright, 25, 60);
    }

    [Fact]
    public void TheMaximumCountOfLabelsHoldsForTurnedOnes()
    {
        var names = Enumerable.Range(0, 20).Select(static i => $"{i:00}").ToArray();

        Assert.InRange(Labels(RenderBars(names, 90, 220, static axis => axis.Add(static p => p.MaxLabelCount, 5))).Count, 2, 5);
    }

    [Fact]
    public void AHorizontalChartKeepsItsLabelsLevel()
    {
        var turned = Render<MusselChartView>(static parameters => Build(parameters.Add(static p => p.Orientation, ChartOrientation.Horizontal), Short, 90));
        var level = Render<MusselChartView>(static parameters => Build(parameters.Add(static p => p.Orientation, ChartOrientation.Horizontal), Short, 0));

        Assert.DoesNotContain("rotate(", turned.Markup, StringComparison.Ordinal);
        Assert.Equal(PlotBottom(level), PlotBottom(turned));
    }

    [Fact]
    public void HiddenLabelsTakeNoRoom()
    {
        var turned = RenderBars(Long, 90, 220, static axis => axis.Add(static p => p.LabelsVisible, false));
        var level = RenderBars(Long, 0, 220, static axis => axis.Add(static p => p.LabelsVisible, false));

        Assert.Equal(PlotBottom(level), PlotBottom(turned));
    }

    [Fact]
    public void ChangingTheRotationTurnsTheLabels()
    {
        var cut = RenderBars(Short, 0);

        cut.FindComponent<CategoryAxis>().Render(static parameters => parameters.Add(static p => p.LabelRotation, -90));

        Assert.StartsWith("rotate(-90 ", Labels(cut)[0].GetAttribute("transform"), StringComparison.Ordinal);
    }

    private static List<IElement> Labels(IRenderedComponent<MusselChartView> cut) =>
        cut.FindAll(".mussel-axis text").Where(static x => x.GetAttribute("dominant-baseline") is null or "middle").Where(static x => !Double.TryParse(x.TextContent, CultureInfo.InvariantCulture, out _) || (x.TextContent.Length == 2)).ToList();

    private static double Widest(IEnumerable<string> names) => names.Max(static x => ChartText.Measure(x, 11));

    private static double PlotBottom(IRenderedComponent<MusselChartView> cut) =>
        cut.FindAll("clipPath rect").Select(static x => Double.Parse(x.GetAttribute("y")!, CultureInfo.InvariantCulture) + Double.Parse(x.GetAttribute("height")!, CultureInfo.InvariantCulture)).First();

    private static void Build(ComponentParameterCollectionBuilder<MusselChartView> parameters, string[] names, double? angle, Action<ComponentParameterCollectionBuilder<CategoryAxis>>? setup = null) =>
        parameters
            .AddChildContent<CategoryAxis>(axis =>
            {
                if (angle is { } value)
                {
                    axis.Add(static p => p.LabelRotation, value);
                }

                setup?.Invoke(axis);
            })
            .AddChildContent<BarSeries<CategoryItem>>(series => series
                .Add(static p => p.Items, names.Select(static x => new CategoryItem(x, 5)).ToArray())
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Value));

    private IRenderedComponent<MusselChartView> RenderBars(string[] names, double? angle, double height = 220, Action<ComponentParameterCollectionBuilder<CategoryAxis>>? setup = null) =>
        Render<MusselChartView>(parameters => Build(parameters.Add(static p => p.Height, height), names, angle, setup));

    private sealed record CategoryItem(string Name, double Value);
}
