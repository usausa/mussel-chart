namespace MusselChart.Internal;

internal static class ValueMap
{
    public static ChartValueMapping? Find(IReadOnlyList<ChartValueMapping>? mappings, double value)
    {
        if ((mappings is null) || !Double.IsFinite(value))
        {
            return null;
        }

        foreach (var mapping in mappings)
        {
            if (StateTimelineLayout.ReadState(mapping.Value).Number.Equals(value))
            {
                return mapping;
            }
        }

        return null;
    }

    public static string? ColorOf(ChartValueMapping? mapping)
    {
        if (mapping is null)
        {
            return null;
        }

        if (ChartColor.IsSafe(mapping.Color))
        {
            return mapping.Color;
        }

        return mapping.Level == ChartThresholdLevel.None ? null : ChartColor.Level(mapping.Level);
    }
}
