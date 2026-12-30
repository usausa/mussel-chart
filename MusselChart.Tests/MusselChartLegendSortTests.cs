namespace MusselChart;

using AngleSharp.Dom;

public sealed class MusselChartLegendSortTests : BunitContext
{
    private const string DescendingArrow = "0,0 3.6,3.6 7.2,0";

    private const string AscendingArrow = "0,3.6 3.6,0 7.2,3.6";

    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly double[] One = [1];

    private static readonly (string Title, double[] Values)[] Three = [("A", [0, 60]), ("B", [100, 0]), ("C", [40, 40])];

    public MusselChartLegendSortTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void ClickingAHeaderSortsDescendingThenAscendingThenNot()
    {
        var cut = RenderTable(Three);

        Header(cut, "Max").Click();

        Assert.Equal(["B", "A", "C"], Names(cut));
        Assert.Equal("descending", Header(cut, "Max").GetAttribute("aria-sort"));
        Assert.Contains("mussel-legend-sorted", Header(cut, "Max").ClassList);
        Assert.Equal(DescendingArrow, Header(cut, "Max").QuerySelector(".mussel-legend-arrow polyline")!.GetAttribute("points"));

        Header(cut, "Max").Click();

        Assert.Equal(["C", "A", "B"], Names(cut));
        Assert.Equal("ascending", Header(cut, "Max").GetAttribute("aria-sort"));
        Assert.Equal(AscendingArrow, Header(cut, "Max").QuerySelector(".mussel-legend-arrow polyline")!.GetAttribute("points"));

        Header(cut, "Max").Click();

        Assert.Equal(["A", "B", "C"], Names(cut));
        Assert.Empty(cut.FindAll("[aria-sort]"));
        Assert.Empty(cut.FindAll(".mussel-legend-arrow"));
        Assert.Empty(cut.FindAll(".mussel-legend-sorted"));
    }

    [Fact]
    public void ClickingAnotherHeaderSortsDescendingByThatColumn()
    {
        var cut = RenderTable(Three);
        Header(cut, "Max").Click();
        Header(cut, "Max").Click();

        Header(cut, "Mean").Click();

        Assert.Equal(["B", "C", "A"], Names(cut));
        Assert.Equal("descending", Header(cut, "Mean").GetAttribute("aria-sort"));
        Assert.Null(Header(cut, "Max").GetAttribute("aria-sort"));

        Header(cut, "Name").Click();

        Assert.Equal(["C", "B", "A"], Names(cut));
        Assert.Equal("descending", Header(cut, "Name").GetAttribute("aria-sort"));
    }

    [Fact]
    public void NamesAreComparedWithTheirNumbersAsNumbersAndWithoutCase()
    {
        var cut = RenderTable([("cpu10", One), ("Load", One), ("CPU9", One), ("load", One), ("cpu2", One)], enabled: false, mode: ChartSortMode.Ascending);

        Assert.Equal(["cpu2", "CPU9", "cpu10", "Load", "load"], Names(cut));
        Assert.Equal("ascending", Header(cut, "Name").GetAttribute("aria-sort"));
    }

    [Fact]
    public void RowsWithoutValuesInViewAreTheSmallest()
    {
        var cut = RenderTable([("A", [10]), ("B", []), ("C", [-30])]);

        Header(cut, "Max").Click();

        Assert.Equal(["A", "C", "B"], Names(cut));

        Header(cut, "Max").Click();

        Assert.Equal(["B", "C", "A"], Names(cut));
    }

    [Fact]
    public void RowsWithTheSameValueKeepTheOrderOfTheSeries()
    {
        var series = Enumerable.Range(0, 20).Select(static x => (Title: $"S{x:00}", Values: One)).ToArray();
        var cut = RenderTable(series);

        Header(cut, "Max").Click();

        Assert.Equal(series.Select(static x => x.Title), Names(cut));
    }

    [Fact]
    public void HeadersDoNothingUnlessSortingIsEnabled()
    {
        var cut = RenderTable(Three, enabled: false);

        Header(cut, "Max").Click();

        Assert.Equal(["A", "B", "C"], Names(cut));
        Assert.Empty(cut.FindAll("[aria-sort]"));
        Assert.DoesNotContain("mussel-legend-sortable", cut.Find(".mussel-legend-table").ClassList);
    }

    [Fact]
    public void TheSortGoesToTheBindingsAndStaysWhenTheParentPassesTheReportedValues()
    {
        var keys = new List<ChartLegendSortKey>();
        var modes = new List<ChartSortMode>();
        var cut = Render<MusselChartView>(parameters =>
        {
            Table(parameters, Three);
            parameters
                .Add(static p => p.LegendSortByChanged, keys.Add)
                .Add(static p => p.LegendSortModeChanged, modes.Add);
        });

        Header(cut, "Max").Click();
        Header(cut, "Max").Click();
        Header(cut, "Name").Click();

        Assert.Equal([ChartLegendSortKey.Max, ChartLegendSortKey.Name], keys);
        Assert.Equal([ChartSortMode.Descending, ChartSortMode.Ascending, ChartSortMode.Descending], modes);

        cut.Render(parameters => parameters
            .Add(static p => p.LegendSortBy, keys[^1])
            .Add(static p => p.LegendSortMode, modes[^1]));

        Assert.Equal(["C", "B", "A"], Names(cut));

        cut.Render(static parameters => parameters.Add(static p => p.LegendSortMode, ChartSortMode.Ascending));

        Assert.Equal(["A", "B", "C"], Names(cut));
        Assert.Equal("ascending", Header(cut, "Name").GetAttribute("aria-sort"));
    }

