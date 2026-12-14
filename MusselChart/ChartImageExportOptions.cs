namespace MusselChart;

public sealed record ChartImageExportOptions
{
    internal const double DefaultScale = 1;

    internal const double DefaultQuality = 0.92;

    public bool IncludeLegend { get; init; } = true;

    public ChartExportBackground Background { get; init; } = ChartExportBackground.Theme;

    public ChartImageFormat Format { get; init; }

    public double Scale { get; init; } = DefaultScale;

    public double Quality { get; init; } = DefaultQuality;
}
