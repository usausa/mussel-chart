namespace MusselChart;

using System.Text.Json;

using MusselChart.Internal;

public sealed record StateItem(string? Row, DateTime Start, object? State, DateTime? End = null);

public sealed class MusselStateTimelineViewTests : BunitContext
{
    private static readonly DateTime Origin = new(2026, 7, 1, 8, 0, 0, DateTimeKind.Utc);

    private static readonly StateItem[] States =
        [new("A", Origin, "x"), new("A", Origin.AddHours(1), "y"), new("A", Origin.AddHours(2), "z", Origin.AddHours(3))];

    private static readonly ChartValueMapping[] Mappings =
    [
        new() { Value = "Up", Text = "Running", Level = ChartThresholdLevel.Good },
        new() { Value = "Down", Color = "#112233" },
        new() { Value = 1, Text = "One", Level = ChartThresholdLevel.Warning }
    ];

    private static readonly ChartThreshold[] Levels =
    [
        new() { Level = ChartThresholdLevel.Good },
        new() { Value = 60, Level = ChartThresholdLevel.Warning, Label = "Busy" },
        new() { Value = 85, Level = ChartThresholdLevel.Critical }
    ];

    public MusselStateTimelineViewTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    private IRenderedComponent<MusselStateTimelineView<StateItem>> RenderItems(StateItem[] items, Action<ComponentParameterCollectionBuilder<MusselStateTimelineView<StateItem>>>? configure = null) =>
        Render<MusselStateTimelineView<StateItem>>(parameters =>
        {
            parameters
                .Add(static p => p.Items, items)
                .Add(static p => p.Row, static x => x.Row)
                .Add(static p => p.Start, static x => x.Start)
                .Add(static p => p.End, static x => x.End)
                .Add(static p => p.State, static x => x.State)
                .Add(static p => p.Culture, CultureInfo.InvariantCulture)
                .Add(static p => p.TimeZone, TimeZoneInfo.Utc);
            configure?.Invoke(parameters);
        });

    [Fact]
    public void ABandKeepsItsKeyWhileItGrowsAndItsStartIsOutOfView()
    {
        var shorter = KeyOf(RenderItems([new("A", Origin, "x", Origin.AddHours(1))]));
        var longer = KeyOf(RenderItems([new("A", Origin, "x", Origin.AddHours(1)), new("A", Origin.AddHours(1), "x", Origin.AddHours(2))], static parameters => parameters.Add(static p => p.Minimum, Origin.AddMinutes(90))));
        var other = KeyOf(RenderItems([new("B", Origin, "x", Origin.AddHours(1))]));
        var off = KeyOf(RenderItems([new("A", Origin, "x", Origin.AddHours(1))], static parameters => parameters.Add(static p => p.TooltipPinEnabled, false)));

        Assert.NotNull(shorter);
        Assert.Equal(shorter, longer);
        Assert.NotEqual(shorter, other);
        Assert.Null(off);
    }

    private static string? KeyOf(IRenderedComponent<MusselStateTimelineView<StateItem>> cut)
    {
        using var tip = JsonDocument.Parse(cut.Find(".mussel-timeline-bands rect").GetAttribute("data-tip")!);
        return tip.RootElement.TryGetProperty("k", out var key) ? key.GetString() : null;
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(1, 1)]
    [InlineData(2, 1)]
    public void EndsThatAreOutOfOrderAreDropped(int minimum, int maximum)
    {
        var ends = RenderItems(States, parameters => parameters.Add(static p => p.Minimum, Origin.AddHours(minimum)).Add(static p => p.Maximum, Origin.AddHours(maximum)));
        var plain = RenderItems(States);

        Assert.Equal(plain.Find(".mussel-timeline-bands").InnerHtml, ends.Find(".mussel-timeline-bands").InnerHtml);
        Assert.Equal(plain.FindAll("text.mussel-view-label").Select(static x => x.TextContent), ends.FindAll("text.mussel-view-label").Select(static x => x.TextContent));
    }