    [Fact]
    public void ASortByAColumnThatIsNotShownKeepsTheOrder()
    {
        var cut = RenderTable(Three, key: ChartLegendSortKey.Mean, mode: ChartSortMode.Descending, values: ChartLegendValues.Max);

        Assert.Equal(["A", "B", "C"], Names(cut));
        Assert.Empty(cut.FindAll("[aria-sort]"));
    }

    [Fact]
    public void TheListIsNotSorted()
    {
        var cut = RenderTable(Three, mode: ChartSortMode.Descending, legendMode: ChartLegendMode.List);

        Assert.Equal(["A", "B", "C"], cut.FindAll(".mussel-legend-item").Select(static x => x.ChildNodes.OfType<IText>().Single(static text => !String.IsNullOrWhiteSpace(text.Data)).Data.Trim()));
    }

    [Fact]
    public void EveryValueOfASeriesHasItsColumn()
    {
        var cut = RenderTable([("A", [10, 1500, 40, Double.NaN, 25])], values: (ChartLegendValues)511);

        Assert.Equal(["Name", "Last *", "First *", "Min", "Max", "Mean", "Total", "Count", "Range", "Difference"], cut.FindAll("th").Select(static x => x.TextContent.Trim()));
        Assert.Equal(["A", "25", "10", "10", "1,500", "393.75", "1,575", "4", "1,490", "15"], cut.FindAll("tbody td").Select(static x => x.TextContent.Trim()));
    }

    [Theory]
    [InlineData("First *", "B", "C", "A")]
    [InlineData("Total", "B", "C", "A")]
    [InlineData("Count", "A", "B", "C")]
    [InlineData("Range", "B", "A", "C")]
    [InlineData("Difference", "A", "C", "B")]
    public void EachColumnIsSortedByItsValue(string header, string first, string second, string third)
    {
        var cut = RenderTable(Three, values: (ChartLegendValues)511);

        Header(cut, header).Click();

        Assert.Equal([first, second, third], Names(cut));
    }

    [Fact]
    public void TheCountIsAWholeNumberWithoutTheFormatOfTheValues()
    {
        var cut = Render<MusselChartView>(static parameters =>
        {
            Table(parameters, [("A", [1, 2, 3])], values: ChartLegendValues.Count | ChartLegendValues.Total);
            parameters.AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.LabelFormat, "0.0 'ms'"));
        });

        Assert.Equal(["A", "6.0 ms", "3"], cut.FindAll("tbody td").Select(static x => x.TextContent.Trim()));
    }

    [Fact]
    public void TheListShowsTheValuesAfterTheName()
    {
        var cut = RenderTable([("A", [10, 40, 25]), ("B", [Double.NaN])], values: ChartLegendValues.Last | ChartLegendValues.Max | ChartLegendValues.Count, legendMode: ChartLegendMode.List);

        var items = cut.FindAll(".mussel-legend-item");
        Assert.Equal(["Last *: 25", "Max: 40", "Count: 3"], items[0].QuerySelectorAll(".mussel-legend-value").Select(static x => x.TextContent));
        Assert.Empty(items[1].QuerySelectorAll(".mussel-legend-value"));
    }

    [Fact]
    public void TheListWithoutValuesHasOnlyTheNames()
    {
        var cut = RenderTable(Three, values: ChartLegendValues.None, legendMode: ChartLegendMode.List);

        Assert.Equal(["A", "B", "C"], cut.FindAll(".mussel-legend-item").Select(static x => x.TextContent.Trim()));
        Assert.Empty(cut.FindAll(".mussel-legend-value"));
    }

    private static IElement Header(IRenderedComponent<MusselChartView> cut, string text) =>
        cut.FindAll("th").Single(x => x.TextContent.Trim() == text);

    private static List<string> Names(IRenderedComponent<MusselChartView> cut) =>
        cut.FindAll("tbody tr").Select(static x => x.QuerySelector("td")!.TextContent.Trim()).ToList();

    private static void Table(
        ComponentParameterCollectionBuilder<MusselChartView> parameters,
        IEnumerable<(string Title, double[] Values)> series,
        bool enabled = true,
        ChartLegendSortKey key = ChartLegendSortKey.Name,
        ChartSortMode mode = ChartSortMode.None,
        ChartLegendValues values = ChartLegendValues.Max | ChartLegendValues.Mean,
        ChartLegendMode legendMode = ChartLegendMode.Table)
    {
        parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.LegendVisible, true)
            .Add(static p => p.LegendMode, legendMode)
            .Add(static p => p.LegendValues, values)
            .Add(static p => p.LegendSortEnabled, enabled)
            .Add(static p => p.LegendSortBy, key)
            .Add(static p => p.LegendSortMode, mode);
        foreach (var (title, points) in series)
        {
            var items = points.Select(static (x, i) => new Sample(Start.AddSeconds(i), x)).ToArray();
            parameters.AddChildContent<LineSeries<Sample>>(child => child
                .Add(static p => p.Items, items)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.Title, title));
        }
    }

    private IRenderedComponent<MusselChartView> RenderTable(
        IEnumerable<(string Title, double[] Values)> series,
        bool enabled = true,
        ChartLegendSortKey key = ChartLegendSortKey.Name,
        ChartSortMode mode = ChartSortMode.None,
        ChartLegendValues values = ChartLegendValues.Max | ChartLegendValues.Mean,
        ChartLegendMode legendMode = ChartLegendMode.Table) =>
        Render<MusselChartView>(parameters => Table(parameters, series, enabled, key, mode, values, legendMode));
}
