namespace MusselChart;

using System.Collections;

using MusselChart.Internal;

public sealed class MusselChartPassTests : BunitContext
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public MusselChartPassTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    public static TheoryData<string> Names => [.. Charts.Keys];

    private static Dictionary<string, (string? Position, string? Value, Action<ComponentParameterCollectionBuilder<MusselChartView>, Func<IReadOnlyList<Sample>>> Build)> Charts { get; } = new(StringComparer.Ordinal)
    {
        ["PlainBars"] = (null, null, static (p, items) => Bars(p, items(), static x => x.Value)),
        ["BarsWithoutHeight"] = (null, null, static (p, items) => Bars(p.Add(static x => x.Height, 0), items(), static x => x.Value)),
        ["LargeBars"] = (null, "0.001", static (p, items) => Bars(p, items(), static x => x.Value * 1e7)),
        ["BarsAtTheEdgeOfTheRule"] = (null, "0.1", static (p, items) => Bars(p.Add(static x => x.Height, 260), items(), static x => x.Value * 45000)),
        ["BarsFarFromZero"] = (null, "0.1", static (p, items) => Bars(p, items(), static x => x.Value + 1e6)),
        ["LargeStack"] = (null, "0.1", static (p, items) => Stack(p, items, 20000)),
        ["LargeStackBelowZero"] = (null, "0.1", static (p, items) => Stack(p, items, -20000)),
        ["PercentOfALargeStack"] = (null, null, static (p, items) => Stack(p.Add(static x => x.StackMode, ChartStackMode.Percent), items, 1e7)),
        ["LargeLowsOfRangeBars"] = (null, "0.001", static (p, items) => p.AddChildContent<RangeBarSeries<Sample>>(series => series.Add(static x => x.Items, items()).Add(static x => x.X, static x => x.Time).Add(static x => x.Low, static x => x.Value * -1e7).Add(static x => x.High, static x => x.Value))),
        ["LogOfLargeValues"] = (null, null, static (p, items) => Line(p.AddChildContent<NumericAxis>(static axis => axis.Add(static x => x.ScaleDistribution, ChartScaleDistribution.Log)), items(), static x => Math.Pow(10, x.Value * 2))),
        ["LineWithValuesFarAboveTheRange"] = (null, "0.1", static (p, items) => Line(p.AddChildContent<NumericAxis>(static axis => axis.Add(static x => x.Minimum, 0).Add(static x => x.Maximum, 2400)), items(), static x => x.Value > 4 ? 5e7 : x.Value)),
        ["LargeAnnotation"] = (null, "0.01", static (p, items) => Line(p.Add(static x => x.Annotations, [new ChartReferenceLine { Value = 1e7 }]), items(), static x => x.Value)),
        ["LargeHiddenSeries"] = (null, null, static (p, items) => Line(p.AddChildContent<LineSeries<Sample>>(static series => series.Add(static x => x.Items, Samples(TimeSpan.FromSeconds(1))).Add(static x => x.X, static x => x.Time).Add(static x => x.Y, static x => x.Value * 1e7).Add(static x => x.IsVisible, false)), items(), static x => x.Value)),
        ["Year"] = ("0.01", null, static (p, items) => Line(p, items(), static x => x.Value, 18 * 86400)),
        ["WindowAtTheStartOfAYear"] = ("0.1", null, static (p, items) => Line(p.AddChildContent<DateTimeAxis>(static axis => axis.Add(static x => x.Minimum, Start).Add(static x => x.Maximum, Start.AddDays(2))), items(), static x => x.Value * 100, 18 * 86400)),
        ["WideNumbers"] = ("0.0001", null, static (p, items) => Numbers(p, items(), 1e8)),
        ["NarrowNumbers"] = ("1000", null, static (p, items) => Numbers(p, items(), 1e-4))
    };

    [Theory]
    [MemberData(nameof(Names))]
    public void TheFirstPictureTakesOnePassAtTheScaleOfItsNumbers(string name)
    {
        var (position, value, build) = Charts[name];
        List<CountedItems> counted = [];

        var cut = Render<MusselChartView>(parameters => build(parameters.Add(static p => p.TimeZone, TimeZoneInfo.Utc), () =>
        {
            counted.Add(new CountedItems(Samples(TimeSpan.FromSeconds(1))));
            return counted[^1];
        }));

        Assert.All(counted, static x => Assert.Equal(1, x.Passes));
        Assert.Equal(position, cut.Find("svg.mussel-chart-svg").GetAttribute("data-position-scale"));
        Assert.Equal(value, cut.Find("svg.mussel-chart-svg").GetAttribute("data-value-scale"));
    }

    [Fact]
    public void LargeValuesOfTheSecondAxisTakeOnePass()
    {
        var items = new CountedItems(Samples(TimeSpan.FromSeconds(1)));

        var cut = Render<MusselChartView>(parameters => Line(parameters, Samples(TimeSpan.FromSeconds(1)), static x => x.Value)
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => series.Add(static x => x.Items, items).Add(static x => x.X, static x => x.Time).Add(static x => x.Y, static x => x.Value * 1e7).Add(static x => x.YAxis, ChartAxisTarget.Secondary)));

        Assert.Equal(1, items.Passes);
        Assert.Null(cut.Find("svg.mussel-chart-svg").GetAttribute("data-value-scale"));
        Assert.Equal("0.001", cut.Find("svg.mussel-chart-svg").GetAttribute("data-secondary-value-scale"));
    }

    [Fact]
    public async Task AWideChartOfOneCategoryTakesOnePass()
    {
        var items = new CountedItems(Samples(TimeSpan.FromSeconds(1)));
        var cut = Render<MusselChartView>(parameters => parameters
            .AddChildContent<BarSeries<Sample>>(series => series.Add(static x => x.Items, items).Add(static x => x.Category, static _ => "A").Add(static x => x.Y, static x => x.Value)));
        var passes = items.Passes;

        await cut.InvokeAsync(() => cut.Instance.OnResize(2000));

        Assert.Equal(passes + 1, items.Passes);
        Assert.Null(cut.Find("svg.mussel-chart-svg").GetAttribute("data-position-scale"));
    }

    [Fact]
    public async Task NewPointsOfAZoomedChartTakeOnePassAtTheScaleOfTheZoom()
    {
        var cut = Render<MusselChartView>(static parameters => Line(parameters, Samples(TimeSpan.FromSeconds(1)), static x => x.Value)
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.ValueZoomEnabled, true));
        await cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnValueZoomAsync(100, 101));
        Assert.Equal("100", cut.Find("svg.mussel-chart-svg").GetAttribute("data-value-scale"));

        var items = new CountedItems(Samples(TimeSpan.FromSeconds(2)));
        cut.FindComponent<LineSeries<Sample>>().Render(parameters => parameters.Add(static p => p.Items, items));
        cut.Render();

        Assert.Equal("100", cut.Find("svg.mussel-chart-svg").GetAttribute("data-value-scale"));
        Assert.Equal(1, items.Passes);
    }

    private static Sample[] Samples(TimeSpan step) => [.. Enumerable.Range(0, 21).Select(x => new Sample(Start + (step * x), 1 + (x % 5), x))];

    private static ComponentParameterCollectionBuilder<MusselChartView> Line(ComponentParameterCollectionBuilder<MusselChartView> parameters, IReadOnlyList<Sample> items, Func<Sample, double> value, int step = 1) =>
        parameters.AddChildContent<LineSeries<Sample>>(series => series.Add(static x => x.Items, items).Add(static x => x.X, x => Start.AddSeconds(x.Other * step)).Add(static x => x.Y, value));

    private static ComponentParameterCollectionBuilder<MusselChartView> Bars(ComponentParameterCollectionBuilder<MusselChartView> parameters, IReadOnlyList<Sample> items, Func<Sample, double> value, string? group = null) =>
        parameters.AddChildContent<BarSeries<Sample>>(series => series.Add(static x => x.Items, items).Add(static x => x.X, static x => x.Time).Add(static x => x.Y, value).Add(static x => x.StackGroup, group));

    private static void Stack(ComponentParameterCollectionBuilder<MusselChartView> parameters, Func<IReadOnlyList<Sample>> items, double factor)
    {
        for (var i = 0; i < 3; i++)
        {
            Bars(parameters, items(), x => x.Value * factor, "total");
        }
    }

    private static void Numbers(ComponentParameterCollectionBuilder<MusselChartView> parameters, IReadOnlyList<Sample> items, double step) =>
        parameters
            .AddChildContent<NumericXAxis>()
            .AddChildContent<LineSeries<Sample>>(series => series.Add(static x => x.Items, items).Add(static x => x.XValue, x => x.Other * step).Add(static x => x.Y, static x => x.Value));

    private sealed class CountedItems : IReadOnlyList<Sample>, IChartBuffer
    {
        private readonly Sample[] items;

        public CountedItems(Sample[] items)
        {
            this.items = items;
        }

        public int Passes { get; private set; }

        public int Count => items.Length;

        public Sample this[int index] => items[index];

        public IEnumerator<Sample> GetEnumerator() => ((IEnumerable<Sample>)items).GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator() => items.GetEnumerator();

        public ChartBufferMark Mark()
        {
            Passes++;
            return default;
        }
    }
}
