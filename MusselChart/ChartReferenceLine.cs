namespace MusselChart;

public sealed record ChartReferenceLine : ChartAnnotation
{
    public double Value { get; init; } = Double.NaN;

    public DateTime? Time { get; init; }

    public IReadOnlyList<double>? DashPattern { get; init; }
}
