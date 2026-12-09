namespace MusselChart;

public abstract record ChartAnnotation
{
    private protected ChartAnnotation()
    {
    }

    public ChartAnnotationAxis Axis { get; init; }

    public ChartAxisTarget YAxis { get; init; }

    public string? Label { get; init; }

    public string? Color { get; init; }
}
