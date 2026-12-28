namespace MusselChart;

using System.Reflection;
using System.Text.Json;

using AngleSharp.Dom;

using MusselChart.Internal;

internal sealed record TipText(string Title, IReadOnlyList<ChartTipRow> Rows)
{
    public IEnumerable<string?> Values => Rows.Select(static x => x.Value);

    public IEnumerable<string?> Names => Rows.Select(static x => x.Name);
}

internal static class ChartViewReader
{
    public static double ValueBase(this IRenderedComponent<MusselChartView> cut) => (double)Field(cut, "valueBase");

    public static double SecondaryValueBase(this IRenderedComponent<MusselChartView> cut) => (double)Field(cut, "secondaryValueBase");

    public static double ValueScale(this IRenderedComponent<MusselChartView> cut) => ((WrittenScale)Field(cut, "valueScale")).Value;

    public static double SecondaryValueScale(this IRenderedComponent<MusselChartView> cut) => ((WrittenScale)Field(cut, "secondaryValueScale")).Value;

    public static TipText? Tip(this IRenderedComponent<MusselChartView> cut, double x)
    {
        var svg = cut.Find("svg.mussel-chart-svg");
        var scale = svg.GetAttribute("data-position-scale");
        return Read(cut.Instance.CreateTooltip(svg.GetAttribute("data-base")!, scale, scale is null ? x : Math.Round(x * Double.Parse(scale, CultureInfo.InvariantCulture), 6)));
    }

    public static IEnumerable<string> TipTitles(this IRenderedComponent<MusselChartView> cut, params double[] xs) => xs.Select(x => cut.Tip(x)!.Title);

    public static IEnumerable<string?> TipValues(this IRenderedComponent<MusselChartView> cut, params double[] xs) => xs.SelectMany(x => cut.Tip(x)!.Values);

    public static TipText? PointTip(this IRenderedComponent<MusselChartView> cut, IElement marker)
    {
        var svg = cut.Find("svg.mussel-chart-svg");
        var series = cut.FindAll(".mussel-markers").ToList().FindIndex(x => x.Contains(marker));
        return Read(cut.Instance.CreatePointTooltip(svg.GetAttribute("data-base")!, svg.GetAttribute("data-position-scale"), series, Number(marker, "data-x"), Number(marker, "data-y")));
    }

    private static double Number(IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);

    private static object Field(IRenderedComponent<MusselChartView> cut, string name) =>
        typeof(MusselChartView).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(cut.Instance)!;

    public static TipText? Read(string? json)
    {
        if (json is null)
        {
            return null;
        }

        using var document = JsonDocument.Parse(json);
        var rows = document.RootElement.GetProperty("r").EnumerateArray().Select(static x => new ChartTipRow(x[0].GetString(), x[1].GetString(), x[2].GetString())).ToList();
        return new TipText(document.RootElement.GetProperty("t").GetString()!, rows);
    }
}
