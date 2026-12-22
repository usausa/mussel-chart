namespace MusselChart;

using Microsoft.AspNetCore.Components;

public sealed partial class MusselChartView
{
    private const double MinZoomRatio = 1e-10;

    private ValueZoomKey givenValueRange;

    private string? zoomText;

    [Parameter]
    public bool ValueZoomEnabled { get; set; }

    private bool IsValueZoomed => (primary.Zoom is not null) || (secondary.Zoom is not null);

    internal override Task OnValueZoomAsync(double start, double end)
    {
        if (zoomText is null)
        {
            return Task.CompletedTask;
        }

        var horizontal = Orientation == ChartOrientation.Horizontal;
        var origin = horizontal ? plotBox.Left : plotBox.Bottom;
        var length = (horizontal ? plotBox.Right : plotBox.Top) - origin;
        var from = Math.Clamp((start - origin) / length, 0, 1);
        var to = Math.Clamp((end - origin) / length, 0, 1);
        var (low, high) = (Math.Min(from, to), Math.Max(from, to));
        var primaryZoom = primary.Shown ? CreateZoom(primary, low, high) : primary.Zoom;
        var secondaryZoom = secondary.Shown ? CreateZoom(secondary, low, high) : secondary.Zoom;
        if ((primary.Shown && (primaryZoom is null)) || (secondary.Shown && (secondaryZoom is null)))
        {
            return Task.CompletedTask;
        }

        SetValueZoom(primaryZoom, secondaryZoom);
        StateHasChanged();
        return Task.CompletedTask;
    }

    private static (double Minimum, double Maximum)? CreateZoom(ValueAxisState axis, double from, double to)
    {
        var scale = axis.Scale;
        var low = (scale.Minimum * (1 - from)) + (scale.Maximum * from);
        var high = (scale.Minimum * (1 - to)) + (scale.Maximum * to);
        var magnitude = Math.Max(Math.Max(Math.Abs(low), Math.Abs(high)), axis.Log ? 1 : 0);
        return high - low > magnitude * MinZoomRatio ? (low, high) : null;
    }

    internal override Task OnDoubleTapAsync()
    {
        if (IsValueZoomed)
        {
            SetValueZoom(null, null);
            StateHasChanged();
            return Task.CompletedTask;
        }

        return RangeSelectable ? ReportWidenedRangeAsync(TimeRangeSelected, ToTicks(drawnPosition.Start), ToTicks(drawnPosition.End)) : Task.CompletedTask;
    }

    private void SetValueZoom((double Minimum, double Maximum)? primaryZoom, (double Minimum, double Maximum)? secondaryZoom)
    {
        primary.Zoom = primaryZoom;
        secondary.Zoom = secondaryZoom;
    }

    private void TrackValueZoom(bool hasData)
    {
        var range = new ValueZoomKey(KeyOf(primary), KeyOf(secondary), stackMode);
        if (!ValueZoomEnabled || !range.Equals(givenValueRange))
        {
            SetValueZoom(null, null);
        }

        givenValueRange = range;
        zoomText = !ValueZoomEnabled ? null : IsValueZoomed ? "in" : hasData ? string.Empty : null;
    }

    private static ValueRangeKey KeyOf(ValueAxisState axis)
    {
        var settings = axis.Axis;
        return new ValueRangeKey(settings?.Minimum, settings?.Maximum, settings?.SoftMinimum, settings?.SoftMaximum, settings?.IncludeZero, settings?.NiceRange ?? true, axis.Log);
    }

    private readonly record struct ValueZoomKey(ValueRangeKey Primary, ValueRangeKey Secondary, ChartStackMode StackMode);

    private readonly record struct ValueRangeKey(double? Minimum, double? Maximum, double? SoftMinimum, double? SoftMaximum, bool? IncludeZero, bool NiceRange, bool Log);
}
