namespace Example.Client.Components.Pages;

public sealed partial class BarsPage
{
    private static readonly MonthlySales[] Sales =
    [
        new("Jan", 120, 80, 40, 190),
        new("Feb", 135, 92, 38, 200),
        new("Mar", 150, 88, 52, 220),
        new("Apr", 142, 110, 47, 240),
        new("May", 168, 124, 60, 260),
        new("Jun", 175, 131, 58, 280)
    ];

    private static readonly RankItem[] Ranking =
    [
        new("Shibuya", 8420),
        new("Shinjuku", 6150),
        new("Ikebukuro", 4980),
        new("Ueno", 3760),
        new("Akihabara", 2910),
        new("Yokohama Minato Mirai", 2240)
    ];

    private static readonly RankItem[] Countries =
    [
        new("United States", 42600),
        new("Japan", 38100),
        new("Germany", 27400),
        new("United Kingdom", 24100),
        new("France", 21800),
        new("India", 19500),
        new("Canada", 17200),
        new("Brazil", 15900),
        new("Australia", 13300),
        new("South Korea", 12700),
        new("Netherlands", 10400),
        new("Spain", 9800),
        new("Italy", 9100),
        new("Singapore", 7600),
        new("Sweden", 6900),
        new("Poland", 6200),
        new("Mexico", 5400),
        new("Switzerland", 4700),
        new("Norway", 3500),
        new("Finland", 2800)
    ];

    private static readonly MonthlyTemperature[] Temperatures =
    [
        new("Jan", 1.2, 9.8, 5.2),
        new("Feb", 2.1, 11.0, 6.1),
        new("Mar", 5.0, 14.2, 9.4),
        new("Apr", 10.3, 19.4, 14.3),
        new("May", 15.1, 23.6, 18.8),
        new("Jun", 19.0, 26.1, 21.9),
        new("Jul", 22.9, 29.9, 25.7),
        new("Aug", 24.2, 31.3, 26.9)
    ];

    private static readonly FlowPoint[] Flows = CreateFlows();

    private static readonly DailyOrders[] Orders = CreateOrders();

    private static readonly RankItem[] Stations =
    [
        new("Tokyo Station", 462),
        new("Shinagawa", 301),
        new("Shin-Yokohama", 261),
        new("Yokohama Minato Mirai", 198),
        new("Odawara", 97),
        new("Atami", 45),
        new("Nagoya", 420),
        new("Shin-Osaka", 390)
    ];

    private static readonly MonthlyMargin[] Margins =
    [
        new("Jan", 320, 6),
        new("Feb", 280, 14),
        new("Mar", 410, 23),
        new("Apr", 360, 18),
        new("May", 450, 8),
        new("Jun", 390, 26)
    ];

    private static readonly ChartThreshold[] MarginThresholds = [new() { Value = 10, Color = "#FF9830" }, new() { Value = 20, Color = "#56A64B" }];

    private static FlowPoint[] CreateFlows() =>
        Enumerable.Range(0, 12)
            .Select(static i => new FlowPoint(
                new DateTime(2026, 7, 1, 0, 0, 0, DateTimeKind.Unspecified).AddDays(i),
                Math.Round(60 + (30 * Math.Sin(i * 0.7))),
                Math.Round(25 + (10 * Math.Cos(i * 0.5))),
                -Math.Round(40 + (20 * Math.Sin((i * 0.6) + 1)))))
            .ToArray();

    private static DailyOrders[] CreateOrders() =>
        Enumerable.Range(0, 61)
            .Select(static i => new DailyOrders(
                new DateTime(2026, 5, 1, 0, 0, 0, DateTimeKind.Unspecified).AddDays(i).ToString("MMM d", CultureInfo.InvariantCulture),
                Math.Round(180 + (60 * Math.Sin(i * 0.9)) + (i * 1.5)),
                Math.Round(90 + (35 * Math.Cos(i * 0.7)) + (i * 2.1))))
            .ToArray();

    private sealed record MonthlySales(string Month, double Store, double Online, double Wholesale, double Target);

    private sealed record RankItem(string Name, double Value);

    private sealed record MonthlyTemperature(string Month, double Low, double High, double Mean);

    private sealed record FlowPoint(DateTime Time, double In, double Other, double Out);

    private sealed record DailyOrders(string Day, double Web, double App);

    private sealed record MonthlyMargin(string Month, double Amount, double Margin);
}
