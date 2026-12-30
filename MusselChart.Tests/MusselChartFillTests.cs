namespace MusselChart;

using AngleSharp.Dom;

public sealed class MusselChartFillTests : BunitContext
{
    private const string Own = "#101010";

    private const string Other = "#202020";

    public MusselChartFillTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void FillsAreSolidByDefault()
    {
        var cut = RenderChart(static parameters =>
        {
            AddArea(parameters, [10, 20]);
            AddBars(parameters, [10, -20]);
        });

        Assert.Empty(cut.FindAll("linearGradient"));
        Assert.Equal(Own, cut.Find(".mussel-fill path").GetAttribute("fill"));
        Assert.Equal(Own, cut.Find(".mussel-bars").GetAttribute("fill"));
    }

    [Fact]
    public void AnAreaFadesFromItsHighestValueToTheBaseline()
    {
        var cut = RenderChart(static parameters => AddArea(parameters, [10, 40]), ChartFillMode.Gradient);

        var gradient = cut.Find(".mussel-series linearGradient");
        Assert.Equal($"url(#{gradient.Id})", cut.Find(".mussel-fill path").GetAttribute("fill"));
        Assert.Equal("0.1", cut.Find(".mussel-fill path").GetAttribute("fill-opacity"));
        Assert.Equal(Own, cut.Find(".mussel-stroke path").GetAttribute("stroke"));
        Assert.Equal("userSpaceOnUse", gradient.GetAttribute("gradientUnits"));
        Assert.Equal([0, 40], Ends(cut, gradient));
        Assert.Equal([("0", Own, "0"), ("1", Own, null)], Stops(gradient));
        Assert.False(cut.Find(".mussel-series").HasAttribute("data-tones"));
    }

    [Fact]
    public void ABarKeepsPartOfItsColorAtTheBaseline()
    {
        var cut = RenderChart(static parameters => AddBars(parameters, [10, 40]), ChartFillMode.Gradient);

        var gradient = cut.Find(".mussel-series linearGradient");
        Assert.Equal($"url(#{gradient.Id})", cut.Find(".mussel-bars").GetAttribute("fill"));
        Assert.Equal([("0", Own, "0.4"), ("1", Own, null)], Stops(gradient));
    }

    [Fact]
    public void ValuesOnBothSidesOfTheBaselineFadeTowardIt()
    {
        var both = RenderChart(static parameters => AddBars(parameters, [30, -10]), ChartFillMode.Gradient);
        var below = RenderChart(static parameters => AddBars(parameters, [-30, -10]), ChartFillMode.Gradient);

        Assert.Equal([("0", Own, null), ("0.25", Own, "0.4"), ("1", Own, null)], Stops(both.Find("linearGradient")));
        Assert.Equal([("0", Own, null), ("1", Own, "0.4")], Stops(below.Find("linearGradient")));
    }

    [Fact]
    public void ASeriesOverridesTheFillOfItsChart()
    {
        var solid = RenderChart(
            static parameters =>
            {
                AddArea(parameters, [10, 40], static series => series.Add(static p => p.FillMode, ChartFillMode.Solid));
                AddBars(parameters, [10, 40]);
            },
            ChartFillMode.Gradient);
        var graded = RenderChart(static parameters =>
        {
            AddArea(parameters, [10, 40]);
            AddBars(parameters, [10, 40], static series => series.Add(static p => p.FillMode, ChartFillMode.Gradient));
        });

        Assert.All([solid, graded], static cut =>
        {
            Assert.Equal(Own, cut.Find(".mussel-fill path").GetAttribute("fill"));
            Assert.Equal($"url(#{cut.Find("linearGradient").Id})", cut.Find(".mussel-bars").GetAttribute("fill"));
        });
    }

