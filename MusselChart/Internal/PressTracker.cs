namespace MusselChart.Internal;

using Microsoft.AspNetCore.Components.Web;

internal sealed class PressTracker
{
    private const double TapSlop = 5;

    private (double X, double Y)? pressed;

    public void Press(PointerEventArgs e) => pressed = (e.ClientX, e.ClientY);

    public bool IsTap(MouseEventArgs e)
    {
        var start = pressed;
        pressed = null;
        return (start is not { } point) || (Double.Hypot(e.ClientX - point.X, e.ClientY - point.Y) < TapSlop);
    }
}
