namespace MusselChart.Internal;

internal static class MonotoneCurve
{
    private static readonly (double Place, double Weight)[] LengthSteps =
    [
        (0.0011670169361212741, 0.005909979436670754),
        (0.028906709261184646, 0.06093060055804422),
        (0.14213664457537428, 0.1702993433466529),
        (0.3639670826341529, 0.2628600766586317),
        (0.636032917365847, 0.26286007665863176),
        (0.8578633554246257, 0.1702993433466529),
        (0.9710932907388153, 0.06093060055804422),
        (0.9988329830638788, 0.005909979436670754)
    ];

    public static double Tangent(double x, double y, double previousX, double previousY, double nextX, double nextY)
    {
        var before = previousX < x ? (y - previousY) / (x - previousX) : Double.NaN;
        var after = nextX > x ? (nextY - y) / (nextX - x) : Double.NaN;
        if (Double.IsNaN(before))
        {
            return Double.IsNaN(after) ? 0 : after;
        }

        if (Double.IsNaN(after))
        {
            return before;
        }

        if ((Math.Sign(before) * Math.Sign(after)) <= 0)
        {
            return 0;
        }

        var h0 = x - previousX;
        var h1 = nextX - x;
        var tangent = 3 * (h0 + h1) / ((((2 * h1) + h0) / before) + ((h1 + (2 * h0)) / after));
        return Double.IsFinite(tangent) ? tangent : 0;
    }

    public static (double X1, double Y1, double X2, double Y2) Controls(double x0, double y0, double m0, double x1, double y1, double m1)
    {
        var third = (x1 - x0) / 3;
        return (x0 + third, y0 + (m0 * third), x1 - third, y1 - (m1 * third));
    }

    public static double Length(double dx, double dy, double m0, double m1)
    {
        var start = m0 * dx / 3;
        var end = m1 * dx / 3;
        var middle = dy - start - end;
        var length = 0d;
        foreach (var (t, weight) in LengthSteps)
        {
            var u = 1 - t;
            var slope = 3 * ((u * u * start) + (2 * u * t * middle) + (t * t * end));
            length += weight * Math.Sqrt((dx * dx) + (slope * slope));
        }

        return length;
    }
}
