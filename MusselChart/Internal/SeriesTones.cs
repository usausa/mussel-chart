namespace MusselChart.Internal;

using System.Runtime.InteropServices;

internal sealed class SeriesTones
{
    private readonly double[] values;

    private readonly double[] limits;

    private readonly string[] colors;

    public SeriesTones(double[] values, double[] limits, string[] colors)
    {
        this.values = values;
        this.limits = limits;
        this.colors = colors;
        var texts = new string[(limits.Length * 2) + 1];
        texts[0] = colors[0];
        for (var i = 0; i < limits.Length; i++)
        {
            texts[(i * 2) + 1] = ChartFormat.Position(limits[i]);
            texts[(i * 2) + 2] = colors[i + 1];
        }

        Text = ChartTip.CreateStrings(texts);
    }

    public string Text { get; }

    public int Count => colors.Length;

    public string ColorOf(double value) => colors[IndexOf(values, value)];

    public int IndexAt(double place) => IndexOf(limits, place);

    public string this[int index] => colors[index];

    public bool Matches(List<double> otherValues, List<double> otherLimits, List<string> otherColors) =>
        values.AsSpan().SequenceEqual(CollectionsMarshal.AsSpan(otherValues)) &&
        limits.AsSpan().SequenceEqual(CollectionsMarshal.AsSpan(otherLimits)) &&
        colors.AsSpan().SequenceEqual(CollectionsMarshal.AsSpan(otherColors));

    public void AddStops(double start, double end, List<ToneStop> stops)
    {
        stops.Clear();
        var color = colors[0];
        for (var i = 0; i < limits.Length; i++)
        {
            var next = colors[i + 1];
            if (limits[i] >= end)
            {
                break;
            }

            if (limits[i] > start)
            {
                var offset = ChartFormat.Position((limits[i] - start) / (end - start));
                stops.Add(new ToneStop(offset, color));
                stops.Add(new ToneStop(offset, next));
            }

            color = next;
        }

        if (stops.Count == 0)
        {
            stops.Add(new ToneStop("0", color));
        }
    }

    private static int IndexOf(double[] sorted, double value)
    {
        var index = sorted.Length;
        while ((index > 0) && !(value >= sorted[index - 1]))
        {
            index--;
        }

        return index;
    }
}

internal readonly record struct ToneStop(string Offset, string Color, string? Opacity = null);
