namespace MusselChart.Internal;

using System.Globalization;

internal static class BrowserZone
{
    private const int MaxOffset = 14 * 60;

    public static TimeZoneInfo Find(string? id, int offsetMinutes)
    {
        if ((id is not null) && TimeZoneInfo.TryFindSystemTimeZoneById(id, out var found))
        {
            return found.HasSameRules(TimeZoneInfo.Local) ? TimeZoneInfo.Local : found;
        }

        if (Math.Abs((long)offsetMinutes) > MaxOffset)
        {
            return TimeZoneInfo.Local;
        }

        var name = String.Create(CultureInfo.InvariantCulture, $"UTC{offsetMinutes:+0;-0;+0}");
        return TimeZoneInfo.CreateCustomTimeZone(name, TimeSpan.FromMinutes(offsetMinutes), name, name);
    }
}
