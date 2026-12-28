namespace MusselChart;

using System.Collections.ObjectModel;
using System.ComponentModel;

public sealed class ChartReadTests : BunitContext
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly Func<Sample, DateTime> TimeOf = static x => x.Time;

    private static readonly Func<Sample, double> ValueOf = static x => x.Value;

    private static readonly Func<Sample, double> OtherOf = static x => x.Other;

    public ChartReadTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void AnArrayIsNotReadAgainAtEachRender()
    {
        Sample[] items = [new(Start, 1), new(Start.AddSeconds(1), 2)];
        var reads = 0;
        var cut = RenderCounted(items, () => reads++);
        var before = reads;

        cut.Render();

        Assert.Equal(0, reads - before);
    }

    [Fact]
    public async Task RefreshReadsTheItemsAgain()
    {
        Sample[] items = [new(Start, 1), new(Start.AddSeconds(1), 2)];
        var reads = 0;
        var cut = RenderCounted(items, () => reads++);
        items[1] = new Sample(Start.AddSeconds(1), 5);
        cut.Render();
        var stale = Path(cut);
        var before = reads;

        await cut.Instance.RefreshAsync();

        Assert.Equal("M0,0 1,1", stale);
        Assert.Equal(items.Length, reads - before);
        Assert.Equal("M0,0 1,4", Path(cut));
    }

    [Fact]
    public void AnotherArrayIsRead()
    {
        Sample[] items = [new(Start, 1), new(Start.AddSeconds(1), 2)];
        var cut = RenderCounted(items, static () => { });

        Sample[] replaced = [new(Start, 3), new(Start.AddSeconds(1), 5)];
        cut.Render(parameters => parameters
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, replaced)
                .Add(static p => p.X, TimeOf)
                .Add(static p => p.Y, ValueOf)));

        Assert.Equal("M0,0 1,2", Path(cut));
    }

    [Fact]
    public void AnotherSelectorReadsTheItemsAgain()
    {
        Sample[] items = [new(Start, 1, 7), new(Start.AddSeconds(1), 2, 10)];
        var cut = RenderSelected(items, ValueOf, null);

        cut.Render(parameters => parameters
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, TimeOf)
                .Add(static p => p.Y, OtherOf)));

        Assert.Equal("M0,0 1,3", Path(cut));
    }

    [Fact]
    public void AnotherColorDoesNotReadTheItemsAgain()
    {
        Sample[] items = [new(Start, 1), new(Start.AddSeconds(1), 2)];
        var reads = 0;
        var cut = RenderSelected(items, ValueOf, Time);
        var before = reads;

        cut.Render(parameters => parameters
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, Time)
                .Add(static p => p.Y, ValueOf)
                .Add(static p => p.Color, "#FF0000")));

        Assert.Equal(0, reads - before);
        Assert.Equal("#FF0000", cut.Find(".mussel-stroke path").GetAttribute("stroke"));

        DateTime Time(Sample sample)
        {
            reads++;
            return sample.Time;
        }
    }

    [Fact]
    public async Task ItemsAddedToTheEndAreReadAlone()
    {
        var items = new ObservableCollection<Sample> { new(Start, 1), new(Start.AddSeconds(1), 2) };
        var reads = 0;
        var cut = RenderCounted(items, () => reads++);
        var before = reads;

        await cut.InvokeAsync(() => items.Add(new Sample(Start.AddSeconds(2), 3)));
        await cut.WaitForAssertionAsync(() => Assert.Equal("M0,0 1,1 2,2", Path(cut)));

        Assert.Equal(1, reads - before);
    }

    [Fact]
    public async Task ItemsRemovedFromTheFrontAreNotReadAgain()
    {
        var items = new ObservableCollection<Sample> { new(Start, 1), new(Start.AddSeconds(1), 2), new(Start.AddSeconds(2), 3) };
        var reads = 0;
        var cut = RenderCounted(items, () => reads++);
        var fresh = RenderCounted([new(Start.AddSeconds(1), 2), new(Start.AddSeconds(2), 3)], static () => { });
        var before = reads;

        await cut.InvokeAsync(() => items.RemoveAt(0));
        await cut.WaitForAssertionAsync(() => Assert.Equal(Summary(fresh), Summary(cut)));

        Assert.Equal(0, reads - before);
    }

    [Fact]
    public async Task AnItemInsertedInTheMiddleMakesAllItemsReadAgain()
    {
        var items = new ObservableCollection<Sample> { new(Start, 1), new(Start.AddSeconds(2), 3) };
        var reads = 0;
        var cut = RenderCounted(items, () => reads++);
        var before = reads;

        await cut.InvokeAsync(() => items.Insert(1, new Sample(Start.AddSeconds(1), 2)));
        await cut.WaitForAssertionAsync(() => Assert.Equal("M0,0 1,1 2,2", Path(cut)));

        Assert.Equal(3, reads - before);
    }

    [Fact]
    public async Task AChangeToTheLastItemReadsOnlyThatItem()
    {
        var items = new ObservableCollection<Reading> { new(Start, 1), new(Start.AddSeconds(1), 2) };
        var reads = 0;
        var cut = RenderReadings(items, () => reads++, true);
        var before = reads;

        await cut.InvokeAsync(() => items[1].Value = 5);
        await cut.WaitForAssertionAsync(() => Assert.Equal("M0,0 1,4", Path(cut)));

        Assert.Equal(1, reads - before);
    }

    [Fact]
    public async Task AChangeToAnEarlierItemReadsAllItemsAgain()
    {
        var items = new ObservableCollection<Reading> { new(Start, 1), new(Start.AddSeconds(1), 2) };
        var reads = 0;
        var cut = RenderReadings(items, () => reads++, true);
        var before = reads;

        await cut.InvokeAsync(() => items[0].Value = 5);
        await cut.WaitForAssertionAsync(() => Assert.Equal("M0,3 1,0", Path(cut)));

        Assert.Equal(2, reads - before);
    }

    [Fact]
    public async Task ChangesToItemsOfAnArrayAreFollowed()
    {
        Reading[] items = [new(Start, 1), new(Start.AddSeconds(1), 2)];
        var cut = RenderReadings(items, static () => { }, true);

        await cut.InvokeAsync(() => items[1].Value = 5);

        await cut.WaitForAssertionAsync(() => Assert.Equal("M0,0 1,4", Path(cut)));
    }

    [Fact]
    public async Task ItemChangesAreNotFollowedWhenTrackingIsOff()
    {
        Reading[] items = [new(Start, 1), new(Start.AddSeconds(1), 2)];
        var cut = RenderReadings(items, static () => { }, false);

        await cut.InvokeAsync(() => items[1].Value = 5);
        cut.Render();
        var stale = Path(cut);
        await cut.Instance.RefreshAsync();

        Assert.Equal("M0,0 1,1", stale);
        Assert.Equal("M0,0 1,4", Path(cut));
    }

    [Fact]
    public async Task ARemovedItemIsNoLongerFollowed()
    {
        var items = new ObservableCollection<Reading> { new(Start, 1), new(Start.AddSeconds(1), 2), new(Start.AddSeconds(2), 3) };
        var removed = items[0];
        var reads = 0;
        var cut = RenderReadings(items, () => reads++, true);

        await cut.InvokeAsync(() => items.RemoveAt(0));
        await cut.InvokeAsync(static () => { });
        var before = reads;
        var renders = cut.RenderCount;
        await cut.InvokeAsync(() => removed.Value = 9);
        await cut.InvokeAsync(static () => { });

        Assert.Equal(0, reads - before);
        Assert.Equal(renders, cut.RenderCount);
    }

    [Fact]
    public async Task ReplacingTheLastItemReadsOnlyThatItem()
    {
        var items = new ObservableCollection<Sample> { new(Start, 1), new(Start.AddSeconds(1), 2) };
        var reads = 0;
        var cut = RenderCounted(items, () => reads++);
        var before = reads;

        await cut.InvokeAsync(() => items[1] = new Sample(Start.AddSeconds(1), 5));
        await cut.WaitForAssertionAsync(() => Assert.Equal("M0,0 1,4", Path(cut)));

        Assert.Equal(1, reads - before);
    }

    [Fact]
    public async Task ReplacingTheLastItemAndAddingAnItemReadsBoth()
    {
        var items = new ObservableCollection<Sample> { new(Start, 1), new(Start.AddSeconds(1), 2) };
        var reads = 0;
        var cut = RenderCounted(items, () => reads++);
        var before = reads;

        await cut.InvokeAsync(() =>
        {
            items[1] = new Sample(Start.AddSeconds(1), 5);
            items.Add(new Sample(Start.AddSeconds(2), 3));
        });
        await cut.WaitForAssertionAsync(() => Assert.Equal("M0,0 1,4 2,2", Path(cut)));

        Assert.Equal(2, reads - before);
    }

    [Fact]
    public async Task AddingAnItemAndReplacingItReadsOnlyTheNewItem()
    {
        var items = new ObservableCollection<Sample> { new(Start, 1), new(Start.AddSeconds(1), 2) };
        var reads = 0;
        var cut = RenderCounted(items, () => reads++);
        var before = reads;

        await cut.InvokeAsync(() =>
        {
            items.Add(new Sample(Start.AddSeconds(2), 3));
            items[2] = new Sample(Start.AddSeconds(2), 4);
        });
        await cut.WaitForAssertionAsync(() => Assert.Equal("M0,0 1,1 2,3", Path(cut)));

        Assert.Equal(1, reads - before);
    }

    [Fact]
    public async Task ReplacingAnEarlierItemReadsAllItemsAgain()
    {
        var items = new ObservableCollection<Sample> { new(Start, 1), new(Start.AddSeconds(1), 2) };
        var reads = 0;
        var cut = RenderCounted(items, () => reads++);
        var before = reads;

        await cut.InvokeAsync(() => items[0] = new Sample(Start, 5));
        await cut.WaitForAssertionAsync(() => Assert.Equal("M0,3 1,0", Path(cut)));

        Assert.Equal(2, reads - before);
    }

    [Fact]
    public async Task EachSeriesOfAListReadsTheReplacedLastItemAlone()
    {
        var items = new ObservableCollection<Sample> { new(Start, 1, 3), new(Start.AddSeconds(1), 2, 4) };
        var reads = 0;
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, Time)
                .Add(static p => p.Y, ValueOf))
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, Time)
                .Add(static p => p.Y, OtherOf)));
        var before = reads;

        await cut.InvokeAsync(() => items[1] = new Sample(Start.AddSeconds(1), 5, 6));
        await cut.WaitForAssertionAsync(() => Assert.Equal(["M0,0 1,4", "M0,2 1,5"], Paths(cut)));

        Assert.Equal(2, reads - before);

        DateTime Time(Sample sample)
        {
            reads++;
            return sample.Time;
        }
    }

    [Fact]
    public async Task AReplacedLastItemIsFollowedInsteadOfTheOldOne()
    {
        var items = new ObservableCollection<Reading> { new(Start, 1), new(Start.AddSeconds(1), 2) };
        var old = items[1];
        var reads = 0;
        var cut = RenderReadings(items, () => reads++, true);

        await cut.InvokeAsync(() => items[1] = new Reading(Start.AddSeconds(1), 3));
        await cut.WaitForAssertionAsync(() => Assert.Equal("M0,0 1,2", Path(cut)));
        var renders = cut.RenderCount;
        await cut.InvokeAsync(() => old.Value = 9);
        await cut.InvokeAsync(static () => { });
        var quiet = cut.RenderCount == renders;
        var before = reads;
        await cut.InvokeAsync(() => items[1].Value = 5);
        await cut.WaitForAssertionAsync(() => Assert.Equal("M0,0 1,4", Path(cut)));

        Assert.True(quiet);
        Assert.Equal(1, reads - before);
    }

    [Fact]
    public async Task ReplacingTheLastValueOfAListOfStructsReadsOnlyThatValue()
    {
        var items = new ObservableCollection<Moment> { new(Start, 1), new(Start.AddSeconds(1), 2) };
        var reads = 0;
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Moment>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, x =>
                {
                    reads++;
                    return x.Time;
                })
                .Add(static p => p.Y, static x => x.Value)));
        var before = reads;

        await cut.InvokeAsync(() => items[1] = new Moment(Start.AddSeconds(1), 5));
        await cut.WaitForAssertionAsync(() => Assert.Equal("M0,0 1,4", Path(cut)));

        Assert.Equal(1, reads - before);
    }

    [Fact]
    public async Task ReplacingTheLastItemOfAStackDrawsWhatANewChartDraws()
    {
        var items = new ObservableCollection<Sample> { new(Start, 1, 3), new(Start.AddSeconds(1), 2, 4) };
        var cut = RenderStack(items);
        var drawn = Paths(cut);
        var fresh = RenderStack([new(Start, 1, 3), new(Start.AddSeconds(1), 5, 6)]);

        await cut.InvokeAsync(() => items[1] = new Sample(Start.AddSeconds(1), 5, 6));
        await cut.WaitForAssertionAsync(() => Assert.NotEqual(drawn, Paths(cut)));

        Assert.Equal(Paths(fresh), Paths(cut));
    }

    [Fact]
    public async Task AHeatmapReadsItsItemsAgainOnlyOnRefresh()
    {
        HeatItem[] items = [new("Mon", "0", 1), new("Mon", "1", 2)];
        var reads = 0;
        var cut = Render<MusselHeatmapView<HeatItem>>(parameters => parameters
            .Add(static p => p.Items, items)
            .Add(static p => p.Row, static x => x.Row)
            .Add(static p => p.Column, static x => x.Column)
            .Add(static p => p.Value, x =>
            {
                reads++;
                return x.Value;
            }));
        var before = reads;

        cut.Render();
        var again = reads - before;
        await cut.Instance.RefreshAsync();

        Assert.Equal(0, again);
        Assert.Equal(items.Length, reads - before);
    }

    [Fact]
    public async Task AHeatmapFollowsItemChanges()
    {
        HeatReading[] items = [new("Mon", "0", 1), new("Mon", "1", 2)];
        var cut = Render<MusselHeatmapView<HeatReading>>(parameters => parameters
            .Add(static p => p.Items, items)
            .Add(static p => p.Row, static x => x.Row)
            .Add(static p => p.Column, static x => x.Column)
            .Add(static p => p.Value, static x => x.Value)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture));
        var tip = cut.Find(".mussel-heat-cells rect").GetAttribute("data-tip");

        await cut.InvokeAsync(() => items[0].Value = 7);

        await cut.WaitForAssertionAsync(() => Assert.NotEqual(tip, cut.Find(".mussel-heat-cells rect").GetAttribute("data-tip")));
    }

    [Fact]
    public async Task ASparklineReadsItsValuesAgainOnlyOnRefresh()
    {
        double[] values = [1, 2, 3];
        var cut = Render<MusselSparklineView>(parameters => parameters.Add(static p => p.Values, values));
        var points = cut.Find(".mussel-sparkline-line").GetAttribute("d");

        values[2] = 1;
        cut.Render();
        var stale = cut.Find(".mussel-sparkline-line").GetAttribute("d");
        await cut.Instance.RefreshAsync();

        Assert.Equal(points, stale);
        Assert.NotEqual(points, cut.Find(".mussel-sparkline-line").GetAttribute("d"));
    }

    [Fact]
    public async Task ATimelineReadsItsItemsAgainOnlyOnRefresh()
    {
        StateItem[] items = [new("A", Start, "On", Start.AddMinutes(1)), new("A", Start.AddMinutes(1), "Off", Start.AddMinutes(2))];
        var reads = 0;
        var cut = Render<MusselStateTimelineView<StateItem>>(parameters => parameters
            .Add(static p => p.Items, items)
            .Add(static p => p.Row, static x => x.Row)
            .Add(static p => p.Start, static x => x.Start)
            .Add(static p => p.End, static x => x.End)
            .Add(static p => p.State, x =>
            {
                reads++;
                return x.State;
            })
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc));
        var before = reads;

        cut.Render();
        var again = reads - before;
        await cut.Instance.RefreshAsync();

        Assert.Equal(0, again);
        Assert.Equal(items.Length, reads - before);
    }

    [Fact]
    public async Task ATimelineFollowsItemChanges()
    {
        TimelineReading[] items = [new("A", Start, "On"), new("A", Start.AddMinutes(1), "Off")];
        var cut = Render<MusselStateTimelineView<TimelineReading>>(parameters => parameters
            .Add(static p => p.Items, items)
            .Add(static p => p.Row, static x => x.Row)
            .Add(static p => p.Start, static x => x.Time)
            .Add(static p => p.State, static x => x.State)
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc));
        var markup = cut.Find("svg").OuterHtml;

        await cut.InvokeAsync(() => items[0].State = "Idle");

        await cut.WaitForAssertionAsync(() => Assert.NotEqual(markup, cut.Find("svg").OuterHtml));
    }

    [Fact]
    public async Task ARadarReadsItsItemsAgainOnlyOnRefresh()
    {
        ChartEntry[] items = [new("A", 1), new("B", 2), new("C", 3)];
        var reads = 0;
        var cut = Render<MusselRadarChartView>(parameters => parameters
            .AddChildContent<RadarSeries<ChartEntry>>(series => series
                .Add(static p => p.Items, items)
                .Add(p => p.Y, x =>
                {
                    reads++;
                    return x.Value;
                })));
        var before = reads;

        cut.Render();
        var again = reads - before;
        await cut.Instance.RefreshAsync();

        Assert.Equal(0, again);
        Assert.Equal(items.Length, reads - before);
    }

    [Fact]
    public async Task ARadarFollowsItemChanges()
    {
        RadarReading[] items = [new("A", 1), new("B", 2), new("C", 3)];
        var cut = Render<MusselRadarChartView>(parameters => parameters
            .AddChildContent<RadarSeries<RadarReading>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.Category, static x => x.Label)
                .Add(static p => p.Y, static x => x.Value)));
        var markup = cut.Find("svg").OuterHtml;

        await cut.InvokeAsync(() => items[2].Value = 9);

        await cut.WaitForAssertionAsync(() => Assert.NotEqual(markup, cut.Find("svg").OuterHtml));
    }

    [Fact]
    public Task APieReadsItsItemsAgainOnlyOnRefresh()
    {
        ChartEntry[] items = [new("A", 1), new("B", 2)];
        var cut = Render<MusselPieChartView>(parameters => parameters.Add(static p => p.Items, items));

        return AssertReadOnlyOnRefreshAsync(cut, () => items[0] = new ChartEntry("A", 5));
    }

    [Fact]
    public Task ARadialBarReadsItsItemsAgainOnlyOnRefresh()
    {
        ChartEntry[] items = [new("A", 10), new("B", 20)];
        var cut = Render<MusselRadialBarView>(parameters => parameters.Add(static p => p.Items, items));

        return AssertReadOnlyOnRefreshAsync(cut, () => items[0] = new ChartEntry("A", 50));
    }

    [Fact]
    public async Task ABarGaugeReadsItsItemsAgainOnlyOnRefresh()
    {
        ChartEntry[] items = [new("A", 10, null, 100), new("B", 20, null, 100)];
        var cut = Render<MusselBarGaugeView>(parameters => parameters.Add(static p => p.Items, items));
        var markup = cut.Markup;

        items[0] = new ChartEntry("A", 50, null, 100);
        cut.Render();
        var stale = cut.Markup;
        await cut.Instance.RefreshAsync();

        Assert.Equal(markup, stale);
        Assert.NotEqual(markup, cut.Markup);
    }

    [Fact]
    public async Task AStatReadsItsTrendAgainOnlyOnRefresh()
    {
        double[] trend = [1, 2, 3];
        var cut = Render<MusselStatView>(parameters => parameters.Add(static p => p.Value, 3).Add(static p => p.TrendValues, trend));
        var line = cut.Find(".mussel-stat-trend-line").GetAttribute("d");

        trend[0] = 3;
        cut.Render();
        var stale = cut.Find(".mussel-stat-trend-line").GetAttribute("d");
        await cut.Instance.RefreshAsync();

        Assert.Equal(line, stale);
        Assert.NotEqual(line, cut.Find(".mussel-stat-trend-line").GetAttribute("d"));
    }

    private static async Task AssertReadOnlyOnRefreshAsync<TView>(IRenderedComponent<TView> cut, Action change)
        where TView : ChartViewBase
    {
        var markup = cut.Find("svg").OuterHtml;

        change();
        cut.Render();
        var stale = cut.Find("svg").OuterHtml;
        await cut.Instance.RefreshAsync().ConfigureAwait(true);

        Assert.Equal(markup, stale);
        Assert.NotEqual(markup, cut.Find("svg").OuterHtml);
    }

    private static string? Path(IRenderedComponent<MusselChartView> cut) => cut.Find(".mussel-stroke path").GetAttribute("d");

    private static string? Summary(IRenderedComponent<MusselChartView> cut) => cut.Find("svg.mussel-chart-svg").GetAttribute("aria-label");

    private static string[] Paths(IRenderedComponent<MusselChartView> cut) =>
        cut.FindAll(".mussel-fill path, .mussel-stroke path").Select(static x => x.GetAttribute("d") ?? string.Empty).ToArray();

    private IRenderedComponent<MusselChartView> RenderCounted(IReadOnlyList<Sample> items, Action read) =>
        RenderSelected(items, ValueOf, x =>
        {
            read();
            return x.Time;
        });

    private IRenderedComponent<MusselChartView> RenderSelected(IReadOnlyList<Sample> items, Func<Sample, double> y, Func<Sample, DateTime>? time) =>
        Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, time ?? TimeOf)
                .Add(static p => p.Y, y)));

    private IRenderedComponent<MusselChartView> RenderReadings(IReadOnlyList<Reading> items, Action read, bool tracked) =>
        Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Reading>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, x =>
                {
                    read();
                    return x.Time;
                })
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.TrackItemChanges, tracked)));

    private IRenderedComponent<MusselChartView> RenderStack(IReadOnlyList<Sample> items) =>
        Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<AreaSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, TimeOf)
                .Add(static p => p.Y, ValueOf)
                .Add(static p => p.StackGroup, "total"))
            .AddChildContent<AreaSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, TimeOf)
                .Add(static p => p.Y, OtherOf)
                .Add(static p => p.StackGroup, "total")));

    private readonly record struct Moment(DateTime Time, double Value);

    private sealed class Reading(DateTime time, double initial) : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public DateTime Time { get; } = time;

        public double Value
        {
            get;
            set
            {
                field = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
            }
        } = initial;
    }

    private sealed class HeatReading(string row, string column, double initial) : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public string Row { get; } = row;

        public string Column { get; } = column;

        public double Value
        {
            get;
            set
            {
                field = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
            }
        } = initial;
    }

    private sealed class TimelineReading(string row, DateTime start, string initial) : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public string Row { get; } = row;

        public DateTime Time { get; } = start;

        public string State
        {
            get;
            set
            {
                field = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(State)));
            }
        } = initial;
    }

    private sealed class RadarReading(string label, double initial) : INotifyPropertyChanged
    {
        public event PropertyChangedEventHandler? PropertyChanged;

        public string Label { get; } = label;

        public double Value
        {
            get;
            set
            {
                field = value;
                PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Value)));
            }
        } = initial;
    }
}
