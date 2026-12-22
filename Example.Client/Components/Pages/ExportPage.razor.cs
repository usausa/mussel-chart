namespace Example.Client.Components.Pages;

using Microsoft.AspNetCore.Components;

public sealed partial class ExportPage
{
    private static readonly DateTime Origin = new(2026, 7, 1, 0, 0, 0, DateTimeKind.Unspecified);

    private static readonly DateTime Closing = Origin.AddHours(18);

    private static readonly ChartThreshold[] TemperatureThresholds =
    [
        new() { Level = ChartThresholdLevel.Good },
        new() { Value = 28, Level = ChartThresholdLevel.Warning },
        new() { Value = 32, Level = ChartThresholdLevel.Critical }
    ];

    private static readonly ChartThreshold[] LoadThresholds =
    [
        new() { Level = ChartThresholdLevel.Good },
        new() { Value = 60, Level = ChartThresholdLevel.Warning },
        new() { Value = 85, Level = ChartThresholdLevel.Critical }
    ];

    private static readonly ChartValueMapping[] Mappings =
    [
        new() { Value = "Running", Text = "Running", Level = ChartThresholdLevel.Good },
        new() { Value = "Degraded", Text = "Degraded", Level = ChartThresholdLevel.Warning },
        new() { Value = "Stopped", Text = "Stopped", Level = ChartThresholdLevel.Critical }
    ];

    private static readonly WeatherPoint[] Weather = [.. Enumerable.Range(0, 25).Select(static i => new WeatherPoint(Origin.AddHours(i), 26 + (5 * Math.Sin((i - 8) * Math.PI / 12)), 25 + (4 * Math.Sin((i - 10) * Math.PI / 12))))];

    private static readonly ChartEntry[] Expenses =
    [
        new("Housing", 82000),
        new("Food", 52000),
        new("Leisure", 21000),
        new("Utilities", 18000),
        new("Telecom", 9000)
    ];

    private static readonly ChartEntry[] Cpu =
    [
        new("CPU", 72)
    ];

    private static readonly SkillScore[] ProductA =
    [
        new("Speed", 80),
        new("Quality", 65),
        new("Price", 90),
        new("Support", 55),
        new("Design", 70)
    ];

    private static readonly SkillScore[] ProductB =
    [
        new("Speed", 60),
        new("Quality", 85),
        new("Price", 50),
        new("Support", 75),
        new("Design", 80)
    ];

    private static readonly ServerLoad[] Loads = CreateLoads();

    private static readonly ServerState[] States =
    [
        new("web-01", Origin.AddHours(8), "Running"),
        new("web-01", Origin.AddHours(11), "Degraded"),
        new("web-01", Origin.AddHours(12), "Running"),
        new("web-02", Origin.AddHours(8), "Running"),
        new("web-02", Origin.AddHours(14), "Stopped"),
        new("web-02", Origin.AddHours(15), "Running"),
        new("db-01", Origin.AddHours(8), "Degraded"),
        new("db-01", Origin.AddHours(9), "Running")
    ];

    private static readonly double[] Trend = [12, 14, 13, 17, 21, 19, 24, 22, 27, 25, 29, 31, 28, 33, 30, 34];

    private static readonly ChartEntry[] Disks =
    [
        new("C: System", 57, null, 100),
        new("D: Data", 23, null, 100),
        new("E: Work", 76, null, 100),
        new("F: Backup", 91, null, 100)
    ];

    private static readonly ChartEntry[] Servers = [.. Enumerable.Range(1, 40).Select(static i => new ChartEntry($"web-{i:00}", Math.Round(45 + (35 * Math.Sin(i * 1.7)))))];

    private bool legend = true;

    private MusselChartView chart = default!;

    private MusselPieChartView pie = default!;

    private MusselRadialBarView radial = default!;

    private MusselRadarChartView radar = default!;

    private MusselHeatmapView<ServerLoad> heatmap = default!;

    private MusselStateTimelineView<ServerState> timeline = default!;

    private MusselStatView stat = default!;

    private MusselBarGaugeView gauge = default!;

    private MusselSparklineView sparkline = default!;

    private MusselChartView bars = default!;

    [SupplyParameterFromQuery(Name = "scale")]
    public double? Scale { get; set; }

    [SupplyParameterFromQuery(Name = "background")]
    public string? Background { get; set; }

    private double ImageScale => Scale ?? 2;

    private ChartExportBackground BackgroundMode => Background == "transparent" ? ChartExportBackground.Transparent : ChartExportBackground.Theme;

    private static ServerLoad[] CreateLoads()
    {
        var servers = new[] { "web-01", "web-02", "db-01", "batch" };
        return (from server in Enumerable.Range(0, servers.Length)
                from hour in Enumerable.Range(0, 12)
                select new ServerLoad(servers[server], $"{hour * 2:00}:00", 50 + (45 * Math.Sin((hour * 0.7) + (server * 1.3))))).ToArray();
    }

    private sealed record WeatherPoint(DateTime Time, double Tokyo, double Osaka);

    private sealed record SkillScore(string Name, double Score);

    private sealed record ServerLoad(string Server, string Hour, double Load);

    private sealed record ServerState(string Server, DateTime Start, string State);
}
