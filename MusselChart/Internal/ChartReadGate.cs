namespace MusselChart.Internal;

internal sealed class ChartReadGate
{
    private object? source;

    private ChartSourceLog? log;

    private long version;

    private object? first;

    private object? second;

    private object? third;

    private object? fourth;

    private object? fifth;

    private bool read;

    public void Invalidate() => read = false;

    public bool Check(object? items, ChartSourceLog? sourceLog, object? a = null, object? b = null, object? c = null, object? d = null, object? e = null) =>
        Check(items, sourceLog, sourceLog?.Changes.Version ?? 0, a, b, c, d, e);

    public bool Check(object? items, ChartSourceLog? sourceLog, long seen, object? a = null, object? b = null, object? c = null, object? d = null, object? e = null)
    {
        var current = read
            && ReferenceEquals(items, source)
            && ReferenceEquals(sourceLog, log)
            && (seen == version)
            && Equals(a, first)
            && Equals(b, second)
            && Equals(c, third)
            && Equals(d, fourth)
            && Equals(e, fifth);
        source = items;
        log = sourceLog;
        version = seen;
        first = a;
        second = b;
        third = c;
        fourth = d;
        fifth = e;
        read = true;
        return !current;
    }
}
