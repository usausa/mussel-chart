namespace MusselChart;

public sealed class MusselChartSummaryTests : BunitContext
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly Sample[] Items =
    [
        new(Start, 40, 7),
        new(Start.AddSeconds(1), 90, 3),
        new(Start.AddSeconds(2), 10, 8),
        new(Start.AddSeconds(3), 90, 5),
        new(Start.AddSeconds(4), 10, 2)
    ];

    private static readonly CultureInfo English = CultureInfo.GetCultureInfo("en-US");

    private static readonly CultureInfo Japanese = CultureInfo.GetCultureInfo("ja-JP");

    public MusselChartSummaryTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void ASeriesIsSummedUpWithTheFirstOfItsLargestAndSmallestValues()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, English)
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Items, static x => x.Value, "CPU")));

        Assert.Equal(("img", "CPU: 5 points, max 90 (00:00:01), min 10 (00:00:02)"), Summary(cut));
    }

    [Fact]
    public void TheSummaryIsInJapaneseWhenTheCultureIsJapanese()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, Japanese)
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Items, static x => x.Value, "CPU"))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Items, static x => x.Other, null)));

        Assert.Equal("CPU、5 点、最大 90（00:00:01）、最小 10（00:00:02）。系列 2、5 点、最大 8（00:00:02）、最小 2（00:00:04）", Summary(cut).Label);
    }

    [Fact]
    public void WithoutACultureTheLanguageFollowsTheDisplayCultureAndTheNumbersTheCurrentCulture()
    {
        Sample[] items = [new(Start, 1234.5), new(Start.AddSeconds(1), 0.5)];
        var culture = CultureInfo.CurrentCulture;
        var uiCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            CultureInfo.CurrentUICulture = Japanese;
            var japanese = Render<MusselChartView>(parameters => parameters
                .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
                .AddChildContent<LineSeries<Sample>>(series => Line(series, items, static x => x.Value, "CPU").Add(static p => p.ValueFormat, "N1")));
            CultureInfo.CurrentCulture = Japanese;
            CultureInfo.CurrentUICulture = English;
            var english = Render<MusselChartView>(parameters => parameters
                .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
                .AddChildContent<LineSeries<Sample>>(series => Line(series, items, static x => x.Value, "CPU").Add(static p => p.ValueFormat, "N1")));

            Assert.Equal("CPU、2 点、最大 1.234,5（00:00:00）、最小 0,5（00:00:01）", Summary(japanese).Label);
            Assert.Equal("CPU: 2 points, max 1,234.5 (00:00:00), min 0.5 (00:00:01)", Summary(english).Label);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }
    }

    [Fact]
    public void UntitledSeriesAreNumberedByTheirPlaceOnlyWhileSeveralAreShown()
    {
        var single = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, English)
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Items, static x => x.Value, null))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Items, static x => x.Other, "Hidden").Add(static p => p.IsVisible, false)));
        var several = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, English)
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Items, static x => x.Value, null))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Items, static x => x.Other, "Hidden").Add(static p => p.IsVisible, false))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Items, static x => x.Other, null)));

        Assert.Equal("5 points, max 90 (00:00:01), min 10 (00:00:02)", Summary(single).Label);
        Assert.Equal("Series 1: 5 points, max 90 (00:00:01), min 10 (00:00:02); Series 3: 5 points, max 8 (00:00:02), min 2 (00:00:04)", Summary(several).Label);
    }

    [Fact]
    public void OnePointIsCountedInTheSingular()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, English)
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, [new(Start.AddHours(12), 5)], static x => x.Value, "CPU")));

        Assert.Equal("CPU: 1 point, max 5 (12:00), min 5 (12:00)", Summary(cut).Label);
    }

    [Fact]
    public void CategoriesAreNamedAndARangeBarIsMeasuredFromItsLowEnd()
    {
        CategoryItem[] items = [new("A", 10, 30), new("B", 5, 20), new("C", 40, 15)];

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, English)
            .AddChildContent<RangeBarSeries<CategoryItem>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Low, static x => x.Value)
                .Add(static p => p.High, static x => x.Other)
                .Add(static p => p.Title, "Range")));

        Assert.Equal("Range: 3 points, max 40 (C), min 5 (B)", Summary(cut).Label);
    }

    [Fact]
    public void ANumberIsWrittenWithTheFormatsOfTheSeriesAndTheAxis()
    {
        PointItem[] items = [new(1, 4), new(2, 9), new(3, 1)];

        var formats = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, English)
            .AddChildContent<NumericXAxis>(static axis => axis.Add(static p => p.LabelFormat, "{0:N1} km"))
            .AddChildContent<LineSeries<PointItem>>(series => Points(series, items).Add(static p => p.ValueFormat, "{0:N0} t")));
        var formatters = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, English)
            .AddChildContent<NumericXAxis>(static axis => axis.Add(static p => p.LabelFormatter, static x => $"#{x}"))
            .AddChildContent<LineSeries<PointItem>>(series => Points(series, items).Add(static p => p.ValueFormatter, static x => $"{x} kg")));
        var axis = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, English)
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.LabelFormat, "{0}%"))
            .AddChildContent<LineSeries<PointItem>>(series => Points(series, items)));

        Assert.Equal("Load: 3 points, max 9 t (2.0 km), min 1 t (3.0 km)", Summary(formats).Label);
        Assert.Equal("Load: 3 points, max 9 kg (#2), min 1 kg (#3)", Summary(formatters).Label);
        Assert.Equal("Load: 3 points, max 9% (2), min 1% (3)", Summary(axis).Label);
    }

    [Fact]
    public void TimesAreWrittenInTheZoneWithThePrecisionOfTheTooltip()
    {
        var hour = Start.AddHours(14);
        Sample[] items = [new(hour, 5), new(hour.AddHours(1), 9), new(hour.AddHours(2), 1)];

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, English)
            .Add(static p => p.TimeZone, TimeZoneInfo.FindSystemTimeZoneById("Asia/Tokyo"))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, items, static x => x.Value, null)));

        Assert.Equal("M/d HH:mm", cut.Find(".mussel-chart").GetAttribute("data-time-format"));
        Assert.Equal("3 points, max 9 (1/2 00:00), min 1 (1/2 01:00)", Summary(cut).Label);
    }

    [Fact]
    public void PointsOutsideTheWindowAreLeftOut()
    {
        Sample[] items = [new(Start, 100), new(Start.AddSeconds(1), 50), new(Start.AddSeconds(2), 20), new(Start.AddSeconds(3), 60), new(Start.AddSeconds(4), 0)];

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, English)
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<DateTimeAxis>(static axis => axis.Add(static p => p.Minimum, Start.AddSeconds(1)).Add(static p => p.Maximum, Start.AddSeconds(3)))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, items, static x => x.Value, null)));

        Assert.Equal("3 points, max 60 (00:00:03), min 20 (00:00:02)", Summary(cut).Label);
    }

    [Fact]
    public void ValuesOfAPercentStackDoNotTakeTheFormatOfItsAxis()
    {
        CategoryItem[] items = [new("A", 10), new("B", 20)];

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, English)
            .Add(static p => p.StackMode, ChartStackMode.Percent)
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.LabelFormat, "{0}%"))
            .AddChildContent<BarSeries<CategoryItem>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.Category, static x => x.Name)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.StackGroup, "total")
                .Add(static p => p.Title, "Store")));

        Assert.Equal("Store: 2 points, max 20 (B), min 10 (A)", Summary(cut).Label);
    }

    [Fact]
    public void ALabelOfTheApplicationReplacesTheSummary()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, English)
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Items, static x => x.Value, "CPU")));
        var labelled = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, English)
            .AddUnmatched("aria-labelledby", "title")
            .AddChildContent<LineSeries<Sample>>(series => Line(series, Items, static x => x.Value, "CPU")));

        Assert.Equal("img", Summary(cut).Role);
        cut.Render(static parameters => parameters.AddUnmatched("aria-label", "Room"));
        Assert.Equal("Room", cut.Find(".mussel-chart").GetAttribute("aria-label"));
        Assert.Equal((null, null), Summary(cut));
        Assert.Equal((null, null), Summary(labelled));
    }

    [Fact]
    public void AChartWithoutDataHasNoSummary()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, English)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, [], static x => x.Value, "CPU")));

        Assert.Equal((null, null), Summary(cut));
    }

    private static ComponentParameterCollectionBuilder<LineSeries<Sample>> Line(ComponentParameterCollectionBuilder<LineSeries<Sample>> series, Sample[] items, Func<Sample, double> y, string? title) =>
        series
            .Add(static p => p.Items, items)
            .Add(static p => p.X, static x => x.Time)
            .Add(static p => p.Y, y)
            .Add(static p => p.Title, title);

    private static ComponentParameterCollectionBuilder<LineSeries<PointItem>> Points(ComponentParameterCollectionBuilder<LineSeries<PointItem>> series, PointItem[] items) =>
        series
            .Add(static p => p.Items, items)
            .Add(static p => p.XValue, static x => x.X)
            .Add(static p => p.Y, static x => x.Y)
            .Add(static p => p.Title, "Load");

    private static (string? Role, string? Label) Summary(IRenderedComponent<MusselChartView> cut)
    {
        var svg = cut.Find("svg.mussel-chart-svg");
        return (svg.GetAttribute("role"), svg.GetAttribute("aria-label"));
    }
}
