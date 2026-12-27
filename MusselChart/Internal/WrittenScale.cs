namespace MusselChart.Internal;

using System.Globalization;

internal sealed class WrittenScale
{
    private const double MaxPixels = 1000;

    private const double MinPixels = 0.001;

    private const double EstimatedMinPixels = 0.002;

    private const double MaxReach = 1.6e7;

    private double estimated = 1;

    public double Value { get; private set; } = 1;

    public string? Text { get; private set; }

    public void Estimate(double pixels, double reach)
    {
        var scale = Choose(estimated, pixels, reach, EstimatedMinPixels);
        if (!scale.Equals(estimated))
        {
            estimated = scale;
            Set(scale);
        }
    }

    public bool Fit(double pixels, double reach)
    {
        var scale = Choose(Value, pixels, reach, MinPixels);
        if (scale.Equals(Value))
        {
            return false;
        }

        Set(scale);
        return true;
    }

    public void Reset()
    {
        estimated = 1;
        Set(1);
    }

    private void Set(double scale)
    {
        Value = scale;
        Text = scale.Equals(1d) ? null : scale.ToString(CultureInfo.InvariantCulture);
    }

    private static double Choose(double current, double pixels, double reach, double minPixels)
    {
        var drawn = pixels / current;
        if (!(pixels > 0) || ((drawn <= MaxPixels) && (drawn >= minPixels) && (reach * current <= MaxReach)))
        {
            return current;
        }

        var least = Math.Ceiling(Math.Log10(pixels / MaxPixels));
        var most = Math.Floor(Math.Log10(Math.Min(pixels / minPixels, MaxReach / reach)));
        return Math.Pow(10, Math.Max(least, Math.Min(most, 0)));
    }
}
