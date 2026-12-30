namespace MusselChart;

using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;

using AngleSharp.Dom;

using Microsoft.AspNetCore.Components.Web;

using MusselChart.Internal;

public sealed class MusselChartTooltipTests : BunitContext
{
    private static readonly PointItem[] Points = [new(0, 1234.5, 4), new(1, 20, 9), new(2, 30, 16)];

    public MusselChartTooltipTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData(true, true, ChartTrackballMode.Hover, true)]
    [InlineData(false, true, ChartTrackballMode.Hover, false)]
    [InlineData(true, false, ChartTrackballMode.Hover, false)]
    [InlineData(true, true, ChartTrackballMode.None, false)]
    public void ATooltipIsPinnedOnlyWhereItIsShown(bool enabled, bool visible, ChartTrackballMode mode, bool expected)
    {
        var chart = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TooltipPinEnabled, enabled)
            .Add(static p => p.TooltipVisible, visible)
            .Add(static p => p.TrackballMode, mode));
        var pie = Render<MusselPieChartView>(parameters => parameters
            .Add(static p => p.Items, [new ChartEntry("a", 1)])
            .Add(static p => p.TooltipPinEnabled, enabled)
            .Add(static p => p.TooltipVisible, visible)
            .Add(static p => p.TrackballMode, mode));

        Assert.Equal([expected, expected], [chart.Find(".mussel-chart").HasAttribute("data-pin"), pie.Find(".mussel-view-plot").HasAttribute("data-pin")]);
    }

    [Fact]
    public void TheTooltipIsPinnedByDefault() => Assert.True(Render<MusselChartView>().Find(".mussel-chart").HasAttribute("data-pin"));

    [Fact]
    public void TheRowsFollowTheOrderOfTheSeriesWithTheMarkersLast()
    {
        var cut = Render<MusselChartView>(static parameters => parameters
            .AddChildContent<ScatterSeries<PointItem>>(static series => Scatter(series, Points).Add(static p => p.Title, "a").Add(static p => p.Color, "#111111"))
            .AddChildContent<LineSeries<PointItem>>(static series => Line(series, Points).Add(static p => p.Title, "b").Add(static p => p.Color, "#222222"))
            .AddChildContent<BubbleSeries<PointItem>>(static series => Bubble(series, Points).Add(static p => p.Title, "c").Add(static p => p.Color, "#333333"))
            .AddChildContent<LineSeries<PointItem>>(static series => Line(series, Points).Add(static p => p.Title, "d").Add(static p => p.IsVisible, false))
            .AddChildContent<BarSeries<PointItem>>(static series => Bar(series, Points).Add(static p => p.Color, "#444444")));

        var tip = cut.Tip(1)!;

        Assert.Equal("1", tip.Title);
        Assert.Equal([new ChartTipRow("#222222", "b", "20"), new ChartTipRow("#444444", string.Empty, "20"), new ChartTipRow("#111111", "a", "20"), new ChartTipRow("#333333", "c", "20 (9)")], tip.Rows);
    }

    [Theory]
    [InlineData(null, false, null, false, "1.234,5")]
    [InlineData(null, false, "0.00 V", false, "1234,50 V")]
    [InlineData(null, false, null, true, "<1234.5>")]
    [InlineData("{0:N1} kg", false, "0.00 V", true, "1.234,5 kg")]
    [InlineData(null, true, "0.00 V", true, "[1234.5]")]
    public void ValuesTakeTheFormatOfTheirSeriesAndThenOfTheAxisInTheCultureOfTheChart(string? format, bool formatter, string? axisFormat, bool axisFormatter, string expected)
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.GetCultureInfo("de-DE"))
            .AddChildContent<NumericAxis>(axis => axis.Add(static p => p.LabelFormat, axisFormat).Add(static p => p.LabelFormatter, axisFormatter ? static x => String.Create(CultureInfo.InvariantCulture, $"<{x}>") : null))
            .AddChildContent<LineSeries<PointItem>>(series => Line(series, Points).Add(static p => p.ValueFormat, format).Add(static p => p.ValueFormatter, formatter ? static x => String.Create(CultureInfo.InvariantCulture, $"[{x}]") : null)));

        Assert.Equal([expected], cut.Tip(0)!.Values);
    }

    [Theory]
    [InlineData(null, false, "1.500")]
    [InlineData("0.0 km", false, "1500,0 km")]
    [InlineData(null, true, "#1500")]
    public void TheTitleTakesTheFormatOfANumericXAxis(string? format, bool formatter, string expected)
    {
        PointItem[] items = [new(1500, 1), new(2500, 2)];

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.GetCultureInfo("de-DE"))
            .AddChildContent<NumericXAxis>(axis => axis.Add(static p => p.LabelFormat, format).Add(static p => p.LabelFormatter, formatter ? static x => String.Create(CultureInfo.InvariantCulture, $"#{x}") : null))
            .AddChildContent<LineSeries<PointItem>>(series => Line(series, items)));

        Assert.Equal(expected, cut.Tip(1500 - Number(cut.Find("svg"), "data-base"))!.Title);
    }

    [Fact]
    public void TheTitleOfACategoryIsItsName()
    {
        CategoryItem[] items = [new("North", 1), new("\"South\"", 2)];

        var cut = Render<MusselChartView>(parameters => parameters
            .AddChildContent<BarSeries<CategoryItem>>(series => series.Add(static p => p.Items, items).Add(static p => p.Category, static x => x.Name).Add(static p => p.Y, static x => x.Value)));

        Assert.Equal(["North", "\"South\""], cut.TipTitles(0, 1));
    }

    [Theory]
    [InlineData("line")]
    [InlineData("step")]
    [InlineData("dense")]
    [InlineData("bars")]
    [InlineData("scatter")]
    [InlineData("year")]
    [InlineData("thirds")]
    [InlineData("far thirds")]
    [InlineData("tiny")]
    [InlineData("far")]
    [InlineData("reversed")]
    [InlineData("log")]
    [InlineData("horizontal")]
    public void EveryPlaceWrittenInTheDrawingHasTheTooltipOfItsPoint(string name)
    {
        var (count, x, build) = Drawings[name];
        var items = Enumerable.Range(0, count).Select(i => new PointItem(x(i), 1 + ((i * 7919) % 1000))).ToArray();

        var cut = Render<MusselChartView>(parameters => build(parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture), items));

        var places = WrittenPlaces(cut);
        Assert.NotEmpty(places);
        var tips = places.Select(place => Tip(cut, place)!).ToList();
        var known = items.Select(static p => (p.X, Text: p.Y.ToString("0", CultureInfo.InvariantCulture))).ToHashSet();
        var shown = tips.Select(static tip => (X: Double.Parse(tip.Title, CultureInfo.InvariantCulture), Text: tip.Values.Single()!)).ToList();
        Assert.All(shown, tip => Assert.Contains(tip, known));
        Assert.Equal(places.Count, shown.Distinct().Count());
        Assert.Equal(places.Order(), places.Zip(shown).OrderBy(static p => p.Second.X).Select(static p => p.First));
    }

    [Fact]
    public void AQuestionAboutAnEarlierDrawingHasNoAnswer()
    {
        var cut = Render<MusselChartView>(static parameters => parameters
            .AddChildContent<LineSeries<PointItem>>(static series => Line(series, Points))
            .AddChildContent<ScatterSeries<PointItem>>(static series => Scatter(series, Points)));

        var chart = cut.Instance;
        Assert.NotNull(chart.CreateTooltip("0", null, 1));
        Assert.Null(chart.CreateTooltip("1", null, 1));
        Assert.Null(chart.CreateTooltip("0", "0.1", 1));
        var y = Number(cut.FindAll(".mussel-markers circle")[1], "data-y");
        Assert.NotNull(chart.CreatePointTooltip("0", null, 0, 1, y));
        Assert.Null(chart.CreatePointTooltip("1", null, 0, 1, y));
        Assert.Null(chart.CreatePointTooltip("0", "0.1", 0, 1, y));
    }

    [Fact]
    public void AChartWrittenFromAnotherPlaceAnswersOnlyForItsNewBase()
    {
        var buffer = new ChartRingBuffer<PointItem>(100);
        for (var i = 0; i < 20; i++)
        {
            buffer.Push(new PointItem(i, i));
        }

        var cut = Render<MusselChartView>(parameters => parameters
            .AddChildContent<NumericXAxis>()
            .AddChildContent<LineSeries<PointItem>>(series => Line(series, buffer)));
        var before = cut.Find("svg").GetAttribute("data-base")!;

        for (var i = 0; i < 20; i++)
        {
            buffer.Push(new PointItem(5e7 + i, i));
        }

        cut.FindComponent<NumericXAxis>().Render(static parameters => parameters.Add(static p => p.Minimum, 5e7).Add(static p => p.Maximum, 5e7 + 19));

        var origin = Number(cut.Find("svg"), "data-base");
        Assert.NotEqual(before, cut.Find("svg").GetAttribute("data-base"));
        Assert.Equal(["7"], cut.Tip(5e7 + 7 - origin)!.Values);
        Assert.Null(cut.Instance.CreateTooltip(before, cut.Find("svg").GetAttribute("data-position-scale"), 7));
    }

    [Fact]
    public void APlaceWithoutAPointHasNoTooltipAndASeriesWithoutOneHasNoRow()
    {
        PointItem[] gap = [new(0, 1), new(1, Double.NaN), new(2, 3), new(4, 5)];

        var single = Render<MusselChartView>(parameters => parameters.AddChildContent<LineSeries<PointItem>>(series => Line(series, gap)));
        var pair = Render<MusselChartView>(parameters => parameters
            .AddChildContent<LineSeries<PointItem>>(series => Line(series, gap).Add(static p => p.Title, "a"))
            .AddChildContent<BarSeries<PointItem>>(series => Bar(series, Points).Add(static p => p.Title, "b")));

        Assert.Null(single.Tip(1));
        Assert.Null(single.Tip(3));
        Assert.Null(single.Tip(1.9995));
        Assert.Equal(["b"], pair.Tip(1)!.Names);
        Assert.Equal(["a", "b"], pair.Tip(2)!.Names);
        Assert.Equal(["a"], pair.Tip(4)!.Names);
    }

    [Fact]
    public void ABarTooThinToDrawAndAMarkerPastTheEndOfThePlotHaveNoRow()
    {
        PointItem[] bubbles = [new(-0.1, 5, 100), new(5, 5, 50)];

        var bars = Render<MusselChartView>(parameters => parameters
            .AddChildContent<BarSeries<PointItem>>(static series => Bar(series, [new(0, 100), new(1, 100)]).Add(static p => p.StackGroup, "s").Add(static p => p.Title, "a"))
            .AddChildContent<BarSeries<PointItem>>(static series => Bar(series, [new(0, 0.001), new(1, 50)]).Add(static p => p.StackGroup, "s").Add(static p => p.Title, "b"))
            .AddChildContent<BarSeries<PointItem>>(static series => Bar(series, [new(0, 100), new(1, 100)]).Add(static p => p.StackGroup, "s").Add(static p => p.Title, "c")));
        var markers = Render<MusselChartView>(parameters => parameters
            .AddChildContent<NumericXAxis>(static axis => axis.Add(static p => p.Minimum, 0).Add(static p => p.Maximum, 10))
            .AddChildContent<BubbleSeries<PointItem>>(series => Bubble(series, bubbles)));

        Assert.Equal(["a", "c"], bars.Tip(0)!.Names);
        Assert.Equal(["a", "b", "c"], bars.Tip(1)!.Names);
        var circles = markers.FindAll(".mussel-markers circle");
        Assert.Equal(["true", null], circles.Select(static x => x.GetAttribute("data-outside")));
        Assert.Null(markers.PointTip(circles[0]));
        Assert.Null(Tip(markers, Number(circles[0], "data-x")));
        Assert.Equal(["5 (50)"], markers.PointTip(circles[1])!.Values);
        Assert.Equal(["5 (50)"], Tip(markers, Number(circles[1], "data-x"))!.Values);
    }

    [Fact]
    public void TheLastPointOfAPlaceIsShownAsItsDotIs()
    {
        PointItem[] items = [new(0, 1), new(1, 2), new(1, 3), new(2, 4)];

        var cut = Render<MusselChartView>(parameters => parameters
            .AddChildContent<LineSeries<PointItem>>(series => Line(series, items))
            .AddChildContent<BarSeries<PointItem>>(series => Bar(series, items))
            .AddChildContent<ScatterSeries<PointItem>>(series => Scatter(series, items)));

        Assert.Equal(["3", "3", "3"], cut.Tip(1)!.Values);
    }

    [Fact]
    public void TheLastPointOfAPlaceIsShownWhenItsPointsSpanTwoPaths()
    {
        PointItem[] items = [.. Enumerable.Range(0, 60).Select(static i => new PointItem(i is >= 31 and < 40 ? 31 : i, i))];

        var cut = Render<MusselChartView>(parameters => parameters
            .AddChildContent<LineSeries<PointItem>>(series => Line(series, items)));

        Assert.Equal(2, cut.FindAll(".mussel-stroke path").Count);
        Assert.Equal(["39"], cut.Tip(31)!.Values);
    }

    [Fact]
    public void ATimeBetweenTwoMillisecondsHasTheTooltipOfItsPoint()
    {
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        PointItem[] items = [.. Enumerable.Range(0, 20).Select(static i => new PointItem(i, i))];

        var cut = Render<MusselChartView>(parameters => parameters
            .AddChildContent<LineSeries<PointItem>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, x => start.AddTicks((long)(x.X * 10004000)))
                .Add(static p => p.Y, static x => x.Y)));

        var places = WrittenPlaces(cut);
        Assert.Equal(20, places.Count);
        Assert.Equal(items.Select(static x => x.Y.ToString(CultureInfo.InvariantCulture)), places.Select(x => Tip(cut, x)!.Values.Single()));
    }

    [Fact]
    public void APointIsFoundByTheOrderOfItsSeriesAmongTheMarkersAndByItsPlace()
    {
        PointItem[] first = [new(0, 1, 10), new(2, 9, 30)];
        PointItem[] second = [new(1, 5, 1), new(1, 7, 2), new(1, 7, 30)];

        var cut = Render<MusselChartView>(parameters => parameters
            .AddChildContent<ScatterSeries<PointItem>>(series => Scatter(series, first).Add(static p => p.Title, "a").Add(static p => p.ValueFormat, "0.0"))
            .AddChildContent<LineSeries<PointItem>>(static series => Line(series, [new(0, 0), new(1, 5), new(2, 10)]))
            .AddChildContent<BubbleSeries<PointItem>>(series => Bubble(series, second).Add(static p => p.Title, "b").Add(static p => p.Color, "#123456")));

        var groups = cut.FindAll(".mussel-markers");
        Assert.Equal([new ChartTipRow("#123456", "b", "7 (30)")], cut.PointTip(groups[1].Children[0])!.Rows);
        Assert.Equal(["7 (30)", "7 (30)", "5 (1)"], groups[1].Children.Select(marker => cut.PointTip(marker)!.Values.Single()));
        Assert.Equal([("0", "1.0"), ("2", "9.0")], groups[0].Children.Select(marker => cut.PointTip(marker)!).Select(static x => (x.Title, x.Values.Single()!)));
        var (x, y) = (Number(groups[1].Children[2], "data-x"), Number(groups[1].Children[2], "data-y"));
        Assert.Null(cut.Instance.CreatePointTooltip("0", null, 0, x, y));
        Assert.Null(cut.Instance.CreatePointTooltip("0", null, 2, x, y));
        Assert.Null(cut.Instance.CreatePointTooltip("0", null, 1, x + 1, y));
        Assert.Null(cut.Instance.CreatePointTooltip("0", null, 1, x, y + 1));
    }

    [Fact]
    public async Task TheScriptGetsTheTextOfItsPointUntilTheChartIsDisposed()
    {
        var cut = Render<MusselChartView>(static parameters => parameters
            .AddChildContent<LineSeries<PointItem>>(static series => Line(series, Points).Add(static p => p.Title, "a").Add(static p => p.Color, "#111111"))
            .AddChildContent<ScatterSeries<PointItem>>(static series => Scatter(series, Points).Add(static p => p.Color, "#222222")));
        var bridge = new ChartScriptBridge(cut.Instance);
        var y = Number(cut.FindAll(".mussel-markers circle")[1], "data-y");

        Assert.Equal("""{"t":"1","r":[["#111111","a","20"],["#222222","","20"]]}""", await cut.InvokeAsync(() => bridge.OnTooltipAsync("0", null, 1)));
        Assert.Equal("""{"t":"1","r":[["#222222","","20"]]}""", await cut.InvokeAsync(() => bridge.OnPointTooltipAsync("0", null, 0, 1, y)));

        await cut.InvokeAsync(() => cut.Instance.DisposeAsync().AsTask());

        Assert.Null(await cut.InvokeAsync(() => bridge.OnTooltipAsync("0", null, 1)));
        Assert.Null(await cut.InvokeAsync(() => bridge.OnPointTooltipAsync("0", null, 0, 1, y)));
    }

    [Fact]
    public async Task AChartWithoutPlacesAnswersNothing()
    {
        var cut = Render<MusselPieChartView>();
        var bridge = new ChartScriptBridge(cut.Instance);

        Assert.Null(await cut.InvokeAsync(() => bridge.OnTooltipAsync("0", null, 1)));
        Assert.Null(await cut.InvokeAsync(() => bridge.OnPointTooltipAsync("0", null, 0, 1, 1)));
    }

    [Theory]
    [InlineData(ChartSortMode.None, "a", "b", "c", "d")]
    [InlineData(ChartSortMode.Ascending, "c", "a", "d", "b")]
    [InlineData(ChartSortMode.Descending, "b", "a", "d", "c")]
    public void TheRowsAreSortedByTheirValuesInTheOrderOfTheSeriesForEqualOnes(ChartSortMode mode, string first, string second, string third, string fourth)
    {
        var cut = Render<MusselChartView>(parameters =>
        {
            parameters.Add(static p => p.TooltipSortMode, mode);
            Add(parameters, "a", 20);
            Add(parameters, "b", 100);
            Add(parameters, "c", -5);
            Add(parameters, "d", 20);
        });

        Assert.Equal([first, second, third, fourth], cut.Tip(0)!.Names);

        static void Add(ComponentParameterCollectionBuilder<MusselChartView> parameters, string title, double value) =>
            parameters.AddChildContent<LineSeries<PointItem>>(series => Line(series, [new(0, value, 1)]).Add(static p => p.Title, title));
    }

    [Fact]
    public void TheRowsOfASortedTooltipAreThoseOfAnUnsortedOne()
    {
        var plain = Draw(ChartSortMode.None);
        var sorted = Draw(ChartSortMode.Descending);

        Assert.Equal(["30", "20", "20 (9)"], sorted.Tip(1)!.Values);
        Assert.Equivalent(plain.Tip(1)!.Rows, sorted.Tip(1)!.Rows);

        IRenderedComponent<MusselChartView> Draw(ChartSortMode mode) => Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TooltipSortMode, mode)
            .AddChildContent<BubbleSeries<PointItem>>(static series => Bubble(series, Points).Add(static p => p.Title, "bubble"))
            .AddChildContent<LineSeries<PointItem>>(static series => Line(series, Points).Add(static p => p.Title, "line"))
            .AddChildContent<BarSeries<PointItem>>(static series => Bar(series, [new(1, 30, 1)]).Add(static p => p.Title, "bar"))
            .AddChildContent<LineSeries<PointItem>>(static series => Line(series, Points).Add(static p => p.Title, "hidden").Add(static p => p.IsVisible, false)));
    }

    [Theory]
    [InlineData("size")]
    [InlineData("title")]
    [InlineData("format")]
    [InlineData("axis format")]
    [InlineData("culture")]
    [InlineData("refresh")]
    public async Task AChangeOfOnlyTheTextOfTheTooltipIsToldOnce(string change)
    {
        PointItem[] items = [new(0, 1.5, 5), new(1, 2.5, 10)];
        var cut = Render<MusselChartView>(chart => Build(chart, string.Empty));
        var marker = cut.FindAll(".mussel-markers circle")[0];
        var (x, y) = (Number(marker, "data-x"), Number(marker, "data-y"));
        var before = cut.Instance.CreatePointTooltip("0", null, 0, x, y);
        var drawn = cut.Find("svg").InnerHtml;

        await Change();

        Assert.Equal("1", Version(cut));
        Assert.Equal(drawn, cut.Find("svg").InnerHtml);
        await Change();
        Assert.Equal("1", Version(cut));
        var after = cut.Instance.CreatePointTooltip("0", null, 0, x, y);
        Assert.NotNull(after);
        Assert.NotEqual(before, after);
        cut.Render(parameters => Build(parameters, change));
        Assert.Equal("1", Version(cut));
        cut.Render(parameters => Build(parameters, string.Empty));
        Assert.Equal("2", Version(cut));

        Task Change()
        {
            if (change != "refresh")
            {
                cut.Render(parameters => Build(parameters, change));
                return Task.CompletedTask;
            }

            items[0] = items[0] with { Size = 10 };
            items[1] = items[1] with { Size = 20 };
            return cut.Instance.RefreshAsync();
        }

        void Build(ComponentParameterCollectionBuilder<MusselChartView> chart, string changed)
        {
            if ((change == "refresh") && (changed.Length == 0))
            {
                items = [new(0, 1.5, 5), new(1, 2.5, 10)];
            }

            chart
                .Add(static p => p.LegendVisible, false)
                .Add(static p => p.Culture, CultureInfo.GetCultureInfo(changed == "culture" ? "de-DE" : "en-US"))
                .Add(static p => p.ChildContent, builder =>
                {
                    builder.OpenComponent<NumericXAxis>(0);
                    builder.AddComponentParameter(1, nameof(NumericXAxis.LabelsVisible), false);
                    builder.AddComponentParameter(2, nameof(NumericXAxis.LabelFormat), changed == "axis format" ? "0.00" : "0.0");
                    builder.CloseComponent();
                    builder.OpenComponent<NumericAxis>(3);
                    builder.AddComponentParameter(4, nameof(NumericAxis.LabelsVisible), false);
                    builder.CloseComponent();
                    builder.OpenComponent<BubbleSeries<PointItem>>(5);
                    builder.AddComponentParameter(6, nameof(BubbleSeries<>.Items), changed == "size" ? [new PointItem(0, 1.5, 10), new PointItem(1, 2.5, 20)] : items);
                    builder.AddComponentParameter(7, nameof(BubbleSeries<>.XValue), static (PointItem x) => x.X);
                    builder.AddComponentParameter(8, nameof(BubbleSeries<>.Y), static (PointItem x) => x.Y);
                    builder.AddComponentParameter(9, nameof(BubbleSeries<>.Size), static (PointItem x) => x.Size);
                    builder.AddComponentParameter(10, nameof(BubbleSeries<>.Title), changed == "title" ? "b" : "a");
                    builder.AddComponentParameter(11, nameof(BubbleSeries<>.ValueFormat), changed == "format" ? "0.00" : "0.0");
                    builder.CloseComponent();
                });
        }
    }

    [Theory]
    [InlineData("culture")]
    [InlineData("series")]
    [InlineData("axis")]
    [InlineData("no axis")]
    public async Task AChangeOfAPartIsToldWhileThePointsAreNotReadAgain(string part)
    {
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var read = 0;
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Culture, CultureInfo.GetCultureInfo("en-US"))
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.LabelFormat, "0.0"))
            .AddChildContent<LineSeries<PointItem>>(series => series
                .Add(static p => p.Items, Points)
                .Add(static p => p.X, x => start.AddSeconds(x.X))
                .Add(static p => p.Y, x =>
                {
                    read++;
                    return x.Y;
                })));
        Assert.NotNull(Tip(cut, 0));
        var before = read;

        switch (part)
        {
            case "culture":
                cut.Render(static parameters => parameters.Add(static p => p.Culture, CultureInfo.GetCultureInfo("de-DE")));
                break;
            case "series":
                cut.FindComponent<LineSeries<PointItem>>().Render(static parameters => parameters.Add(static p => p.ValueFormat, "0.00"));
                break;
            case "axis":
                cut.FindComponent<NumericAxis>().Render(static parameters => parameters.Add(static p => p.LabelFormat, "0.00"));
                break;
            default:
                await cut.InvokeAsync(cut.FindComponent<NumericAxis>().Instance.Dispose);
                break;
        }

        Assert.Equal((before, "1"), (read, Version(cut)));
    }

    [Fact]
    public async Task ARevisedPointTellsTheTextAndAnAddedOneDoesNotFormatItAgain()
    {
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var items = new ObservableCollection<PointItem>([new(0, 1, 5), new(1, 2, 10)]);
        var formatted = 0;
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.LegendVisible, false)
            .AddChildContent<DateTimeAxis>(axis => axis.Add(static p => p.Minimum, start).Add(static p => p.Maximum, start.AddMinutes(1)))
            .AddChildContent<BubbleSeries<PointItem>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, x => start.AddSeconds(x.X))
                .Add(static p => p.Y, static x => x.Y)
                .Add(static p => p.Size, static x => x.Size)
                .Add(static p => p.ValueFormatter, x =>
                {
                    formatted++;
                    return x.ToString(CultureInfo.InvariantCulture);
                })));
        var alone = await AddAsync(new PointItem(2, 1.5, 7));
        Assert.NotNull(cut.PointTip(cut.FindAll(".mussel-markers circle").Single(static x => x.GetAttribute("data-x") == "1")));

        var asked = await AddAsync(new PointItem(3, 1.5, 7));

        Assert.Equal((alone, null), (asked, Version(cut)));

        Assert.NotNull(cut.PointTip(cut.FindAll(".mussel-markers circle").Single(static x => x.GetAttribute("data-x") == "3")));
        await cut.InvokeAsync(() => items[3] = new PointItem(3, 1.5, 8));
        await cut.WaitForAssertionAsync(() => Assert.Equal("1", Version(cut)));

        async Task<int> AddAsync(PointItem item)
        {
            formatted = 0;
            await cut.InvokeAsync(() => items.Add(item)).ConfigureAwait(true);
            await cut.WaitForAssertionAsync(() => Assert.Equal(items.Count, cut.FindAll(".mussel-markers circle").Count)).ConfigureAwait(true);
            return formatted;
        }
    }

    [Fact]
    public void APointThatIsGoneIsNotTold()
    {
        var cut = Render<MusselChartView>(static parameters => parameters.AddChildContent<LineSeries<PointItem>>(static series => Line(series, Points)));
        Assert.NotNull(Tip(cut, 1));

        cut.Render(static parameters => parameters.AddChildContent<LineSeries<PointItem>>(static series => Line(series, [Points[0], Points[2]])));

        Assert.Null(Version(cut));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AFormatterThatFailsReachesTheErrorBoundary(bool point)
    {
        var failing = new StrongBox<bool>();
        var boundary = Render<ErrorBoundary>(parameters => parameters
            .Add(static p => p.ErrorContent, static ex => builder => builder.AddContent(0, ex.Message))
            .AddChildContent<MusselChartView>(chart => chart
                .AddChildContent<ScatterSeries<PointItem>>(series => Scatter(series, Points).Add(static p => p.ValueFormatter, x => failing.Value ? throw new InvalidOperationException("no unit") : x.ToString(CultureInfo.InvariantCulture)))));
        var cut = boundary.FindComponent<MusselChartView>();
        var bridge = new ChartScriptBridge(cut.Instance);
        var y = Number(cut.FindAll(".mussel-markers circle")[1], "data-y");
        failing.Value = true;

        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.InvokeAsync(() => point ? bridge.OnPointTooltipAsync("0", null, 0, 1, y) : bridge.OnTooltipAsync("0", null, 1)));

        Assert.Equal("no unit", boundary.Markup);
    }

    private static Dictionary<string, (int Count, Func<int, double> X, Action<ComponentParameterCollectionBuilder<MusselChartView>, PointItem[]> Build)> Drawings { get; } = new(StringComparer.Ordinal)
    {
        ["line"] = (100, static i => i, static (p, items) => p.AddChildContent<NumericXAxis>(Exact).AddChildContent<LineSeries<PointItem>>(series => Line(series, items).Add(static x => x.ValueFormat, "0"))),
        ["step"] = (100, static i => i, static (p, items) => p.AddChildContent<NumericXAxis>(Exact).AddChildContent<LineSeries<PointItem>>(series => Line(series, items).Add(static x => x.ValueFormat, "0").Add(static x => x.Interpolation, ChartLineInterpolation.StepAfter))),
        ["dense"] = (5000, static i => i * 0.1, static (p, items) => p.AddChildContent<NumericXAxis>(Exact).AddChildContent<LineSeries<PointItem>>(series => Line(series, items).Add(static x => x.ValueFormat, "0"))),
        ["bars"] = (100, static i => i, static (p, items) => p.AddChildContent<NumericXAxis>(Exact).AddChildContent<BarSeries<PointItem>>(series => Bar(series, items).Add(static x => x.ValueFormat, "0"))),
        ["scatter"] = (100, static i => i, static (p, items) => p.AddChildContent<NumericXAxis>(Exact).AddChildContent<ScatterSeries<PointItem>>(series => Scatter(series, items).Add(static x => x.ValueFormat, "0"))),
        ["year"] = (365, static i => i * 86400d, static (p, items) => p.AddChildContent<NumericXAxis>(Exact).AddChildContent<LineSeries<PointItem>>(series => Line(series, items).Add(static x => x.ValueFormat, "0"))),
        ["thirds"] = (100, static i => 1e6 + (i / 3d), static (p, items) => p.AddChildContent<NumericXAxis>(Exact).AddChildContent<LineSeries<PointItem>>(series => Line(series, items).Add(static x => x.ValueFormat, "0"))),
        ["far thirds"] = (100, static i => i * 1e6 / 3, static (p, items) => p.AddChildContent<NumericXAxis>(static axis => Exact(axis.Add(static x => x.Minimum, 3e7).Add(static x => x.Maximum, 3.3e7))).AddChildContent<ScatterSeries<PointItem>>(series => Scatter(series, items).Add(static x => x.ValueFormat, "0"))),
        ["tiny"] = (100, static i => i * 1e-7, static (p, items) => p.AddChildContent<NumericXAxis>(Exact).AddChildContent<BarSeries<PointItem>>(series => Bar(series, items).Add(static x => x.ValueFormat, "0"))),
        ["far"] = (100, static i => i * 1e6, static (p, items) => p.AddChildContent<NumericXAxis>(static axis => Exact(axis.Add(static x => x.Minimum, 9e7).Add(static x => x.Maximum, 9.9e7))).AddChildContent<ScatterSeries<PointItem>>(series => Scatter(series, items).Add(static x => x.ValueFormat, "0"))),
        ["reversed"] = (100, static i => 100 - i, static (p, items) => p.AddChildContent<NumericXAxis>(Exact).AddChildContent<LineSeries<PointItem>>(series => Line(series, items).Add(static x => x.ValueFormat, "0"))),
        ["log"] = (100, static i => i, static (p, items) => p.AddChildContent<NumericXAxis>(Exact).AddChildContent<NumericAxis>(static axis => axis.Add(static x => x.ScaleDistribution, ChartScaleDistribution.Log)).AddChildContent<BarSeries<PointItem>>(series => Bar(series, items).Add(static x => x.ValueFormat, "0"))),
        ["horizontal"] = (100, static i => i, static (p, items) => p.Add(static x => x.Orientation, ChartOrientation.Horizontal).AddChildContent<NumericXAxis>(Exact).AddChildContent<BarSeries<PointItem>>(series => Bar(series, items).Add(static x => x.ValueFormat, "0")))
    };

    private static void Exact(ComponentParameterCollectionBuilder<NumericXAxis> axis) => axis.Add(static p => p.LabelFormat, "R");

    private static ComponentParameterCollectionBuilder<LineSeries<PointItem>> Line(ComponentParameterCollectionBuilder<LineSeries<PointItem>> series, IReadOnlyList<PointItem> items) =>
        series.Add(static p => p.Items, items).Add(static p => p.XValue, static x => x.X).Add(static p => p.Y, static x => x.Y);

    private static ComponentParameterCollectionBuilder<BarSeries<PointItem>> Bar(ComponentParameterCollectionBuilder<BarSeries<PointItem>> series, IReadOnlyList<PointItem> items) =>
        series.Add(static p => p.Items, items).Add(static p => p.XValue, static x => x.X).Add(static p => p.Y, static x => x.Y);

    private static ComponentParameterCollectionBuilder<ScatterSeries<PointItem>> Scatter(ComponentParameterCollectionBuilder<ScatterSeries<PointItem>> series, IReadOnlyList<PointItem> items) =>
        series.Add(static p => p.Items, items).Add(static p => p.XValue, static x => x.X).Add(static p => p.Y, static x => x.Y);

    private static ComponentParameterCollectionBuilder<BubbleSeries<PointItem>> Bubble(ComponentParameterCollectionBuilder<BubbleSeries<PointItem>> series, IReadOnlyList<PointItem> items) =>
        series.Add(static p => p.Items, items).Add(static p => p.XValue, static x => x.X).Add(static p => p.Y, static x => x.Y).Add(static p => p.Size, static x => x.Size);

    private static List<double> WrittenPlaces(IRenderedComponent<MusselChartView> cut) =>
    [
        .. cut.FindAll(".mussel-stroke path").SelectMany(static x => x.GetAttribute("d")!.Split(['M', ' '], StringSplitOptions.RemoveEmptyEntries)).Select(static x => Double.Parse(x.Split(',')[0], CultureInfo.InvariantCulture)).Distinct(),
        .. cut.FindAll(".mussel-bars rect").Select(static x => Number(x, "x")),
        .. cut.FindAll(".mussel-markers circle").Where(static x => x.GetAttribute("data-outside") is null).Select(static x => Number(x, "data-x"))
    ];

    private static TipText? Tip(IRenderedComponent<MusselChartView> cut, double place) =>
        ChartViewReader.Read(cut.Instance.CreateTooltip(cut.Find("svg").GetAttribute("data-base")!, cut.Find("svg").GetAttribute("data-position-scale"), place));

    private static string? Version(IRenderedComponent<MusselChartView> cut) => cut.Find(".mussel-chart").GetAttribute("data-tip-version");

    private static double Number(IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);
}
