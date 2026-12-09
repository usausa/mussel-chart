namespace MusselChart.Internal;

internal static class MonotoneCurve
{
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
}
