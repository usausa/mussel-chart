namespace MusselChart;

public sealed record ChartSvgExportOptions
{
    public bool IncludeLegend { get; init; } = true;

    public ChartExportBackground Background { get; init; } = ChartExportBackground.Theme;

    public bool EmbedFonts { get; init; }
}
