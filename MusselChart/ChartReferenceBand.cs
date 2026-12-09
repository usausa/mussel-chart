namespace MusselChart;

public sealed record ChartReferenceBand : ChartAnnotation
{
    public double Start { get; init; } = Double.NaN;

    public double End { get; init; } = Double.NaN;

    public DateTime? StartTime { get; init; }

    public DateTime? EndTime { get; init; }
}
