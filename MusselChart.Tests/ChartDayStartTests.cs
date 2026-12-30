namespace MusselChart;

public sealed class ChartDayStartTests : BunitContext
{
    private static readonly DateTime SpringInSantiago = new(2026, 9, 6, 4, 0, 0, DateTimeKind.Utc);

    public ChartDayStartTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [InlineData("America/Santiago", "2026-09-04T04:00:00Z", 95, "9/4 12:00 9/5 12:00 9/6 12:00 9/7 12:00 9/8")]
    [InlineData("America/Santiago", "2026-09-03T04:00:00Z", 167, "9/3 9/4 9/5 9/6 9/7 9/8 9/9 9/10")]
    [InlineData("America/Santiago", "2026-09-06T03:00:00Z", 2, "23:00 23:15 23:30 23:45 9/6 01:15 01:30 01:45 02:00")]
    [InlineData("America/Santiago", "2026-09-06T04:00:00Z", 167, "9/6 9/7 9/8 9/9 9/10 9/11 9/12 9/13")]
    [InlineData("America/Santiago", "2026-05-01T04:00:00Z", 5856, "5/1 6/1 7/1 8/1 9/1 10/1 11/1 12/1")]
    [InlineData("America/Havana", "2024-11-01T04:00:00Z", 169, "11/1 11/2 11/3 11/4 11/5 11/6 11/7 11/8")]
    [InlineData("America/Havana", "2024-11-03T03:00:00Z", 5, "23:00 11/3 00:00 01:00 02:00 03:00")]
    [InlineData("America/Asuncion", "2017-08-01T04:00:00Z", 2928, "8/6 8/20 9/3 9/17 10/1 10/15 10/29 11/12 11/26")]
    public void ADayHasOneTickAtItsFirstMoment(string id, string start, int hours, string expected)
    {
        var from = DateTime.Parse(start, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal);

        var cut = RenderTimeline(id, [new("A", from, "x", from.AddHours(hours))]);

        Assert.Equal(expected, String.Join(' ', cut.FindAll(".mussel-view-label[text-anchor='middle']").Select(static x => x.TextContent)));
    }

    [Fact]
    public void DailyStatesStayDatesWhereADayStartsAfterMidnight()
    {
        var cut = RenderTimeline("America/Santiago", [.. Enumerable.Range(-2, 5).Select(static x => new StateItem("A", new DateTime(2026, 9, 6).AddDays(x), x % 2, new DateTime(2026, 9, 6).AddDays(x + 1)))]);

        Assert.Contains("\"9/6 – 9/7\"", cut.FindAll(".mussel-timeline-bands rect")[2].GetAttribute("data-tip"), StringComparison.Ordinal);
    }

    [Fact]
    public void OneTimeOfDayPutsTheClockOnEveryState()
    {
        var cut = RenderTimeline("America/Santiago", [new("A", new DateTime(2026, 9, 4), "x", new DateTime(2026, 9, 5)), new("A", new DateTime(2026, 9, 5), "y", new DateTime(2026, 9, 5, 12, 0, 0))]);

        Assert.Contains("\"9/4 00:00 – 9/5 00:00\"", cut.Find(".mussel-timeline-bands rect").GetAttribute("data-tip"), StringComparison.Ordinal);
    }

    [Fact]
    public void ALabelFormatterTakesTheClockOfTheFirstMoment()
    {
        var times = new List<DateTime>();
        Sample[] items = [new(SpringInSantiago.AddDays(-2), 1), new(SpringInSantiago.AddDays(2), 2)];

        Render<MusselChartView>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.TimeZone, TimeZoneInfo.FindSystemTimeZoneById("America/Santiago"))
            .AddChildContent<DateTimeAxis>(axis => axis.Add(static p => p.LabelFormatter, x =>
            {
                times.Add(x);
                return "x";
            }))
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)));

        Assert.Contains(new DateTime(2026, 9, 6, 1, 0, 0), times);
        Assert.DoesNotContain(new DateTime(2026, 9, 6), times);
    }

    private IRenderedComponent<MusselStateTimelineView<StateItem>> RenderTimeline(string id, StateItem[] items) =>
        Render<MusselStateTimelineView<StateItem>>(parameters => parameters
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.TimeZone, TimeZoneInfo.FindSystemTimeZoneById(id))
            .Add(static p => p.Items, items)
            .Add(static p => p.Row, static x => x.Row)
            .Add(static p => p.Start, static x => x.Start)
            .Add(static p => p.End, static x => x.End)
            .Add(static p => p.State, static x => x.State));
}
