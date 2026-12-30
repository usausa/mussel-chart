namespace Example.Client.Components.Pages;

public sealed partial class ChartsPage
{
    private static readonly ChartThreshold[] TemperatureThresholds =
    [
        new() { Level = ChartThresholdLevel.Good },
        new() { Value = 28, Level = ChartThresholdLevel.Warning, Label = "28 °C" },
        new() { Value = 32, Level = ChartThresholdLevel.Critical, Label = "32 °C" }
    ];

    private static readonly ChartThreshold[] HumidityThresholds =
    [
        new() { Value = 80, Level = ChartThresholdLevel.Warning, Label = "80%", YAxis = ChartAxisTarget.Secondary }
    ];

    private static readonly ChartThreshold[] UsageThresholds =
    [
        new() { Value = 60, Level = ChartThresholdLevel.Warning },
        new() { Value = 80, Level = ChartThresholdLevel.Critical }
    ];

    private static readonly ChartThreshold[] ProfitThresholds = [new() { Color = "#E02F44" }, new() { Value = 0, Color = "#56A64B" }];

    private static readonly WeatherPoint[] Weather = CreateWeather();

    private static readonly ValuePoint[] Setpoints =
    [
        new(new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Unspecified), 18),
        new(new DateTime(2026, 7, 1, 6, 0, 0, DateTimeKind.Unspecified), 22),
        new(new DateTime(2026, 7, 1, 9, 0, 0, DateTimeKind.Unspecified), 19),
        new(new DateTime(2026, 7, 1, 17, 0, 0, DateTimeKind.Unspecified), 22),
        new(new DateTime(2026, 7, 1, 23, 0, 0, DateTimeKind.Unspecified), 18),
        new(new DateTime(2026, 7, 2, 0, 0, 0, DateTimeKind.Unspecified), 18)
    ];

    private static readonly ValuePoint[] Room = CreateRoom();

    private static readonly ValuePoint[] Profits = CreateProfits();

    private static readonly SensorPoint[] Sensors = CreateSensors();

    private static readonly LatencyPoint[] Latency = CreateLatency();

    private static readonly UsagePoint[] Usages = CreateUsages();

    private static readonly SensorPoint[] Missing = CreateMissing();

    private static readonly TrafficPoint[] Traffic = CreateTraffic();

    private static readonly DemandPoint[] Demand = CreateDemand();

    private static readonly RangePoint[] Ranges = CreateRanges();

    private static readonly ValuePoint[] Empty = [];

    private static readonly ValuePoint[] Seconds = CreateSeconds();

    private ChartTimeRange? dayRange;

    private static WeatherPoint[] CreateWeather() =>
        Enumerable.Range(0, 48)
            .Select(static i => new WeatherPoint(
                new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Unspecified).AddHours(i),
                24 + (7 * Math.Sin((i - 9) * Math.PI / 12)) + ((i % 5) * 0.3),
                23 + (8 * Math.Sin((i - 8) * Math.PI / 12)) - ((i % 3) * 0.4),
                65 - (20 * Math.Sin((i - 9) * Math.PI / 12))))
            .ToArray();

    private static ValuePoint[] CreateRoom()
    {
        var room = new ValuePoint[49];
        var value = 18.5;
        for (var i = 0; i < room.Length; i++)
        {
            var time = Setpoints[0].Time.AddMinutes(i * 30);
            var target = Setpoints.Last(x => x.Time <= time).Value;
            value += ((target - value) * 0.35) + (((i % 3) - 1) * 0.1);
            room[i] = new ValuePoint(time, Math.Round(value, 2));
        }

        return room;
    }

    private static ValuePoint[] CreateProfits() =>
        Enumerable.Range(0, 14)
            .Select(static i => new ValuePoint(new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Unspecified).AddDays(i), Math.Round((Math.Sin(i * 0.9) * 120) + (i * 8) - 30)))
            .ToArray();

    private static SensorPoint[] CreateSensors() =>
        Enumerable.Range(0, 13)
            .Select(static i => new SensorPoint(
                new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Unspecified).AddHours(i * 2),
                Math.Round(62 + (16 * Math.Sin(i * 0.7)), 1),
                Math.Round(40 + (12 * Math.Cos(i * 0.55)), 1),
                Math.Round(18 + ((i % 4) * 5) + (3 * Math.Sin(i)), 1)))
            .ToArray();

    private static LatencyPoint[] CreateLatency() =>
        Enumerable.Range(0, 48)
            .Select(static i => new LatencyPoint(
                new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Unspecified).AddHours(i),
                i % 11 == 7 ? 0 : Math.Round(0.002 * Math.Pow(10, 1.4 * (0.5 + (0.5 * Math.Sin(i * 0.45)))), 5),
                Math.Round(0.05 * Math.Pow(10, 2.2 * (0.5 + (0.5 * Math.Sin((i * 0.3) + 1)))), 4)))
            .ToArray();

    private static UsagePoint[] CreateUsages() =>
        Enumerable.Range(0, 97)
            .Select(static i => new UsagePoint(
                new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Unspecified).AddMinutes(i * 15),
                Math.Round(52 + (30 * Math.Sin((i - 20) * Math.PI / 32)) + (((i * 7) % 11) - 5)),
                Math.Round(38 + (i * 0.28) + (((i * 5) % 7) * 0.5))))
            .ToArray();

    private static SensorPoint[] CreateMissing() =>
        Enumerable.Range(0, 25)
            .Select(static i => (Time: new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Unspecified).AddHours(i), Drop: i is 5 or 13 or 14 or 15 or 16))
            .Select(static (x, i) => new SensorPoint(
                x.Time,
                x.Drop ? Double.NaN : Math.Round(62 + (8 * Math.Sin(i * 0.5)), 1),
                x.Drop ? Double.NaN : Math.Round(40 + (6 * Math.Cos(i * 0.45)), 1),
                x.Drop ? Double.NaN : Math.Round(18 + (6 * Math.Sin(i * 0.6)), 1)))
            .ToArray();

    private static TrafficPoint[] CreateTraffic() =>
        Enumerable.Range(0, 14)
            .Select(static i => new TrafficPoint(
                new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Unspecified).AddDays(i),
                Math.Round(320 + (120 * Math.Sin(i * 0.8)) + (i * 6)),
                Math.Round(180 + (60 * Math.Sin((i * 0.8) + 0.6)) + (i * 3))))
            .ToArray();

    private static DemandPoint[] CreateDemand() =>
        Enumerable.Range(0, 24)
            .Select(static i => (Index: i, Value: Math.Round(420 + (110 * Math.Sin((i - 8) * Math.PI / 12)) + (((i * 5) % 4) * 6))))
            .Select(static x => new DemandPoint(
                new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Unspecified).AddHours(x.Index),
                x.Index <= 15 ? x.Value : Double.NaN,
                x.Index >= 15 ? x.Value : Double.NaN))
            .ToArray();

    private static RangePoint[] CreateRanges() =>
        Enumerable.Range(0, 31)
            .Select(static i => (Index: i, Mean: 25 + (3 * Math.Sin(i * 0.4))))
            .Select(static x => new RangePoint(
                new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Unspecified).AddDays(x.Index),
                Math.Round(x.Mean - 3.5 - (1.2 * Math.Cos(x.Index * 0.9)), 1),
                Math.Round(x.Mean + 4 + (1.5 * Math.Sin(x.Index * 0.7)), 1),
                Math.Round(x.Mean, 1)))
            .ToArray();

    private static ValuePoint[] CreateSeconds()
    {
        var start = new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Local).ToUniversalTime();
        var points = new ValuePoint[86_400];
        for (var i = 0; i < points.Length; i++)
        {
            var noise = Math.Sin(i * 12.9898) * 43758.5453;
            var spike = i % 6143 == 1777 ? 30 + (((i / 6143) % 3) * 10) : 0;
            var value = 40 + (25 * Math.Sin((i * 2 * Math.PI / points.Length) - (Math.PI / 2))) + ((noise - Math.Floor(noise)) * 8) - 4 + spike;
            points[i] = new ValuePoint(start.AddSeconds(i), Math.Round(value, 1));
        }

        return points;
    }

    private void ZoomDay(ChartTimeRange range) => dayRange = range;

    private void ResetDay() => dayRange = null;

    private sealed record WeatherPoint(DateTime Time, double Tokyo, double Osaka, double Humidity);

    private sealed record SensorPoint(DateTime Time, double First, double Second, double Third);

    private sealed record LatencyPoint(DateTime Time, double Median, double Tail);

    private sealed record UsagePoint(DateTime Time, double Cpu, double Memory);

    private sealed record TrafficPoint(DateTime Time, double Requests, double Visitors);

    private sealed record DemandPoint(DateTime Time, double Actual, double Forecast);

    private sealed record RangePoint(DateTime Time, double Low, double High, double Mean);

    private sealed record ValuePoint(DateTime Time, double Value);
}
