namespace MusselChart;

using System.Collections.ObjectModel;

public sealed class MusselChartMarkerTests : BunitContext
{
    private const string Diamond = "M0 -5.66L5.66 0L0 5.66L-5.66 0Z";

    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly Sample[] Peak = [new(Start, 0, 1), new(Start.AddSeconds(1), 2, 1), new(Start.AddSeconds(2), 1, 1)];

    public MusselChartMarkerTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void ASparseLineMarksEveryPointWithTheCapsOfALineTooShortToSee()
    {
        var cut = RenderLine(Peak);

        var group = cut.Find(".mussel-plot > .mussel-series > .mussel-point-markers");
        Assert.Equal("mussel-point-markers mussel-point-caps", group.GetAttribute("class"));
        Assert.Equal("#2A78D6", group.GetAttribute("stroke"));
        Assert.Equal("8", group.GetAttribute("stroke-width"));
        Assert.Equal("round", group.GetAttribute("stroke-linecap"));
        Assert.Equal(["M0,0h5e-4M1,2h5e-4M2,1h5e-4"], group.QuerySelectorAll("path").Select(static x => x.GetAttribute("d")));
        Assert.Null(cut.Find(".mussel-plot").GetAttribute("style"));
    }

    [Fact]
    public void SquaresTakeSquareCaps()
    {
        var cut = RenderLine(Peak, static series => series.Add(static p => p.MarkerShape, ChartMarkerShape.Square).Add(static p => p.MarkerSize, 10d));

        var group = cut.Find(".mussel-point-markers");
        Assert.Equal("square", group.GetAttribute("stroke-linecap"));
        Assert.Equal("10", group.GetAttribute("stroke-width"));
    }

    [Fact]
    public void EachChunkMarksItsOwnPointsOnce()
    {
        var cut = RenderLine(Dense(40), static series => series.Add(static p => p.ShowMarkers, ChartVisibilityMode.Always));

        var paths = cut.FindAll(".mussel-point-markers path").Select(static x => x.GetAttribute("d")!).ToList();
        Assert.Equal(2, paths.Count);
        Assert.Equal(32, Marks(paths[0]));
        Assert.Equal(8, Marks(paths[1]));
        Assert.StartsWith("M32,0h5e-4", paths[1], StringComparison.Ordinal);
    }

    [Fact]
    public void AStreamChangesOnlyTheMarkersOfTheLastChunk()
    {
        var buffer = new ChartRingBuffer<Sample>(100);
        foreach (var item in Dense(40))
        {
            buffer.Push(item);
        }

        var cut = RenderLine(buffer, static series => series.Add(static p => p.ShowMarkers, ChartVisibilityMode.Always).Add(static p => p.Interpolation, ChartLineInterpolation.Smooth));
        var before = cut.FindAll(".mussel-point-markers path").Select(static x => x.GetAttribute("d")).ToList();

        buffer.Push(new Sample(Start.AddSeconds(40), 1));
        cut.Render();

        var after = cut.FindAll(".mussel-point-markers path").Select(static x => x.GetAttribute("d")).ToList();
        Assert.Equal(before[0], after[0]);
        Assert.Equal(before[1] + "M40,0h5e-4", after[1]);
    }

    [Fact]
    public void ADiamondIsAShapeInPixelsUnderThePlotScale()
    {
        var cut = RenderLine(Peak, static series => series.Add(static p => p.MarkerShape, ChartMarkerShape.Diamond));

        var group = cut.Find(".mussel-point-markers");
        Assert.Equal("mussel-point-markers mussel-point-shapes", group.GetAttribute("class"));
        Assert.Equal("#2A78D6", group.GetAttribute("fill"));
        var markers = group.QuerySelectorAll("path");
        Assert.Equal([Diamond, Diamond, Diamond], markers.Select(static x => x.GetAttribute("d")));
        Assert.Equal(["translate:0px 0px", "translate:1px 2px", "translate:2px 1px"], markers.Select(static x => x.GetAttribute("style")));
    }

