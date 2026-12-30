namespace MusselChart.Internal;

internal readonly record struct TimeTick(long Utc, long Local, bool StartsDay);
