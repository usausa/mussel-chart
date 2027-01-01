namespace MusselChart;

using AngleSharp.Dom;

public sealed class MusselChartDashTests : BunitContext
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public enum DashChange
    {
        Items,
        Interpolation,
        ConnectNulls,
        MaxGap,
        Downsampling,
        PositionScale
    }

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
    public void ADashedLineIsWrittenInThePiecesOfASolidLine()
    {
        var cut = RenderLine(100, [4, 2]);
        var solid = RenderLine(100, null);

        Assert.Equal(4, cut.FindAll(".mussel-stroke path").Count);
        Assert.Equal(solid.FindAll(".mussel-stroke path").Select(static x => x.GetAttribute("d")), cut.FindAll(".mussel-stroke path").Select(static x => x.GetAttribute("d")));
        Assert.All(cut.FindAll(".mussel-stroke path"), static x => Assert.Equal("12 6", x.GetAttribute("stroke-dasharray")));
        Assert.All(solid.FindAll(".mussel-stroke path"), static x => Assert.False(x.HasAttribute("stroke-dashoffset")));
    }

    [Theory]
    [InlineData(ChartLineInterpolation.Linear, ChartOrientation.Vertical, new double[] { 4, 2 }, 18, 0.02)]
    [InlineData(ChartLineInterpolation.Linear, ChartOrientation.Horizontal, new double[] { 4, 2 }, 18, 0.02)]
    [InlineData(ChartLineInterpolation.Linear, ChartOrientation.Vertical, new[] { 1.5 }, 9, 0.02)]
    [InlineData(ChartLineInterpolation.Linear, ChartOrientation.Vertical, new[] { 0.35, 0.35 }, 2.2, 0.02)]
    [InlineData(ChartLineInterpolation.Smooth, ChartOrientation.Vertical, new double[] { 4, 2 }, 18, 0.3)]
    [InlineData(ChartLineInterpolation.StepAfter, ChartOrientation.Vertical, new double[] { 4, 2 }, 18, 0.02)]
    [InlineData(ChartLineInterpolation.StepBefore, ChartOrientation.Vertical, new double[] { 4, 2 }, 18, 0.02)]
    public void EachPieceStartsWhereTheDashesOfThePieceBeforeItEnd(ChartLineInterpolation interpolation, ChartOrientation orientation, double[] pattern, double total, double tolerance)
    {
        var items = Enumerable.Range(0, 100).Select(static i => new Sample(i, Scattered(i))).ToArray();
        var cut = RenderItems(items, pattern, interpolation, orientation);

        var paths = cut.FindAll(".mussel-stroke path");
        var place = 0d;
        Assert.False(paths[0].HasAttribute("stroke-dashoffset"));
        for (var i = 0; i < paths.Count; i++)
        {
            Assert.InRange(Apart(OffsetOf(paths[i]), place, total), 0, tolerance);
            place += LengthsOf(cut, paths[i])[^1].Length;
        }
    }

    [Fact]
    public void TheDashesStartAgainAfterAMissingValue()
    {
        var cut = RenderLine(80, [4, 2], missing: 50);

        var paths = cut.FindAll(".mussel-stroke path");
        Assert.Equal([32, 19, 29], paths.Select(static x => x.GetAttribute("d")!.Split(' ').Length));
        Assert.Equal([false, true, false], paths.Select(static x => x.HasAttribute("stroke-dashoffset")));
    }

    [Theory]
    [InlineData(ChartLineInterpolation.Linear, 0)]
    [InlineData(ChartLineInterpolation.Linear, 200)]
    [InlineData(ChartLineInterpolation.StepAfter, 0)]
    [InlineData(ChartLineInterpolation.Smooth, 0)]
    public void AFlowingLineWritesOnlyItsLastPiecesAndItsDashesStayOnItsPoints(ChartLineInterpolation interpolation, int spare)
    {
        var bent = interpolation == ChartLineInterpolation.Smooth ? 1 : 0;
        var (cut, push) = RenderFlow(interpolation, 300, 300 + spare, 299);

        var pieces = PiecesOf(cut);
        var phases = PhasesOf(cut);
        for (var i = 0; i < 120; i++)
        {
            push();
            var currentPieces = PiecesOf(cut);
            var currentPhases = PhasesOf(cut);

            Assert.InRange(currentPieces.Except(pieces).Count(), 1, 3);
            var shared = currentPhases.Where(x => phases.ContainsKey(x.Key)).Skip(bent).SkipLast(bent).ToList();
            Assert.InRange(shared.Count, 250, 700);
            Assert.All(shared, x => Assert.InRange(Apart(x.Value, phases[x.Key], 12), 0, 0.05));
            (pieces, phases) = (currentPieces, currentPhases);
        }
    }

    [Theory]
    [InlineData(ChartLineInterpolation.Linear, 20, ChartDownsampling.Auto)]
    [InlineData(ChartLineInterpolation.Linear, 60, ChartDownsampling.Auto)]
    [InlineData(ChartLineInterpolation.StepBefore, 60, ChartDownsampling.Auto)]
    [InlineData(ChartLineInterpolation.Smooth, 20, ChartDownsampling.Auto)]
    [InlineData(ChartLineInterpolation.Smooth, 32, ChartDownsampling.None)]
    [InlineData(ChartLineInterpolation.Smooth, 60, ChartDownsampling.Auto)]
    public void TheDashesStayOnTheirPointsWhenTheOldestPointInTheViewLeaves(ChartLineInterpolation interpolation, int count, ChartDownsampling downsampling)
    {
        var bent = interpolation == ChartLineInterpolation.Smooth ? 1 : 0;
        var (cut, push) = RenderFlow(interpolation, count, count, count + 8, downsampling: downsampling);

        var pieces = PiecesOf(cut);
        var phases = PhasesOf(cut);
        for (var i = 0; i < 100; i++)
        {
            push();
            var currentPieces = PiecesOf(cut);
            var currentPhases = PhasesOf(cut);

            Assert.InRange(currentPieces.Except(pieces).Count(), 1, 4);
            Assert.DoesNotContain(phases.Keys.First(), currentPhases.Keys);
            var shared = currentPhases.Where(x => phases.ContainsKey(x.Key)).Skip(bent).SkipLast(bent).ToList();
            Assert.True(shared.Count >= count - 5);
            Assert.All(shared, x => Assert.InRange(Apart(x.Value, phases[x.Key], 12), 0, 0.05));
            (pieces, phases) = (currentPieces, currentPhases);
        }
    }

    [Theory]
    [InlineData(ChartLineInterpolation.Linear, false, 200, 50, 0.7)]
    [InlineData(ChartLineInterpolation.Linear, true, 200, 50, 0.7)]
    [InlineData(ChartLineInterpolation.StepAfter, false, 200, 50, 0.7)]
    [InlineData(ChartLineInterpolation.Smooth, false, 200, 50, 0.7)]
    [InlineData(ChartLineInterpolation.Smooth, true, 200, 50, 0.7)]
    [InlineData(ChartLineInterpolation.Linear, false, 200, 50, 6)]
    [InlineData(ChartLineInterpolation.Linear, true, 200, 50, 6)]
    [InlineData(ChartLineInterpolation.Linear, true, 9000, 3000, 41)]
    public void TheDashesStayOnTheirPointsWhileTheViewIsPanned(ChartLineInterpolation interpolation, bool time, int count, double span, double step)
    {
        var bent = interpolation == ChartLineInterpolation.Smooth ? 2 : 0;
        var (cut, show) = RenderView(Readings(count, 0), interpolation, time, span, span);

        var phases = PhasesOf(cut);
        foreach (var move in new[] { 1, 2, 3, 4, 5, 6, 5, 4, 3, 2, 1, 0, -1, -2 })
        {
            show(span + (move * step), span);
            var current = PhasesOf(cut);

            var shared = current.Where(x => phases.ContainsKey(x.Key)).Skip(bent).SkipLast(bent).ToList();
            Assert.True(shared.Count >= 35);
            Assert.All(shared, x => Assert.InRange(Apart(x.Value, phases[x.Key], 12), 0, bent > 0 ? 0.3 : 0.1));
            phases = current;
        }
    }

    [Theory]
    [InlineData(15, 3)]
    [InlineData(80, 31)]
    public void TheBendsAtTheEndsOfTheViewDoNotMoveTheDashesOfASmoothLine(double span, double move)
    {
        var (cut, show) = RenderView(Readings(200, 0), ChartLineInterpolation.Smooth, true, 50.5, span);
        var phases = PhasesOf(cut);

        show(50.5 + move, span);

        var shared = PhasesOf(cut).Where(x => phases.ContainsKey(x.Key)).Skip(2).SkipLast(2).ToList();
        Assert.True(shared.Count >= 10);
        Assert.All(shared, x => Assert.InRange(Apart(x.Value, phases[x.Key], 12), 0, 0.3));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EveryLineBetweenMissingValuesKeepsItsDashesWhileTheViewIsPanned(bool time)
    {
        var (cut, show) = RenderView(Readings(200, 9), ChartLineInterpolation.Linear, time, 104, 50);

        var phases = PhasesOf(cut);
        for (var i = 1; i <= 25; i++)
        {
            show(104 - (i * 2.5), 50);
            var current = PhasesOf(cut);

            var shared = current.Where(x => phases.ContainsKey(x.Key)).ToList();
            Assert.True(shared.Count >= 35);
            Assert.All(shared, x => Assert.InRange(Apart(x.Value, phases[x.Key], 12), 0, 0.1));
            phases = current;
        }
    }

    [Theory]
    [InlineData(200, 50, 52, 120, 30)]
    [InlineData(60000, 15000, 16000, 35997, 20000)]
    public void ALineWithoutAPointOfTheViewBeforeItStartsItsDashesAgain(int count, double start, double next, double last, double span)
    {
        var (cut, show) = RenderView(Readings(count, 0), ChartLineInterpolation.Linear, true, start, span);
        show(next, span);
        Assert.NotEqual(0, OffsetOf(cut.Find(".mussel-stroke path")));

        show(last, span);

        Assert.Equal(0, OffsetOf(cut.Find(".mussel-stroke path")));
    }

    [Fact]
    public void TheDashesOfAFlowingLineOnANumericAxisStayOnTheirPoints()
    {
        var buffer = new ChartRingBuffer<Sample>(60);
        for (var i = 0; i < 60; i++)
        {
            buffer.Push(new Sample(i, Scattered(i)));
        }

        var cut = Render<MusselChartView>(parameters => parameters
            .AddChildContent<NumericXAxis>(static axis => axis.Add(static p => p.Minimum, 0).Add(static p => p.Maximum, 100))
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.Minimum, 0).Add(static p => p.Maximum, 100))
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, buffer)
                .Add(static p => p.XValue, static x => x.X)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.DashPattern, [4, 2])));

        var phases = PlacesOf();
        for (var i = 60; i < 95; i++)
        {
            buffer.Push(new Sample(i, Scattered(i)));
            cut.Render();
            var current = PlacesOf();

            Assert.Equal(60, current.Count);
            Assert.All(phases.Keys.Skip(1), x => Assert.InRange(Apart(current[x], phases[x], 12), 0, 0.1));
            phases = current;
        }

        Dictionary<double, double> PlacesOf() => PhasesOf(cut).ToDictionary(x => Math.Round((Number(x.Key.Split(',')[1]) / cut.ValueScale()) + cut.ValueBase(), 4), static x => x.Value);
    }

    [Theory]
    [InlineData(DashChange.Items)]
    [InlineData(DashChange.Interpolation)]
    [InlineData(DashChange.ConnectNulls)]
    [InlineData(DashChange.MaxGap)]
    [InlineData(DashChange.Downsampling)]
    [InlineData(DashChange.PositionScale)]
    public void TheDashesStartAgainWhenTheLengthsOfTheLineChange(DashChange change)
    {
        var (cut, show) = RenderView(Readings(200, 40), ChartLineInterpolation.Linear, true, 50, 50);
        show(52.5, 50);
        var series = cut.FindComponent<LineSeries<Reading>>();
        Assert.NotEqual(0, OffsetOf(cut.Find(".mussel-stroke path")));

        switch (change)
        {
            case DashChange.Items:
                series.Render(static parameters => parameters.Add(static p => p.Items, Readings(200, 40)));
                break;
            case DashChange.Interpolation:
                series.Render(static parameters => parameters.Add(static p => p.Interpolation, ChartLineInterpolation.StepAfter));
                break;
            case DashChange.ConnectNulls:
                series.Render(static parameters => parameters.Add(static p => p.ConnectNulls, true));
                break;
            case DashChange.MaxGap:
                series.Render(static parameters => parameters.Add(static p => p.MaxGap, TimeSpan.FromSeconds(30)));
                break;
            case DashChange.Downsampling:
                cut.Render(static parameters => parameters.Add(static p => p.Downsampling, ChartDownsampling.None));
                break;
            default:
                show(52.5, 45);
                break;
        }

        Assert.Equal(0, OffsetOf(cut.Find(".mussel-stroke path")));
    }

    [Fact]
    public void TheDashesStartAgainWhenTheValuesOfTheViewChangeTheScale()
    {
        Reading[] items = [.. Readings(200, 0).Select(static (x, index) => index == 104 ? x with { Value = 150 } : x)];
        var (cut, show) = RenderView(items, ChartLineInterpolation.Linear, true, 50, 50);
        cut.FindComponent<NumericAxis>().Render(static parameters => parameters.Add(static p => p.Maximum, null));
        show(52.5, 50);
        Assert.NotEqual(0, OffsetOf(cut.Find(".mussel-stroke path")));

        show(55, 50);

        Assert.Equal(0, OffsetOf(cut.Find(".mussel-stroke path")));
    }

    [Fact]
    public void ALineThatWasSolidStartsItsDashesAgain()
    {
        var (cut, show) = RenderView(Readings(200, 0), ChartLineInterpolation.Linear, true, 50, 50);
        show(52.5, 50);
        var series = cut.FindComponent<LineSeries<Reading>>();
        series.Render(static parameters => parameters.Add(static p => p.DashPattern, null).Add(static p => p.Interpolation, ChartLineInterpolation.StepAfter));

        series.Render(static parameters => parameters.Add(static p => p.DashPattern, [4, 2]).Add(static p => p.Interpolation, ChartLineInterpolation.Linear));

        Assert.Equal(0, OffsetOf(cut.Find(".mussel-stroke path")));
    }

    [Fact]
    public void ALineThatWasHiddenStartsItsDashesAgain()
    {
        var (cut, show) = RenderView(Readings(200, 0), ChartLineInterpolation.Linear, true, 50, 50);
        show(52.5, 50);
        var series = cut.FindComponent<LineSeries<Reading>>();
        series.Render(static parameters => parameters.Add(static p => p.IsVisible, false));

        series.Render(static parameters => parameters.Add(static p => p.IsVisible, true));

        Assert.Equal(0, OffsetOf(cut.Find(".mussel-stroke path")));
    }

    [Fact]
    public void ThePointAfterAFullPieceOfASmoothLineBendsTheEndOfThatPiece()
    {
        var (cut, push) = RenderFlow(ChartLineInterpolation.Smooth, 32, 40, 120, static i => i < 31 ? (i, 50) : (71 + ((i - 31) * 40), (i - 31) * 100), ChartDownsampling.None);

        Assert.Single(cut.FindAll(".mussel-stroke path"));
        var before = LengthsOf(cut, cut.Find(".mussel-stroke path"))[^1].Length;
        push();

        var paths = cut.FindAll(".mussel-stroke path");
        var after = LengthsOf(cut, paths[0])[^1].Length;
        Assert.Equal(2, paths.Count);
        Assert.True(Math.Abs(after - before) > 0.5);
        Assert.InRange(Apart(OffsetOf(paths[1]), after, 12), 0, 0.2);
    }

    [Theory]
    [InlineData(ChartLineInterpolation.Linear, 0.02)]
    [InlineData(ChartLineInterpolation.Smooth, 0.3)]
    public void EachPieceFollowsTheOneBeforeItWhenTheScaleOfAnAxisChanges(ChartLineInterpolation interpolation, double tolerance)
    {
        var (cut, _) = RenderFlow(interpolation, 100, 100, 99);
        var pieces = PiecesOf(cut);

        cut.FindComponent<NumericAxis>().Render(static parameters => parameters.Add(static p => p.Maximum, 150));
        AssertJoined();

        cut.FindComponent<DateTimeAxis>().Render(static parameters => parameters.Add(static p => p.WindowSize, TimeSpan.FromSeconds(130)));
        AssertJoined();

        void AssertJoined()
        {
            var current = PiecesOf(cut);
            Assert.Equal(pieces.Select(static x => x.Path), current.Select(static x => x.Path));
            Assert.All(pieces.Zip(current).Skip(1), static x => Assert.NotEqual(x.First.Offset, x.Second.Offset));
            var paths = cut.FindAll(".mussel-stroke path");
            for (var i = 1; i < paths.Count; i++)
            {
                Assert.InRange(Apart(OffsetOf(paths[i]), OffsetOf(paths[i - 1]) + LengthsOf(cut, paths[i - 1])[^1].Length, 12), 0, tolerance);
            }

            pieces = current;
        }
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

        Assert.Equal(["8 4", "8 4"], cut.FindAll(".mussel-stroke path").Select(static x => x.GetAttribute("stroke-dasharray")));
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

    private (IRenderedComponent<MusselChartView> Cut, Action<double, double> Show) RenderView(Reading[] items, ChartLineInterpolation interpolation, bool time, double start, double span)
    {
        var cut = Render<MusselChartView>(parameters =>
        {
            parameters.Add(static p => p.TimeZone, TimeZoneInfo.Utc).AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.Minimum, 0).Add(static p => p.Maximum, 100));
            if (time)
            {
                parameters.AddChildContent<DateTimeAxis>(axis => axis.Add(static p => p.Minimum, Start.AddSeconds(start)).Add(static p => p.Maximum, Start.AddSeconds(start + span)));
            }
            else
            {
                parameters.AddChildContent<NumericXAxis>(axis => axis.Add(static p => p.Minimum, start).Add(static p => p.Maximum, start + span));
            }

            parameters.AddChildContent<LineSeries<Reading>>(series =>
            {
                series.Add(static p => p.Items, items).Add(static p => p.Y, static x => x.Value).Add(static p => p.Interpolation, interpolation).Add(static p => p.DashPattern, [4, 2]);
                if (time)
                {
                    series.Add(static p => p.X, static x => x.Time);
                }
                else
                {
                    series.Add(static p => p.XValue, static x => (x.Time - Start).TotalSeconds);
                }
            });
        });
        return (cut, (from, length) =>
        {
            if (time)
            {
                cut.FindComponent<DateTimeAxis>().Render(parameters => parameters.Add(static p => p.Minimum, Start.AddSeconds(from)).Add(static p => p.Maximum, Start.AddSeconds(from + length)));
            }
            else
            {
                cut.FindComponent<NumericXAxis>().Render(parameters => parameters.Add(static p => p.Minimum, from).Add(static p => p.Maximum, from + length));
            }
        });
    }

    private (IRenderedComponent<MusselChartView> Cut, Action Push) RenderFlow(ChartLineInterpolation interpolation, int count, int capacity, double window, Func<int, (double Seconds, double Value)>? place = null, ChartDownsampling downsampling = ChartDownsampling.Auto)
    {
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var buffer = new ChartRingBuffer<Reading>(capacity);
        var index = 0;
        while (index < count)
        {
            Add();
        }

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Downsampling, downsampling)
            .AddChildContent<DateTimeAxis>(axis => axis.Add(static p => p.WindowSize, TimeSpan.FromSeconds(window)))
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.Minimum, 0).Add(static p => p.Maximum, 100))
            .AddChildContent<LineSeries<Reading>>(series => series
                .Add(static p => p.Items, buffer)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.Interpolation, interpolation)
                .Add(static p => p.DashPattern, [4, 2])));
        return (cut, () =>
        {
            Add();
            cut.Render();
        });

        void Add()
        {
            var (seconds, value) = place?.Invoke(index) ?? (index, Scattered(index));
            buffer.Push(new Reading(start.AddSeconds(seconds), value));
            index++;
        }
    }

    private IRenderedComponent<MusselChartView> RenderLine(int count, double[]? pattern, int missing = -1, ChartLegendMode mode = ChartLegendMode.List) =>
        RenderItems(Items(count, missing), pattern, ChartLineInterpolation.Linear, ChartOrientation.Vertical, mode);

    private IRenderedComponent<MusselChartView> RenderItems(Sample[] items, double[]? pattern, ChartLineInterpolation interpolation, ChartOrientation orientation, ChartLegendMode mode = ChartLegendMode.List) =>
        Render<MusselChartView>(parameters => parameters
            .Add(static p => p.LegendMode, mode)
            .Add(static p => p.LegendVisible, true)
            .Add(static p => p.Orientation, orientation)
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.XValue, static x => x.X)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.Title, "a")
                .Add(static p => p.Thickness, 3)
                .Add(static p => p.Interpolation, interpolation)
                .Add(static p => p.DashPattern, pattern)));

    private static List<(string? Path, string? Offset)> PiecesOf(IRenderedComponent<MusselChartView> cut) =>
        cut.FindAll(".mussel-stroke path").Select(static x => (x.GetAttribute("d"), x.GetAttribute("stroke-dashoffset"))).ToList();

    private static Dictionary<string, double> PhasesOf(IRenderedComponent<MusselChartView> cut)
    {
        var phases = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var path in cut.FindAll(".mussel-stroke path"))
        {
            foreach (var (key, length) in LengthsOf(cut, path))
            {
                phases[key] = OffsetOf(path) + length;
            }
        }

        return phases;
    }

    private static List<(string Key, double Length)> LengthsOf(IRenderedComponent<MusselChartView> cut, IElement path)
    {
        const int Steps = 200;

        var matrix = cut.Find(".mussel-plot").GetAttribute("transform")!["matrix(".Length..^1].Split(' ').Select(Number).ToArray();
        var lengths = new List<(string, double)>();
        var controls = new List<(double X, double Y)>();
        var (x, y) = (0d, 0d);
        var length = 0d;
        var curve = false;
        foreach (var token in path.GetAttribute("d")!.Split(' '))
        {
            curve = Char.IsLetter(token[0]) ? token[0] == 'C' : curve;
            var key = token.TrimStart('M', 'L', 'C');
            var parts = key.Split(',');
            var (px, py) = (Number(parts[0]), Number(parts[1]));
            var place = ((matrix[0] * px) + (matrix[2] * py), (matrix[1] * px) + (matrix[3] * py));
            controls.Add(place);
            if (curve && (controls.Count < 3))
            {
                continue;
            }

            if (lengths.Count > 0)
            {
                var (startX, startY) = (x, y);
                for (var i = 1; i <= Steps; i++)
                {
                    var t = (double)i / Steps;
                    var u = 1 - t;
                    var (nextX, nextY) = curve
                        ? ((u * u * u * startX) + (3 * u * u * t * controls[0].X) + (3 * u * t * t * controls[1].X) + (t * t * t * controls[2].X), (u * u * u * startY) + (3 * u * u * t * controls[0].Y) + (3 * u * t * t * controls[1].Y) + (t * t * t * controls[2].Y))
                        : ((u * startX) + (t * place.Item1), (u * startY) + (t * place.Item2));
                    length += Math.Sqrt(((nextX - x) * (nextX - x)) + ((nextY - y) * (nextY - y)));
                    (x, y) = (nextX, nextY);
                }
            }

            (x, y) = place;
            controls.Clear();
            lengths.Add((key, length));
        }

        return lengths;
    }

    private static double OffsetOf(IElement path) => path.GetAttribute("stroke-dashoffset") is { } text ? Number(text) : 0;

    private static double Apart(double first, double second, double total)
    {
        var rest = Math.Abs(first - second) % total;
        return Math.Min(rest, total - rest);
    }

    private static double Number(string text) => Double.Parse(text, CultureInfo.InvariantCulture);

    private static double Scattered(int index) => ((index * index * 577) % 1009) / 10.09;

    private static Sample[] Items(int count, int missing) => Enumerable.Range(0, count).Select(i => new Sample(i, i == missing ? Double.NaN : i * i)).ToArray();

    private static Reading[] Readings(int count, int missing) => Enumerable.Range(0, count).Select(i => new Reading(Start.AddSeconds(i), (missing > 0) && (i % missing == missing - 1) ? Double.NaN : Scattered(i))).ToArray();

    private sealed record Sample(double X, double Value);

    private sealed record Reading(DateTime Time, double Value);
}
