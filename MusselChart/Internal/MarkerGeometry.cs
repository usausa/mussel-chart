namespace MusselChart.Internal;

internal static class MarkerGeometry
{
    public static double Extent(double radius, ChartMarkerShape shape) => shape == ChartMarkerShape.Diamond ? radius * Math.Sqrt(2) : radius;

    public static string? Path(double x, double y, double radius, ChartMarkerShape shape)
    {
        if (shape == ChartMarkerShape.Circle)
        {
            return null;
        }

        var extent = Extent(radius, shape);
        var builder = ChartStringBuilder.Rent();
        if (shape == ChartMarkerShape.Diamond)
        {
            builder.Append('M').AppendNumber(x).Append(' ').AppendNumber(y - extent);
            builder.Append('L').AppendNumber(x + extent).Append(' ').AppendNumber(y);
            builder.Append('L').AppendNumber(x).Append(' ').AppendNumber(y + extent);
            builder.Append('L').AppendNumber(x - extent).Append(' ').AppendNumber(y);
        }
        else
        {
            builder.Append('M').AppendNumber(x - extent).Append(' ').AppendNumber(y - extent);
            builder.Append('H').AppendNumber(x + extent);
            builder.Append('V').AppendNumber(y + extent);
            builder.Append('H').AppendNumber(x - extent);
        }

        builder.Append('Z');
        return ChartStringBuilder.ToStringAndReturn(builder);
    }
}
