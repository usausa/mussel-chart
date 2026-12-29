namespace MusselChart;

using MusselChart.Internal;

public sealed class BrowserZoneTests : BunitContext
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly int FarOffset = TimeZoneInfo.Local.BaseUtcOffset > TimeSpan.Zero ? -570 : 570;

    public BrowserZoneTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData("Europe/Paris", 60, 120)]
    [InlineData("America/New_York", -300, -240)]
    public void AKnownNameTakesItsZoneWithItsSummerTime(string id, int winter, int summer)
    {
        var zone = BrowserZone.Find(id, 0);

        Assert.Equal(winter, zone.GetUtcOffset(Start).TotalMinutes);
        Assert.Equal(summer, zone.GetUtcOffset(Start.AddMonths(6)).TotalMinutes);
    }

    [Theory]
    [InlineData(null, 345)]
    [InlineData("Nowhere/Unknown", -210)]
    [InlineData("", 0)]
    [InlineData(null, 840)]
    [InlineData(null, -840)]
    public void AnUnknownNameTakesTheOffset(string? id, int offset)
    {
        var zone = BrowserZone.Find(id, offset);

        Assert.Equal(offset, zone.GetUtcOffset(Start).TotalMinutes);
        Assert.Equal(offset, zone.GetUtcOffset(Start.AddMonths(6)).TotalMinutes);
    }

    [Theory]
    [InlineData(841)]
    [InlineData(-841)]
    [InlineData(Int32.MinValue)]
    public void AnOffsetOutOfRangeLeavesTheZoneOfTheServer(int offset) => Assert.Same(TimeZoneInfo.Local, BrowserZone.Find(null, offset));

    [Fact]
    public void TheZoneOfTheServerIsNotReplacedByItsOtherName()
    {
        Assert.Same(TimeZoneInfo.Local, BrowserZone.Find(TimeZoneInfo.Local.Id, 0));
        if (TimeZoneInfo.TryConvertWindowsIdToIanaId(TimeZoneInfo.Local.Id, out var name))
        {
            Assert.Same(TimeZoneInfo.Local, BrowserZone.Find(name, 0));
        }
    }

    [Fact]
    public async Task TheChartIsDrawnInTheZoneOfTheBrowserFromTheFirstWidth()
    {
        var seen = new List<DateTime>();
        var cut = RenderChart(null, formatter: x =>
        {
            seen.Add(x);
            return x.ToString("HH:mm", CultureInfo.InvariantCulture);
        });
        seen.Clear();

        await MeasureAsync(cut, null, FarOffset);

        Assert.Equal(Start.AddMinutes(FarOffset).ToString("HH:mm:ss", CultureInfo.InvariantCulture), cut.Tip(0)!.Title);
        Assert.Contains(Start.AddMinutes(FarOffset), seen);

        await MeasureAsync(cut, null, 0, 500);

        Assert.Equal(Start.AddMinutes(FarOffset).ToString("HH:mm:ss", CultureInfo.InvariantCulture), cut.Tip(0)!.Title);
    }

    [Fact]
    public async Task AZoneOfTheAppIsUsedOverTheOneOfTheBrowser()
    {
        var cut = RenderChart(TimeZoneInfo.Utc);

        await MeasureAsync(cut, null, FarOffset);
        Assert.Equal("00:00:00", cut.Tip(0)!.Title);

        cut.Render(static parameters => parameters.Add(static p => p.TimeZone, null));
        Assert.Equal(Start.AddMinutes(FarOffset).ToString("HH:mm:ss", CultureInfo.InvariantCulture), cut.Tip(0)!.Title);

        cut.Render(static parameters => parameters.Add(static p => p.TimeZone, TimeZoneInfo.Utc));
        Assert.Equal("00:00:00", cut.Tip(0)!.Title);
    }

    [Fact]
    public async Task TimesWithoutAKindKeepTheirTextInAnyZone()
    {
        var cut = RenderChart(null, DateTimeKind.Unspecified);

        await MeasureAsync(cut, null, FarOffset);

        Assert.Equal("00:00:00", cut.Tip(0)!.Title);
    }

    [Fact]
    public async Task TheItemsAreNotReadAgainInTheZoneOfTheServer()
    {
        var reads = 0;
        var cut = RenderChart(null, read: () => reads++);
        var first = reads;

        await MeasureAsync(cut, TimeZoneInfo.Local.Id, 0);

        Assert.Equal(first, reads);
        Assert.DoesNotContain("mussel-unmeasured", cut.Find("svg").ClassList);
    }

    [Fact]
    public async Task TheTimelineIsDrawnInTheZoneOfTheBrowser()
    {
        StateItem[] items = [new("web", Start, "Running"), new("web", Start.AddMinutes(10), "Stopped")];
        var cut = Render<MusselStateTimelineView<StateItem>>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.Items, items)
            .Add(static p => p.Row, static x => x.Row)
            .Add(static p => p.Start, static x => x.Start)
            .Add(static p => p.State, static x => x.State));

        await MeasureAsync(cut, null, FarOffset);
        Assert.StartsWith(Start.AddMinutes(FarOffset).ToString("HH:mm", CultureInfo.InvariantCulture), Times(), StringComparison.Ordinal);

        cut.Render(static parameters => parameters.Add(static p => p.TimeZone, TimeZoneInfo.Utc));
        Assert.StartsWith("00:00", Times(), StringComparison.Ordinal);

        string Times() => cut.Find("[data-tip]").GetAttribute("data-tip")!.Split('"').First(static x => x.Contains(" – ", StringComparison.Ordinal));
    }

    private static Task MeasureAsync<T>(IRenderedComponent<T> cut, string? id, int offset, double width = 640)
        where T : ChartViewBase =>
        cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnResize(width, id, offset));

    private IRenderedComponent<MusselChartView> RenderChart(TimeZoneInfo? zone, DateTimeKind kind = DateTimeKind.Utc, Func<DateTime, string>? formatter = null, Action? read = null)
    {
        Sample[] items = [.. Enumerable.Range(0, 5).Select(x => new Sample(DateTime.SpecifyKind(Start.AddSeconds(x * 30), kind), x))];
        return Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(p => p.TimeZone, zone)
            .AddChildContent<DateTimeAxis>(axis => axis.Add(static p => p.LabelFormatter, formatter))
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, x =>
                {
                    read?.Invoke();
                    return x.Time;
                })
                .Add(static p => p.Y, static x => x.Value)));
    }
}