    [Theory]
    [InlineData(null, -1, "06:59:59", "07:00:00")]
    [InlineData(5, null, "13:00:00", "13:00:01")]
    public void AnEndThatTheStatesAreBeyondIsKept(int? minimum, int? maximum, string first, string last)
    {
        var cut = RenderItems(States, parameters => parameters
            .Add(static p => p.Minimum, minimum is { } low ? Origin.AddHours(low) : null)
            .Add(static p => p.Maximum, maximum is { } high ? Origin.AddHours(high) : null));

        var labels = cut.FindAll("text.mussel-view-label[text-anchor='middle']").Select(static x => x.TextContent).ToList();
        Assert.Empty(cut.FindAll(".mussel-timeline-bands rect"));
        Assert.Equal([first, last], [labels[0], labels[^1]]);
    }

    [Fact]
    public void EachStateLastsUntilTheNextStartOfItsRow()
    {
        var cut = RenderItems(
            [new StateItem("A", Origin, "x"), new StateItem("A", Origin.AddHours(1), "y"), new StateItem("B", Origin, "z")],
            p => p.Add(static x => x.Maximum, Origin.AddHours(2)));

        var bands = cut.FindAll(".mussel-timeline-bands rect");
        Assert.Equal(3, bands.Count);
        var firstEnd = Double.Parse(bands[0].GetAttribute("x")!, CultureInfo.InvariantCulture) + Double.Parse(bands[0].GetAttribute("width")!, CultureInfo.InvariantCulture);
        Assert.Equal(Double.Parse(bands[1].GetAttribute("x")!, CultureInfo.InvariantCulture), firstEnd);
        var rows = cut.FindAll(".mussel-view-label").Select(static x => x.TextContent).Where(static x => x is "A" or "B").ToList();
        Assert.Equal(["A", "B"], rows);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    public void AStateThatNeverEndsIsDrawn(int offset)
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("Zone", TimeSpan.FromHours(offset), "Zone", "Zone");
        StateItem[] items = [new("A", Origin, "x", DateTimeOffset.MaxValue.UtcDateTime)];

        var cut = Render<MusselStateTimelineView<StateItem>>(parameters => parameters
            .Add(static p => p.Items, items)
            .Add(static p => p.Row, static x => x.Row)
            .Add(static p => p.Start, static x => x.Start)
            .Add(static p => p.End, static x => x.End)
            .Add(static p => p.State, static x => x.State)
            .Add(static p => p.Maximum, Origin.AddHours(2))
            .Add(static p => p.TimeZone, zone));

        Assert.Single(cut.FindAll(".mussel-timeline-bands rect"));
    }

    [Fact]
    public void DefaultTimesKeepTheSeparatorsOfTheTooltip()
    {
        StateItem[] items = [new("A", Origin, "x"), new("A", Origin.AddMinutes(30), "y")];

        var cut = Render<MusselStateTimelineView<StateItem>>(parameters => parameters
            .Add(static p => p.Items, items)
            .Add(static p => p.Row, static x => x.Row)
            .Add(static p => p.Start, static x => x.Start)
            .Add(static p => p.State, static x => x.State)
            .Add(static p => p.Maximum, Origin.AddHours(1))
            .Add(static p => p.Culture, new CultureInfo("fi-FI"))
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc));