    [Fact]
    public void LinesPointsAndRangesHaveNoGradient()
    {
        var cut = RenderChart(
            static parameters => parameters
                .AddChildContent<LineSeries<Sample>>(static series => Setup(series, [10, 40]))
                .AddChildContent<ScatterSeries<Sample>>(static series => Setup(series, [10, 40]))
                .AddChildContent<RangeBarSeries<Sample>>(static series => SetupRange(series, [10, 40]))
                .AddChildContent<RangeAreaSeries<Sample>>(static series => SetupRange(series, [10, 40])),
            ChartFillMode.Gradient);

        Assert.Empty(cut.FindAll("linearGradient"));
    }

    [Fact]
    public void ThresholdsOfSeveralColorsAreUsedInsteadOfTheGradient()
    {
        var cut = RenderChart(
            static parameters =>
            {
                AddArea(parameters, [10, 40], static series => series.Add(static p => p.Thresholds, [new ChartThreshold { Value = 20, Color = Other }]));
                AddBars(parameters, [10, 40], static series => series.Add(static p => p.Thresholds, [new ChartThreshold { Value = 20, Color = Other }]));
            },
            ChartFillMode.Gradient);

        Assert.Equal([Own, Other], cut.Find("linearGradient").QuerySelectorAll("stop").Select(static x => x.GetAttribute("stop-color")));
        Assert.All(cut.FindAll("stop"), static x => Assert.False(x.HasAttribute("stop-opacity")));
        Assert.Equal([Own, Other], cut.FindAll(".mussel-bars rect").Select(static x => x.GetAttribute("fill")));
    }

    [Fact]
    public void TheColorOfTheLastValueFades()
    {
        var cut = RenderChart(
            static parameters => AddBars(parameters, [10, 40], static series => series
                .Add(static p => p.Thresholds, [new ChartThreshold { Value = 20, Color = Other }])
                .Add(static p => p.ColorBy, ChartColorBy.Last)),
            ChartFillMode.Gradient);

        Assert.Equal([("0", Other, "0.4"), ("1", Other, null)], Stops(cut.Find("linearGradient")));
    }

    [Theory]
    [InlineData(ChartStackMode.Normal, 50)]
    [InlineData(ChartStackMode.Percent, 100)]
    public void AStackFadesToTheBaselineOfTheAxis(ChartStackMode mode, double end)
    {
        var cut = RenderChart(
            parameters =>
            {
                parameters.Add(static p => p.StackMode, mode);
                AddArea(parameters, [10, 20], static series => series.Add(static p => p.StackGroup, "s"));
                AddArea(parameters, [30, 30], static series => series.Add(static p => p.StackGroup, "s"));
            },
            ChartFillMode.Gradient);

        var gradient = cut.FindAll("linearGradient")[1];
        Assert.Equal([0, end], Ends(cut, gradient));
        Assert.Equal([("0", Own, "0"), ("1", Own, null)], Stops(gradient));
    }

