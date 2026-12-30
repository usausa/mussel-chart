namespace MusselChart;

public sealed class MusselChartDashTests : BunitContext
{
    public MusselChartDashTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void ALineIsSolidByDefault()
    {
        var cut = RenderLine(40, null);

        Assert.DoesNotContain("stroke-dasharray", cut.Markup, StringComparison.Ordinal);
        Assert.Equal(2, cut.FindAll(".mussel-stroke path").Count);
        Assert.NotNull(cut.Find(".mussel-legend-marker rect"));
    }

    [Theory]
    [InlineData(new double[] { 4, 2 }, "12 6")]
    [InlineData(new[] { 1.5 }, "4.5")]
    [InlineData(new[] { 3, -1, Double.NaN, 2 }, "9 0 0 6")]
    public void TheLengthsAreMultiplesOfTheThickness(double[] pattern, string expected)
    {
        var cut = RenderLine(3, pattern);

        Assert.Equal(expected, cut.Find(".mussel-stroke path").GetAttribute("stroke-dasharray"));
        Assert.Equal("3", cut.Find(".mussel-stroke path").GetAttribute("stroke-width"));
    }

    [Theory]
    [InlineData(new double[0])]
    [InlineData(new double[] { 0, 0 })]
    [InlineData(new[] { -1, Double.PositiveInfinity })]
    public void APatternWithoutALengthIsSolid(double[] pattern)
    {
        var cut = RenderLine(3, pattern);

        Assert.DoesNotContain("stroke-dasharray", cut.Markup, StringComparison.Ordinal);
        Assert.NotNull(cut.Find(".mussel-legend-marker rect"));
    }

    [Fact]
    public void ADashedLineIsOnePathOverAllOfItsPoints()
    {
        var cut = RenderLine(100, [4, 2]);
        var solid = RenderLine(100, null);

        var path = Assert.Single(cut.FindAll(".mussel-stroke path")).GetAttribute("d")!;
        Assert.Equal(1, path.Count(static x => x == 'M'));
        Assert.Equal(100, path.Split(' ').Length);
        Assert.Equal(
            solid.FindAll(".mussel-stroke path").SelectMany(static x => x.GetAttribute("d")!.TrimStart('M').Split(' ')).Distinct(StringComparer.Ordinal),
            path.TrimStart('M').Split(' '));
    }

    [Fact]
    public void ADashedLineIsBrokenAtAMissingValue()
    {
        var cut = RenderLine(80, [4, 2], missing: 50);

        var path = Assert.Single(cut.FindAll(".mussel-stroke path")).GetAttribute("d")!;
        Assert.Equal([50, 29], path.Split('M', StringSplitOptions.RemoveEmptyEntries).Select(static x => x.Split(' ').Length));
    }

    [Fact]
    public void AnAreaDashesOnlyItsLine()
    {
        var cut = Render<MusselChartView>(static parameters => parameters.AddChildContent<AreaSeries<Sample>>(static series => series
            .Add(static p => p.Items, Items(40, -1))
            .Add(static p => p.XValue, static x => x.X)
            .Add(static p => p.Y, static x => x.Value)
            .Add(static p => p.Title, "a")
            .Add(static p => p.DashPattern, [4, 2])));

        Assert.Equal("8 4", Assert.Single(cut.FindAll(".mussel-stroke path")).GetAttribute("stroke-dasharray"));
        Assert.Equal(2, cut.FindAll(".mussel-fill path").Count);
        Assert.All(cut.FindAll(".mussel-fill path"), static x => Assert.False(x.HasAttribute("stroke-dasharray")));
    }

    [Theory]
    [InlineData(ChartLegendMode.List)]
    [InlineData(ChartLegendMode.Table)]
    public void TheLegendMarksADashedSeriesWithADashedLine(ChartLegendMode mode)
    {
        var cut = RenderLine(3, [4, 2], mode: mode);

        Assert.Equal("M0 3h6v2h-6zM8 3h6v2h-6z", cut.Find(".mussel-legend-marker path").GetAttribute("d"));
        Assert.Empty(cut.FindAll(".mussel-legend-marker rect"));
    }

    [Fact]
    public void ChangingThePatternOrTheThicknessChangesTheLine()
    {
        var cut = RenderLine(3, [4, 2]);
        var series = cut.FindComponent<LineSeries<Sample>>();

        series.Render(static parameters => parameters.Add(static p => p.Thickness, 1));
        Assert.Equal("4 2", cut.Find(".mussel-stroke path").GetAttribute("stroke-dasharray"));

        series.Render(static parameters => parameters.Add(static p => p.DashPattern, [1, 3]));
        Assert.Equal("1 3", cut.Find(".mussel-stroke path").GetAttribute("stroke-dasharray"));

        series.Render(static parameters => parameters.Add(static p => p.DashPattern, null));
        Assert.False(cut.Find(".mussel-stroke path").HasAttribute("stroke-dasharray"));
    }

    [Fact]
    public void ADashedLineFollowsItsPoints()
    {
        var cut = RenderLine(3, [4, 2]);
        var before = cut.Find(".mussel-stroke path").GetAttribute("d")!;

        cut.FindComponent<LineSeries<Sample>>().Render(static parameters => parameters.Add(static p => p.Items, Items(5, -1)));

        var after = cut.Find(".mussel-stroke path").GetAttribute("d")!;
        Assert.Equal(5, after.Split(' ').Length);
        Assert.NotEqual(before, after);
    }

    private IRenderedComponent<MusselChartView> RenderLine(int count, double[]? pattern, int missing = -1, ChartLegendMode mode = ChartLegendMode.List) =>
        Render<MusselChartView>(parameters => parameters
            .Add(static p => p.LegendMode, mode)
            .Add(static p => p.LegendVisible, true)
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, Items(count, missing))
                .Add(static p => p.XValue, static x => x.X)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.Title, "a")
                .Add(static p => p.Thickness, 3)
                .Add(static p => p.DashPattern, pattern)));

    private static Sample[] Items(int count, int missing) => Enumerable.Range(0, count).Select(i => new Sample(i, i == missing ? Double.NaN : i * i)).ToArray();

    private sealed record Sample(double X, double Value);
}
