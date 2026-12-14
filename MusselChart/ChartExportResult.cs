namespace MusselChart;

public sealed class ChartExportResult
{
    internal ChartExportResult(Stream? content, ChartExportError? error)
    {
        Content = content;
        Error = error;
    }

    public Stream? Content { get; }

    public ChartExportError? Error { get; }
}