        Assert.Contains("08:00", cut.FindAll(".mussel-view-label").Select(static x => x.TextContent));
        Assert.Contains("08:00 – 08:30", cut.Find(".mussel-timeline-bands rect").GetAttribute("data-tip"), StringComparison.Ordinal);
    }

    [Fact]
    public void EqualStatesNextToEachOtherMerge()
    {
        StateItem[] items = [new("A", Origin, "x"), new("A", Origin.AddHours(1), "x"), new("A", Origin.AddHours(2), "y")];

        var merged = RenderItems(items, p => p.Add(static x => x.Maximum, Origin.AddHours(3)));
        var separate = RenderItems(items, p => p.Add(static x => x.Maximum, Origin.AddHours(3)).Add(static x => x.MergeValues, false));

        Assert.Equal(2, merged.FindAll(".mussel-timeline-bands rect").Count);
        Assert.Equal(3, separate.FindAll(".mussel-timeline-bands rect").Count);
    }

    [Fact]
    public void AnEndLeavesAGapThatKeepsStatesApart()
    {
        var cut = RenderItems(
            [new StateItem("A", Origin, "x", Origin.AddHours(1)), new StateItem("A", Origin.AddHours(2), "x", Origin.AddHours(3))]);

        AssertTwoBandsApart(cut.FindAll(".mussel-timeline-bands rect"));
    }

    [Fact]
    public void AnItemWithoutAStateEndsThePreviousOne()
    {
        var cut = RenderItems(
            [new StateItem("A", Origin, "x"), new StateItem("A", Origin.AddHours(1), null), new StateItem("A", Origin.AddHours(2), "y")],
            p => p.Add(static x => x.Maximum, Origin.AddHours(3)));

        AssertTwoBandsApart(cut.FindAll(".mussel-timeline-bands rect"));
    }

    [Fact]
    public void MappingsMatchStatesOfTheSameValueAndType()
    {
        ChartValueMapping[] mappings =
        [
            new() { Value = 0.1f, Text = "Tenth" },
            new() { Value = 1.50m, Text = "Half past" },
            new() { Value = (Half)2.5, Text = "Two and a half" }
        ];
        var previous = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            var cut = RenderItems(
                [new StateItem("A", Origin, 0.1f), new StateItem("A", Origin.AddHours(1), 1.50m), new StateItem("A", Origin.AddHours(2), (Half)2.5)],
                p => p.Add(static x => x.Maximum, Origin.AddHours(3)).Add(static x => x.ValueMappings, mappings));

            Assert.Equal(["Tenth", "Half past", "Two and a half"], cut.FindAll(".mussel-view-legend-name").Select(static x => x.TextContent));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void MappingsGiveTheTextAndTheColor()
    {
        var cut = RenderItems(
            [new StateItem("A", Origin, "Up"), new StateItem("A", Origin.AddHours(1), "Down"), new StateItem("A", Origin.AddHours(2), 1)],
            p => p.Add(static x => x.Maximum, Origin.AddHours(3)).Add(static x => x.ValueMappings, Mappings));

        var bands = cut.FindAll(".mussel-timeline-bands rect");
        Assert.Equal(ChartColor.Level(ChartThresholdLevel.Good), bands[0].GetAttribute("fill"));
        Assert.Equal("#112233", bands[1].GetAttribute("fill"));
        Assert.Equal(ChartColor.Level(ChartThresholdLevel.Warning), bands[2].GetAttribute("fill"));
        Assert.Equal(["Running", "Down", "One"], cut.FindAll(".mussel-view-legend-name").Select(static x => x.TextContent));
        Assert.Contains("Running", cut.FindAll(".mussel-timeline-text").Select(static x => x.TextContent));
    }

    [Fact]
    public void ThresholdsMergeNumbersOfOneStep()
    {
        var cut = RenderItems(
            [new StateItem("A", Origin, 10d), new StateItem("A", Origin.AddHours(1), 20), new StateItem("A", Origin.AddHours(2), 70), new StateItem("A", Origin.AddHours(3), 90m)],
            p => p.Add(static x => x.Maximum, Origin.AddHours(4)).Add(static x => x.Thresholds, Levels));

        var bands = cut.FindAll(".mussel-timeline-bands rect");
        Assert.Equal(3, bands.Count);
        Assert.Equal(ChartColor.Level(ChartThresholdLevel.Good), bands[0].GetAttribute("fill"));
        Assert.Equal(ChartColor.Level(ChartThresholdLevel.Critical), bands[2].GetAttribute("fill"));
        Assert.Equal(["< 60", "Busy", "85+"], cut.FindAll(".mussel-view-legend-name").Select(static x => x.TextContent));
    }

    [Fact]
    public void ThresholdsThatAreNotNumbersAreLeftOutOfTheSteps()
    {
        ChartThreshold[] marked = [Levels[0], new() { Value = Double.NaN, Level = ChartThresholdLevel.Critical }, .. Levels[1..]];

        var cut = RenderItems(
            [new StateItem("A", Origin, 10d), new StateItem("A", Origin.AddHours(1), 20), new StateItem("A", Origin.AddHours(2), 70), new StateItem("A", Origin.AddHours(3), 90m)],
            p => p.Add(static x => x.Maximum, Origin.AddHours(4)).Add(x => x.Thresholds, marked));

        Assert.Equal(3, cut.FindAll(".mussel-timeline-bands rect").Count);
        Assert.Equal(["< 60", "Busy", "85+"], cut.FindAll(".mussel-view-legend-name").Select(static x => x.TextContent));
    }

    [Theory]
    [InlineData(Double.NaN)]
    [InlineData(Double.PositiveInfinity)]
    [InlineData(Double.NegativeInfinity)]
    public void ANumberThatIsNotFiniteEndsThePreviousState(double value)
    {
        var cut = RenderItems(
            [new StateItem("A", Origin, 10d), new StateItem("A", Origin.AddHours(1), value), new StateItem("A", Origin.AddHours(2), 20d)],
            p => p.Add(static x => x.Maximum, Origin.AddHours(3)));

        AssertTwoBandsApart(cut.FindAll(".mussel-timeline-bands rect"));
    }

    private static void AssertTwoBandsApart(IReadOnlyList<AngleSharp.Dom.IElement> bands)
    {
        Assert.Equal(2, bands.Count);
        var firstEnd = Double.Parse(bands[0].GetAttribute("x")!, CultureInfo.InvariantCulture) + Double.Parse(bands[0].GetAttribute("width")!, CultureInfo.InvariantCulture);
        Assert.True(Double.Parse(bands[1].GetAttribute("x")!, CultureInfo.InvariantCulture) > firstEnd);
    }

    [Fact]
    public void TooltipsAreLeftOutWithoutTheTrackball()
    {
        var cut = RenderItems(
            [new StateItem("A", Origin, "x"), new StateItem("A", Origin.AddHours(1), "y")],
            p => p.Add(static x => x.Maximum, Origin.AddHours(2)).Add(static x => x.TrackballMode, ChartTrackballMode.None));

        var bands = cut.FindAll(".mussel-timeline-bands rect");
        Assert.Equal(2, bands.Count);
        Assert.All(bands, static x => Assert.Null(x.GetAttribute("data-tip")));
    }

    [Fact]
    public void EachBandTipsOnlyItsOwnState()
    {
        var cut = RenderItems(
            [new StateItem("A", Origin, "x"), new StateItem("A", Origin.AddHours(1), "y")],
            p => p.Add(static x => x.Maximum, Origin.AddHours(2)));

        using var tip = JsonDocument.Parse(cut.FindAll(".mussel-timeline-bands rect")[1].GetAttribute("data-tip")!);
        Assert.Equal(2, tip.RootElement.GetProperty("r").GetArrayLength());
    }

    [Fact]
    public void ALoneBaseStepHasNoValueText()
    {
        ChartThreshold[] thresholds = [new() { Level = ChartThresholdLevel.Good }];

        var cut = RenderItems(
            [new StateItem("A", Origin, 10d), new StateItem("A", Origin.AddHours(1), 70d)],
            p => p.Add(static x => x.Maximum, Origin.AddHours(2)).Add(static x => x.Thresholds, thresholds));

        Assert.Equal(ChartColor.Level(ChartThresholdLevel.Good), cut.Find(".mussel-timeline-bands rect").GetAttribute("fill"));
        Assert.Empty(cut.FindAll(".mussel-timeline-text"));
        Assert.Empty(cut.FindAll(".mussel-view-legend-name"));
    }

    [Fact]
    public void NumbersBelowAFirstStepWithoutABaseTakeAStepOfTheirOwn()
    {
        ChartThreshold[] thresholds = [new() { Value = 60, Level = ChartThresholdLevel.Warning }, new() { Value = 85, Level = ChartThresholdLevel.Critical }];

        var cut = RenderItems(
            [new StateItem("A", Origin, 10d), new StateItem("A", Origin.AddHours(1), 70d)],
            p => p.Add(static x => x.Maximum, Origin.AddHours(2)).Add(static x => x.Thresholds, thresholds));

        var bands = cut.FindAll(".mussel-timeline-bands rect");
        Assert.Equal(ChartColor.Other, bands[0].GetAttribute("fill"));
        Assert.Equal(ChartColor.Level(ChartThresholdLevel.Warning), bands[1].GetAttribute("fill"));
        Assert.Equal(["< 60", "60+", "85+"], cut.FindAll(".mussel-view-legend-name").Select(static x => x.TextContent));
    }

    [Fact]
    public void NumbersWithoutThresholdsTakeAColorScaleAndNoLegend()
    {
        var cut = RenderItems(
            [new StateItem("A", Origin, 0d), new StateItem("A", Origin.AddHours(1), 50d), new StateItem("A", Origin.AddHours(2), 100d)],
            p => p.Add(static x => x.Maximum, Origin.AddHours(3)));

        var colors = cut.FindAll(".mussel-timeline-bands rect").Select(static x => x.GetAttribute("fill")).ToList();
        Assert.Equal(ChartColor.Level(ChartThresholdLevel.Good), colors[0]);
        Assert.Equal(ChartColor.Level(ChartThresholdLevel.Critical), colors[2]);
        Assert.Equal(3, colors.Distinct(StringComparer.Ordinal).Count());
        Assert.Empty(cut.FindAll(".mussel-view-legend-item"));
    }

    [Fact]
    public void NumbersOfTheWidestRangeTakeTheColorsOfTheirPlace()
    {
        var cut = RenderItems(
            [new StateItem("A", Origin, -1e308), new StateItem("A", Origin.AddHours(1), 0d), new StateItem("A", Origin.AddHours(2), 1e308)],
            p => p.Add(static x => x.Maximum, Origin.AddHours(3)));

        var colors = cut.FindAll(".mussel-timeline-bands rect").Select(static x => x.GetAttribute("fill")).ToList();
        Assert.Equal(ChartColor.Level(ChartThresholdLevel.Good), colors[0]);
        Assert.Equal(ChartColor.Level(ChartThresholdLevel.Critical), colors[2]);
        Assert.Equal(3, colors.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void TextOfABandFollowsTheOptions()
    {
        StateItem[] items = [new("A", Origin, "A long state name"), new("A", Origin.AddHours(1), "y")];

        var never = RenderItems(items, p => p.Add(static x => x.Maximum, Origin.AddHours(2)).Add(static x => x.ShowValue, ChartVisibilityMode.Never));
        var centered = RenderItems(items, p => p.Add(static x => x.Maximum, Origin.AddHours(2)).Add(static x => x.AlignValue, ChartValueAlignment.Center));
        var right = RenderItems(items, p => p.Add(static x => x.Maximum, Origin.AddHours(2)).Add(static x => x.AlignValue, ChartValueAlignment.Right));

        Assert.Empty(never.FindAll(".mussel-timeline-text"));
        Assert.NotEmpty(centered.FindAll(".mussel-timeline-text"));
        Assert.NotEmpty(right.FindAll(".mussel-timeline-text"));
        Assert.All(centered.FindAll(".mussel-timeline-text"), static x => Assert.Equal("middle", x.GetAttribute("text-anchor")));
        Assert.All(right.FindAll(".mussel-timeline-text"), static x => Assert.Equal("end", x.GetAttribute("text-anchor")));
    }

    [Fact]
    public void LongTextIsCutToTheBand()
    {
        var cut = RenderItems(
            [new StateItem("A", Origin, "A state name that is far too long for this band"), new StateItem("A", Origin.AddSeconds(1), "y")],
            p => p.Add(static x => x.Maximum, Origin.AddSeconds(5)));

        Assert.EndsWith(ChartText.Ellipsis, cut.FindAll(".mussel-timeline-text")[0].TextContent, StringComparison.Ordinal);
    }

    [Fact]
    public void BandsAreClippedToTheRange()
    {
        var cut = RenderItems(
            [new StateItem("A", Origin, "x"), new StateItem("A", Origin.AddHours(1), "y")],
            p => p.Add(static x => x.Minimum, Origin.AddMinutes(90)).Add(static x => x.Maximum, Origin.AddHours(2)));

        Assert.Single(cut.FindAll(".mussel-timeline-bands rect"));
    }

    [Theory]
    [InlineData("de-DE", "1/7.*3/7")]
    [InlineData("en-US", "7/1.*7/3")]
    public void DatesFollowTheOrderOfTheCulture(string culture, string pattern)
    {
        StateItem[] items = [new("A", Origin, "x"), new("A", Origin.AddDays(2), "y")];

        var cut = Render<MusselStateTimelineView<StateItem>>(parameters => parameters
            .Add(static p => p.Items, items)
            .Add(static p => p.Row, static x => x.Row)
            .Add(static p => p.Start, static x => x.Start)
            .Add(static p => p.State, static x => x.State)
            .Add(static p => p.Maximum, Origin.AddDays(3))
            .Add(static p => p.Culture, new CultureInfo(culture))
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc));

        Assert.Matches(pattern, cut.Find(".mussel-timeline-bands rect").GetAttribute("data-tip"));
    }

    [Fact]
    public void TooltipsShowTheDayOfABandFromAnotherDayAndTheShownEnd()
    {
        var cut = RenderItems(
            [new StateItem("A", Origin.AddHours(-9), "x"), new StateItem("B", Origin.AddMinutes(10), "y", DateTime.MaxValue)],
            p => p.Add(static x => x.Minimum, Origin).Add(static x => x.Maximum, Origin.AddHours(1)));

        var tips = cut.FindAll(".mussel-timeline-bands rect").Select(static x => x.GetAttribute("data-tip") ?? string.Empty).ToList();
        Assert.Contains("6/30 23:00 – 7/1 09:00", tips[0], StringComparison.Ordinal);
        Assert.Contains("08:10 – 09:00", tips[1], StringComparison.Ordinal);
        Assert.Contains("\"50m\"", tips[1], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("en-US", "2025/12/31 23:00 – 2026/1/1 01:00")]
    [InlineData("de-DE", "31/12/2025 23:00 – 1/1/2026 01:00")]
    public void TooltipsShowTheYearWhenTheRangeCrossesAYear(string culture, string title)
    {
        var first = new DateTime(2025, 12, 31, 23, 0, 0, DateTimeKind.Utc);
        StateItem[] items = [new("A", first, "x"), new("A", first.AddHours(2), "y")];

        var cut = Render<MusselStateTimelineView<StateItem>>(parameters => parameters
            .Add(static p => p.Items, items)
            .Add(static p => p.Row, static x => x.Row)
            .Add(static p => p.Start, static x => x.Start)
            .Add(static p => p.State, static x => x.State)
            .Add(static p => p.Maximum, first.AddHours(3))
            .Add(static p => p.Culture, new CultureInfo(culture))
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc));

        Assert.Contains(title, cut.Find(".mussel-timeline-bands rect").GetAttribute("data-tip"), StringComparison.Ordinal);
    }

    [Fact]
    public void TooltipHasTheTimesTheStateAndTheDuration()
    {
        var cut = RenderItems(
            [new StateItem("A", Origin, "x"), new StateItem("A", Origin.AddMinutes(150), "y")],
            p => p.Add(static x => x.Maximum, Origin.AddHours(4)));

        var band = cut.FindAll(".mussel-timeline-bands rect")[0];
        var tip = band.GetAttribute("data-tip");
        Assert.Contains("08:00 – 10:30", tip, StringComparison.Ordinal);
        Assert.Contains("\"A\",\"x\"", tip, StringComparison.Ordinal);
        Assert.Contains("2h 30m", tip, StringComparison.Ordinal);
        Assert.Equal("overlay", band.GetAttribute("data-mark"));
    }

    [Fact]
    public void StatesAcrossAChangeOfTheOffsetKeepTheirOrderAndLength()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Berlin");
        var start = new DateTime(2026, 10, 24, 23, 0, 0, DateTimeKind.Utc);
        StateItem[] items =
        [
            new("A", start, "x", start.AddHours(4)),
            new("B", start.AddHours(1), "x"),
            new("B", start.AddHours(1.5), "y"),
            new("B", start.AddHours(2), "x"),
            new("B", start.AddHours(2.5), "y")
        ];

        var cut = Render<MusselStateTimelineView<StateItem>>(parameters => parameters
            .Add(static p => p.Items, items)
            .Add(static p => p.Row, static x => x.Row)
            .Add(static p => p.Start, static x => x.Start)
            .Add(static p => p.End, static x => x.End)
            .Add(static p => p.State, static x => x.State)
            .Add(static p => p.Culture, CultureInfo.InvariantCulture)
            .Add(static p => p.TimeZone, zone)
            .Add(static p => p.Maximum, start.AddHours(4)));

        var tips = cut.FindAll(".mussel-timeline-bands rect").Select(static x => x.GetAttribute("data-tip") ?? string.Empty).ToList();
        Assert.Equal(5, tips.Count);
        Assert.Contains("01:00 – 04:00", tips[0], StringComparison.Ordinal);
        Assert.Contains("\"4h\"", tips[0], StringComparison.Ordinal);
        Assert.All(tips.Skip(1).Take(3), static x => Assert.Contains("30m", x, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(250, "250ms")]
    [InlineData(1500, "1s 500ms")]
    public void DurationsOfTimesWithMillisecondsKeepEveryTick(int milliseconds, string expected)
    {
        var cut = RenderItems(
            [new StateItem("A", Origin, "ok"), new StateItem("A", Origin.AddMilliseconds(milliseconds), "ng")],
            p => p.Add(static x => x.Maximum, Origin.AddSeconds(5)));

        Assert.Contains($"\"{expected}\"", cut.FindAll(".mussel-timeline-bands rect")[0].GetAttribute("data-tip"), StringComparison.Ordinal);
    }

    [Fact]
    public void AxisShowsTheTimesOfTheRange()
    {
        var cut = RenderItems(
            [new StateItem(null, Origin, "x")],
            p => p.Add(static x => x.Maximum, Origin.AddHours(6)));

        var labels = cut.FindAll(".mussel-view-label").Select(static x => x.TextContent).ToList();
        Assert.Contains("12:00", labels);
        Assert.NotEmpty(cut.FindAll("line.mussel-grid-line"));
    }

    [Fact]
    public void ShowsEmptyTextWithoutData()
    {
        var cut = RenderItems([], p => p.Add(static x => x.EmptyText, "No data"));

        Assert.Equal("No data", cut.Find(".mussel-empty text").TextContent);
    }

    [Theory]
    [InlineData(0, "0")]
    [InlineData(500, "500ms")]
    [InlineData(45_000, "45s")]
    [InlineData(150_000, "2m 30s")]
    [InlineData(9_000_000, "2h 30m")]
    [InlineData(93_600_000, "1d 2h")]
    [InlineData(1_209_600_000, "2w")]
    public void DurationIsWrittenLikeGrafana(long milliseconds, string expected)
    {
        Assert.Equal(expected, StateTimelineLayout.FormatDuration(milliseconds * TimeSpan.TicksPerMillisecond));
    }

    [Fact]
    public void ARingBufferIsCopiedBeforeItIsRead()
    {
        var buffer = new ChartRingBuffer<StateItem>(4);
        buffer.Push(new StateItem("A", Origin, "ok"));
        buffer.Push(new StateItem("A", Origin.AddMinutes(1), "ok"));
        var seen = new HashSet<StateItem>();

        Render<MusselStateTimelineView<StateItem>>(parameters => parameters
            .Add(static p => p.Items, buffer)
            .Add(static p => p.Row, static x => x.Row)
            .Add(static p => p.Start, static x => x.Start)
            .Add(p => p.State, x =>
            {
                seen.Add(x);
                buffer.Clear();
                return x.State;
            }));

        Assert.Equal(2, seen.Count);
    }
}
