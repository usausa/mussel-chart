namespace Example.Client.Components.Pages;

using System.Globalization;

using Example.Client.Models;

using Microsoft.AspNetCore.Components;

public sealed partial class MonitorPage : IDisposable
{
    private static readonly ChartThreshold[] DiskThresholds =
    [
        new() { Level = ChartThresholdLevel.Good },
        new() { Value = 70, Level = ChartThresholdLevel.Warning },
        new() { Value = 85, Level = ChartThresholdLevel.Critical }
    ];

    private bool wide = true;

    private ChartTimeRange? range;

    [Inject]
    private MonitorFeed Feed { get; set; } = default!;

    private TimeSpan? Window => range is not null ? null : wide ? TimeSpan.FromMinutes(3) : TimeSpan.FromSeconds(45);

    private string RangeText => range is { } value
        ? value.Start.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture) + " – " + value.End.ToLocalTime().ToString("HH:mm:ss", CultureInfo.InvariantCulture)
        : wide ? "3 min" : "45 s";

    protected override void OnInitialized()
    {
        Feed.Updated += OnUpdated;
    }

    public void Dispose()
    {
        Feed.Updated -= OnUpdated;
    }

    private void OnUpdated(object? sender, EventArgs e) => _ = InvokeAsync(StateHasChanged);

    private void ToggleWindow()
    {
        if (range is null)
        {
            wide = !wide;
        }
        else
        {
            range = null;
        }
    }

    private void FixRange(ChartTimeRange value) => range = value;
}