    [Fact]
    public void ALogarithmicAxisFadesToItsBottom()
    {
        var cut = RenderChart(
            static parameters =>
            {
                parameters.AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.ScaleDistribution, ChartScaleDistribution.Log).Add(static p => p.Minimum, 0.01).Add(static p => p.Maximum, 1000));
                AddArea(parameters, [0.1, 100]);
            },
            ChartFillMode.Gradient);

        var gradient = cut.Find("linearGradient");
        Assert.Equal([-2, 2], Ends(cut, gradient));
        Assert.Equal([("0", Own, "0"), ("1", Own, null)], Stops(gradient));
    }

    [Fact]
    public void AnAxisAboveZeroFadesToItsBottom()
    {
        var cut = RenderChart(
            static parameters =>
            {
                parameters.AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.Minimum, 1000).Add(static p => p.Maximum, 1100));
                AddArea(parameters, [1010, 1040]);
            },
            ChartFillMode.Gradient);

        var gradient = cut.Find("linearGradient");
        Assert.Equal([1000, 1040], Ends(cut, gradient));
        Assert.Equal([("0", Own, "0"), ("1", Own, null)], Stops(gradient));
    }

    [Fact]
    public void AnAxisBelowZeroFadesToItsTop()
    {
        var cut = RenderChart(
            static parameters =>
            {
                parameters.AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.Minimum, -100).Add(static p => p.Maximum, -20));
                AddArea(parameters, [-60, -30]);
            },
            ChartFillMode.Gradient);

        var gradient = cut.Find("linearGradient");
        Assert.Equal([-60, -20], Ends(cut, gradient));
        Assert.Equal([("0", Own, null), ("1", Own, "0")], Stops(gradient));
    }

    [Fact]
    public void GradientsOfTheChartsOfAPageHaveTheirOwnNames()
    {
        var first = RenderChart(static parameters => Build(parameters), ChartFillMode.Gradient);
        var second = RenderChart(static parameters => Build(parameters), ChartFillMode.Gradient);

        var names = first.FindAll("linearGradient").Concat(second.FindAll("linearGradient")).Select(static x => x.Id).ToList();
        Assert.Equal(6, names.Count);
        Assert.Equal(6, names.Distinct(StringComparer.Ordinal).Count());

        static void Build(ComponentParameterCollectionBuilder<MusselChartView> parameters)
        {
            AddArea(parameters, [10, 40]);
            AddBars(parameters, [10, 40]);
            AddBars(parameters, [10, 40], static series => series.Add(static p => p.YAxis, ChartAxisTarget.Secondary));
        }
    }

    [Fact]
    public void AHiddenSeriesAndOneWithoutValuesHaveNoGradient()
    {
        var cut = RenderChart(
            static parameters =>
            {
                AddArea(parameters, [10, 40], static series => series.Add(static p => p.IsVisible, false));
                AddArea(parameters, [Double.NaN, Double.NaN]);
                AddBars(parameters, [0, 0]);
            },
            ChartFillMode.Gradient);

        Assert.Empty(cut.FindAll("linearGradient"));
    }

    [Fact]
    public void ChangingTheFillModeChangesTheFill()
    {
        var cut = RenderChart(static parameters => AddBars(parameters, [10, 40]));

        cut.Render(static parameters => parameters.Add(static p => p.FillMode, ChartFillMode.Gradient));
        Assert.StartsWith("url(#", cut.Find(".mussel-bars").GetAttribute("fill"), StringComparison.Ordinal);

        cut.FindComponent<BarSeries<Sample>>().Render(static parameters => parameters.Add(static p => p.FillMode, ChartFillMode.Solid));
        Assert.Equal(Own, cut.Find(".mussel-bars").GetAttribute("fill"));
        Assert.Empty(cut.FindAll("linearGradient"));
    }

    [Fact]
    public void ABarGaugeFillsWithTheColorsOfItsThresholds()
    {
        ChartThreshold[] steps = [new() { Color = "#00FF00" }, new() { Value = 40, Color = "#FFFF00" }, new() { Value = 80, Color = "#FF0000" }];
        var cut = Render<MusselBarGaugeView>(parameters => parameters
            .Add(static p => p.Items, [new ChartEntry("a", 90), new ChartEntry("b", 50), new ChartEntry("c", 20), new ChartEntry("d", Double.NaN)])
            .Add(p => p.Thresholds, steps)
            .Add(static p => p.FillMode, ChartFillMode.Gradient));

        var gradients = cut.FindAll("linearGradient");
        Assert.Equal([("0", "#00FF00", null), ("0.2", "#00FF00", null), ("0.6", "#FFFF00", null), ("0.9", "#FF0000", null)], Stops(gradients[0]));
        Assert.Equal([("0", "#00FF00", null), ("0.2", "#00FF00", null), ("0.5", "#FFFF00", null)], Stops(gradients[1]));
        Assert.Equal([("0", "#00FF00", null)], Stops(gradients[2]));
        Assert.All(cut.FindAll(".mussel-gauge-fill"), static x => Assert.False(x.HasAttribute("fill-opacity")));
        Assert.Empty(cut.FindAll(".mussel-gauge-end"));
    }

    [Fact]
    public void ASegmentedBarGaugeIsTheSameInEitherFill()
    {
        var solid = Draw(ChartFillMode.Solid);
        var graded = Draw(ChartFillMode.Gradient);

        Assert.Equal(solid, graded);

        string[] Draw(ChartFillMode mode)
        {
            var cut = Render<MusselBarGaugeView>(parameters => parameters
                .Add(static p => p.Items, [new ChartEntry("a", 90)])
                .Add(static p => p.Thresholds, [new ChartThreshold { Value = 40, Color = Other }])
                .Add(static p => p.DisplayMode, ChartBarGaugeMode.Segmented)
                .Add(p => p.FillMode, mode));
            return [.. cut.FindAll("stop").Select(static x => x.OuterHtml), .. cut.FindAll(".mussel-gauge-fill").Select(static x => x.GetAttribute("fill-opacity") ?? string.Empty)];
        }
    }

    private static (string? Offset, string? Color, string? Opacity)[] Stops(IElement gradient) =>
        gradient.QuerySelectorAll("stop").Select(static x => (x.GetAttribute("offset"), x.GetAttribute("stop-color"), x.GetAttribute("stop-opacity"))).ToArray();

    private static double[] Ends(IRenderedComponent<MusselChartView> cut, IElement gradient) =>
        [EndOf(cut, gradient, "y1"), EndOf(cut, gradient, "y2")];

    private static double EndOf(IRenderedComponent<MusselChartView> cut, IElement gradient, string name) =>
        Math.Round((Double.Parse(gradient.GetAttribute(name)!, CultureInfo.InvariantCulture) / cut.ValueScale()) + cut.ValueBase(), 3);

    private static Sample[] Items(IEnumerable<double> values) => values.Select(static (x, i) => new Sample(i, x)).ToArray();

    private static ComponentParameterCollectionBuilder<TSeries> Setup<TSeries>(ComponentParameterCollectionBuilder<TSeries> series, IEnumerable<double> values)
        where TSeries : XySeries<Sample> => series
        .Add(static p => p.Items, Items(values))
        .Add(static p => p.XValue, static x => x.X)
        .Add(static p => p.Y, static x => x.Value)
        .Add(static p => p.Color, Own);

    private static void SetupRange<TSeries>(ComponentParameterCollectionBuilder<TSeries> series, IEnumerable<double> values)
        where TSeries : RangeSeries<Sample> => series
        .Add(static p => p.Items, Items(values))
        .Add(static p => p.XValue, static x => x.X)
        .Add(static p => p.Low, static x => x.Value / 2)
        .Add(static p => p.High, static x => x.Value);

    private static void AddArea(ComponentParameterCollectionBuilder<MusselChartView> chart, double[] values, Action<ComponentParameterCollectionBuilder<AreaSeries<Sample>>>? setup = null) =>
        chart.AddChildContent<AreaSeries<Sample>>(series =>
        {
            Setup(series, values);
            setup?.Invoke(series);
        });

    private static void AddBars(ComponentParameterCollectionBuilder<MusselChartView> chart, double[] values, Action<ComponentParameterCollectionBuilder<BarSeries<Sample>>>? setup = null) =>
        chart.AddChildContent<BarSeries<Sample>>(series =>
        {
            Setup(series, values);
            setup?.Invoke(series);
        });

    private IRenderedComponent<MusselChartView> RenderChart(Action<ComponentParameterCollectionBuilder<MusselChartView>> setup, ChartFillMode mode = ChartFillMode.Solid) =>
        Render<MusselChartView>(parameters =>
        {
            parameters.Add(static p => p.FillMode, mode);
            setup(parameters);
        });

    private sealed record Sample(double X, double Value);
}