    [Fact]
    public void ThePlotGroupUndoesItsScaleForTheDiamonds()
    {
        var cut = RenderLine(Peak, static series => series.Add(static p => p.MarkerShape, ChartMarkerShape.Diamond));

        var plot = cut.Find(".mussel-plot");
        var matrix = plot.GetAttribute("transform")!["matrix(".Length..^1].Split(' ').Select(static x => Double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        var style = plot.GetAttribute("style")!.Split(';').Select(static x => x.Split(':')).ToDictionary(static x => x[0], static x => Double.Parse(x[1], CultureInfo.InvariantCulture));
        Assert.Equal(1 / matrix[0], style["--mussel-inverse-x"], 9);
        Assert.Equal(-1 / matrix[3], style["--mussel-inverse-y"], 9);
    }

    [Fact]
    public void ADenseLineHasNoMarkers()
    {
        var cut = RenderLine(Dense(200));

        Assert.Empty(cut.FindAll(".mussel-point-markers"));
    }

    [Fact]
    public void ADenseLineStillMarksItsIsolatedPoints()
    {
        var cut = RenderLine(Isolated());

        Assert.Equal(["M101,0h5e-4M199,0h5e-4"], cut.FindAll(".mussel-point-markers path").Select(static x => x.GetAttribute("d")));
    }

    [Fact]
    public async Task APointBetweenGapsStreamedInIsMarked()
    {
        var items = new ObservableCollection<Sample>(Dense(200));
        var cut = RenderLine(items);
        var unmarked = cut.FindAll(".mussel-point-markers").Count == 0;

        await cut.InvokeAsync(() =>
        {
            items.Add(new Sample(Start.AddSeconds(200), Double.NaN));
            items.Add(new Sample(Start.AddSeconds(201), 1));
            items.Add(new Sample(Start.AddSeconds(202), Double.NaN));
        });
        await cut.WaitForAssertionAsync(() => Assert.Equal(["M201,0h5e-4"], cut.FindAll(".mussel-point-markers path").Select(static x => x.GetAttribute("d"))));

        Assert.True(unmarked);
    }

    [Fact]
    public async Task PointsBetweenGapsStayMarkedWhenPointsLeaveTheFront()
    {
        var items = new ObservableCollection<Sample>(Isolated());
        var cut = RenderLine(items);
        var renders = cut.RenderCount;

        await cut.InvokeAsync(() =>
        {
            items.RemoveAt(0);
            items.RemoveAt(0);
            items.RemoveAt(0);
        });
        await cut.WaitForAssertionAsync(() => Assert.True(cut.RenderCount > renders));

        Assert.Equal(["M101,0h5e-4M199,0h5e-4"], cut.FindAll(".mussel-point-markers path").Select(static x => x.GetAttribute("d")));
    }

    [Fact]
    public async Task APointBeforeALastItemReplacedByAGapIsMarkedUntilTheGapIsFilled()
    {
        var items = new ObservableCollection<Sample>(Dense(200));
        items[197] = items[197] with { Value = Double.NaN };
        var cut = RenderLine(items);
        var unmarked = cut.FindAll(".mussel-point-markers").Count == 0;

        await cut.InvokeAsync(() => items[199] = items[199] with { Value = Double.NaN });
        await cut.WaitForAssertionAsync(() => Assert.Equal(["M198,0h5e-4"], cut.FindAll(".mussel-point-markers path").Select(static x => x.GetAttribute("d"))));
        await cut.InvokeAsync(() => items[199] = items[199] with { Value = 1 });
        await cut.WaitForAssertionAsync(() => Assert.Empty(cut.FindAll(".mussel-point-markers")));

        Assert.True(unmarked);
    }

    [Fact]
    public void ASingleGapStillMarksThePointItLeavesAlone()
    {
        var items = Dense(200);
        items[198] = items[198] with { Value = Double.NaN };

        var cut = RenderLine(items);

        Assert.Equal(["M199,0h5e-4"], cut.FindAll(".mussel-point-markers path").Select(static x => x.GetAttribute("d")));
    }

    [Fact]
    public void IsolatedDiamondsAreShapesOfTheirOwn()
    {
        var cut = RenderLine(Isolated(), static series => series.Add(static p => p.MarkerShape, ChartMarkerShape.Diamond));

        Assert.Equal(["translate:101px 0px", "translate:199px 0px"], cut.FindAll(".mussel-point-markers path").Select(static x => x.GetAttribute("style")));
    }

    [Fact]
    public void NeverHidesEvenTheIsolatedPoints()
    {
        var cut = RenderLine(Isolated(), static series => series.Add(static p => p.ShowMarkers, ChartVisibilityMode.Never));

        Assert.Empty(cut.FindAll(".mussel-point-markers"));
    }

    [Fact]
    public void AlwaysMarksEveryPointOfADenseLine()
    {
        var items = Dense(200);
        items[50] = items[50] with { Value = Double.NaN };

        var cut = RenderLine(items, static series => series.Add(static p => p.ShowMarkers, ChartVisibilityMode.Always));

        Assert.Equal(199, cut.FindAll(".mussel-point-markers path").Sum(static x => Marks(x.GetAttribute("d")!)));
    }

    [Theory]
    [InlineData(2d, 33)]
    [InlineData(4d, 0)]
    public void TheSpacingThatShowsTheMarkersGrowsWithTheThickness(double thickness, int expected)
    {
        var cut = RenderLine(Dense(33), series => series.Add(static p => p.Thickness, thickness));

        Assert.Equal(expected, cut.FindAll(".mussel-point-markers path").Sum(static x => Marks(x.GetAttribute("d")!)));
    }

    [Fact]
    public void WhetherEveryPointIsMarkedDoesNotDependOnTheirOrder()
    {
        for (var count = 30; count <= 60; count++)
        {
            var items = Dense(count);

            var sorted = RenderLine(items).FindAll(".mussel-point-markers path").Sum(static x => Marks(x.GetAttribute("d")!));
            var reversed = RenderLine([.. items.Reverse()]).FindAll(".mussel-point-markers path").Sum(static x => Marks(x.GetAttribute("d")!));

            Assert.Equal(sorted, reversed);
        }
    }

    [Fact]
    public void AMarkerSizeOfZeroDrawsNoMarkers()
    {
        var cut = RenderLine(Peak, static series => series.Add(static p => p.MarkerSize, 0d));

        Assert.Empty(cut.FindAll(".mussel-point-markers"));
    }

    [Fact]
    public void TheClipMakesRoomForTheMarkers()
    {
        var (x, y, width, height) = Clip(RenderLine(Peak));
        var (plainX, plainY, plainWidth, plainHeight) = Clip(RenderLine(Peak, static series => series.Add(static p => p.ShowMarkers, ChartVisibilityMode.Never)));

        Assert.Equal(plainX - 4, x, 3);
        Assert.Equal(plainY - 2, y, 3);
        Assert.Equal(plainWidth + 8, width, 3);
        Assert.Equal(plainHeight + 4, height, 3);
    }

    [Fact]
    public void DiamondsLeaveWithThePointsThatScrollOutOfTheWindow()
    {
        var items = Enumerable.Range(0, 10).Select(static x => new Sample(Start.AddSeconds(x), x % 3)).ToArray();

        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<DateTimeAxis>(static axis => axis.Add(static p => p.WindowSize, TimeSpan.FromSeconds(5)))
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, items)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.MarkerShape, ChartMarkerShape.Diamond)));

        Assert.Equal(["4", "5", "6", "7", "8", "9"], cut.FindAll(".mussel-point-markers path").Select(static x => x.GetAttribute("style")!.Split(' ')[0]["translate:".Length..^2]));
    }

    [Fact]
    public void AStackedAreaMarksTheTopOfEachPoint()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<AreaSeries<Sample>>(series => Area(series, static x => x.Value))
            .AddChildContent<AreaSeries<Sample>>(series => Area(series, static x => x.Other)));

        var groups = cut.FindAll(".mussel-point-markers");
        Assert.Equal(2, groups.Count);
        Assert.Equal("M0,1h5e-4M1,3h5e-4M2,2h5e-4", groups[1].QuerySelector("path")!.GetAttribute("d"));
    }

    [Fact]
    public void AHorizontalChartKeepsTheMarkersInThePlotGroup()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Orientation, ChartOrientation.Horizontal)
            .AddChildContent<LineSeries<Sample>>(series => series
                .Add(static p => p.Items, Peak)
                .Add(static p => p.X, static x => x.Time)
                .Add(static p => p.Y, static x => x.Value)
                .Add(static p => p.MarkerShape, ChartMarkerShape.Diamond)));

        Assert.Equal(3, cut.FindAll(".mussel-plot .mussel-point-markers path").Count);
        Assert.NotNull(cut.Find(".mussel-plot").GetAttribute("style"));
    }

    private static ComponentParameterCollectionBuilder<AreaSeries<Sample>> Area(ComponentParameterCollectionBuilder<AreaSeries<Sample>> series, Func<Sample, double> y) =>
        series
            .Add(static p => p.Items, Peak)
            .Add(static p => p.X, static x => x.Time)
            .Add(static p => p.Y, y)
            .Add(static p => p.StackGroup, "total");

    private static Sample[] Dense(int count) => [.. Enumerable.Range(0, count).Select(static x => new Sample(Start.AddSeconds(x), 1))];

    private static Sample[] Isolated()
    {
        var items = Dense(200);
        items[100] = items[100] with { Value = Double.NaN };
        items[102] = items[102] with { Value = Double.NaN };
        items[198] = items[198] with { Value = Double.NaN };
        return items;
    }

    private static int Marks(string path) => path.Split("h5e-4", StringSplitOptions.RemoveEmptyEntries).Length;

    private static (double X, double Y, double Width, double Height) Clip(IRenderedComponent<MusselChartView> cut)
    {
        var rect = cut.Find("clipPath rect");
        return (Number(rect, "x"), Number(rect, "y"), Number(rect, "width"), Number(rect, "height"));
    }

    private static double Number(AngleSharp.Dom.IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);

    private IRenderedComponent<MusselChartView> RenderLine(IReadOnlyList<Sample> items, Action<ComponentParameterCollectionBuilder<LineSeries<Sample>>>? configure = null) =>
        Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series =>
            {
                series
                    .Add(static p => p.Items, items)
                    .Add(static p => p.X, static x => x.Time)
                    .Add(static p => p.Y, static x => x.Value);
                configure?.Invoke(series);
            }));
}
