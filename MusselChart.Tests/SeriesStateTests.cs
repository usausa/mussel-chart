namespace MusselChart;

using MusselChart.Internal;

public sealed class SeriesStateTests
{
    [Fact]
    public void TheGapCountFollowsThePointsThatComeAndGo()
    {
        using var series = new LineSeries<Sample>();
        var state = Create(series, 1, Double.NaN, 2, Double.NaN, 3);

        var added = state.NonFinite;
        state.Trim(2);
        var trimmed = state.NonFinite;
        state.Retract(3);
        var retracted = state.NonFinite;
        Add(state, 5, Double.NaN);
        var readded = state.NonFinite;
        state.Clear();

        Assert.Equal([2, 1, 0, 1, 0], [added, trimmed, retracted, readded, state.NonFinite]);
    }

    [Fact]
    public void TheValueRangeIsKeptUntilThePointsTheWindowOrTheScaleChange()
    {
        using var series = new LineSeries<Sample>();
        var state = Create(series, 1, 4, 2);

        var first = state.MeasureValueRange(0, 2, false, false);
        state.Points[1] = state.Points[1] with { Top = 9 };
        var kept = state.MeasureValueRange(0, 2, false, false);
        Add(state, 3);
        var added = state.MeasureValueRange(0, 2, false, false);
        state.Points[1] = state.Points[1] with { Top = 8 };
        var narrower = state.MeasureValueRange(0, 1, false, false);
        var logged = state.MeasureValueRange(0, 1, true, false);
        var bottomed = state.MeasureValueRange(0, 1, false, true);

        Assert.Equal((1d, 4d), first);
        Assert.Equal((1d, 4d), kept);
        Assert.Equal((1d, 9d), added);
        Assert.Equal((1d, 8d), narrower);
        Assert.Equal((0d, Math.Log10(8)), logged);
        Assert.Equal((0d, 8d), bottomed);
    }

    [Fact]
    public void TheStatisticsAreKeptUntilThePointsOrTheWindowChange()
    {
        using var series = new LineSeries<Sample>();
        var state = Create(series, 3, Double.NaN, 1, 5);

        var first = state.MeasureStatistics(0, 3);
        state.Points[0] = state.Points[0] with { Value = 7 };
        var kept = state.MeasureStatistics(0, 3);
        Add(state, 2);
        var added = state.MeasureStatistics(0, 3);
        state.Points[0] = state.Points[0] with { Value = 6 };
        var narrower = state.MeasureStatistics(0, 2);

        Assert.Equal(new SeriesStatistics(3, 3, 5, 9, 1, 5, 5, 3, 1, 2, 0, 2), first);
        Assert.Equal(first, kept);
        Assert.Equal(new SeriesStatistics(3, 7, 5, 13, 1, 7, 7, 0, 1, 2, 0, 2), added);
        Assert.Equal(new SeriesStatistics(2, 6, 1, 7, 1, 6, 6, 0, 1, 2, 0, 2), narrower);
    }

    private static SeriesState Create(ChartSeries series, params double[] values)
    {
        var state = new SeriesState(series);
        Add(state, values);
        return state;
    }

    private static void Add(SeriesState state, params double[] values)
    {
        foreach (var value in values)
        {
            var sequence = state.Points.Count > 0 ? state.Points[^1].Sequence + 1 : 0;
            state.AddPoint(new SeriesPoint(sequence, 0, sequence, value, value, value - 1));
        }
    }
}
