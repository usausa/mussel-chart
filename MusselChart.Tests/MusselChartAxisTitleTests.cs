namespace MusselChart;

using AngleSharp.Dom;

using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

public sealed class MusselChartAxisTitleTests : BunitContext
{
    private static readonly DateTime Start = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private static readonly Sample[] Items = [new(Start, 0, 1), new(Start.AddSeconds(1), 100, 3)];

    public MusselChartAxisTitleTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Fact]
    public void TheValueTitleTakesARowAboveThePlotAndTheTimeTitleALineBelowTheLabels()
    {
        var plain = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, static x => x.Value, ChartAxisTarget.Primary, null)));
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<DateTimeAxis>(static axis => axis.Add(static p => p.Title, "Time"))
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.Title, "Value"))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, static x => x.Value, ChartAxisTarget.Primary, null)));

        Assert.Empty(plain.FindAll(".mussel-axis-title"));
        Assert.Equal(("8", "234"), (plain.Find(".mussel-cross").GetAttribute("y1"), plain.Find(".mussel-axis text[text-anchor='middle']").GetAttribute("y")));
        var titles = cut.FindAll(".mussel-axis-title");
        Assert.Equal(["Value", "Time"], titles.Select(static x => x.TextContent.Trim()));
        Assert.Equal(("8", "10.6", "start", null), Text(titles[0]));
        Assert.Equal(("229.4", "start"), (Text(titles[1]).Y, Text(titles[1]).Anchor));
        Assert.Empty(cut.FindAll(".mussel-axis-title circle"));
        Assert.Equal("25.2", cut.Find(".mussel-cross").GetAttribute("y1"));
        Assert.Equal("216.8", cut.Find(".mussel-axis text[text-anchor='middle']").GetAttribute("y"));
    }

    [Fact]
    public void TheTitlesOfTwoValueAxesCarryTheDotsOfTheirSeries()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<DateTimeAxis>(static axis => axis.Add(static p => p.Title, "Time"))
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.Title, "Left"))
            .AddChildContent<SecondaryNumericAxis>(static axis => axis.Add(static p => p.Title, "Right"))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, static x => x.Value, ChartAxisTarget.Primary, "#111111"))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, static x => x.Other, ChartAxisTarget.Secondary, "#222222")));

        var titles = cut.FindAll(".mussel-axis-title");
        Assert.Equal(["Left", "Right", "Time"], titles.Select(static x => x.TextContent.Trim()));
        Assert.Empty(titles[2].QuerySelectorAll("circle"));
        Assert.Equal(("20", "10.6", "start", null), Text(titles[0]));
        Assert.Equal(("12", "10.6", "#111111"), Marker(titles[0]));
        Assert.Equal(("620", "10.6", "end", null), Text(titles[1]));
        Assert.Equal(("628", "10.6", "#222222"), Marker(titles[1]));
    }

    [Fact]
    public void RotatedTitlesTurnOutsideTheLabelsWithTheirDotsAtTheBottom()
    {
        var plain = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<LineSeries<Sample>>(series => Line(series, static x => x.Value, ChartAxisTarget.Primary, "#111111"))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, static x => x.Other, ChartAxisTarget.Secondary, "#222222")));
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.Title, "Left").Add(static p => p.TitleOrientation, ChartOrientation.Vertical))
            .AddChildContent<SecondaryNumericAxis>(static axis => axis.Add(static p => p.Title, "Right").Add(static p => p.TitleOrientation, ChartOrientation.Vertical))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, static x => x.Value, ChartAxisTarget.Primary, "#111111"))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, static x => x.Other, ChartAxisTarget.Secondary, "#222222")));

        var titles = cut.FindAll(".mussel-axis-title");
        Assert.Equal("8", cut.Find(".mussel-cross").GetAttribute("y1"));
        Assert.Equal(["translate(14.6 114) rotate(-90)", "translate(625.4 114) rotate(90)"], titles.Select(static x => x.GetAttribute("transform")));
        Assert.True(Number(Marker(titles[0]).X) < Number(Text(titles[0]).X));
        Assert.True(Number(Marker(titles[1]).X) > Number(Text(titles[1]).X));
        Assert.All(titles, static x => Assert.Equal("0", Text(x).Y));
        var across = cut.Find(".mussel-cross-across");
        var before = plain.Find(".mussel-cross-across");
        Assert.Equal(17.2, Number(across.GetAttribute("x1")) - Number(before.GetAttribute("x1")), 0.05);
        Assert.Equal(17.2, Number(before.GetAttribute("x2")) - Number(across.GetAttribute("x2")), 0.05);
    }

    [Fact]
    public void AHorizontalChartPutsThePositionTitleOnTheRowAndTheValueTitleBelow()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .Add(static p => p.Orientation, ChartOrientation.Horizontal)
            .AddChildContent<DateTimeAxis>(static axis => axis.Add(static p => p.Title, "Time"))
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.Title, "Value"))
            .AddChildContent<SecondaryNumericAxis>(static axis => axis.Add(static p => p.Title, "Other"))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, static x => x.Value, ChartAxisTarget.Primary, "#111111"))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, static x => x.Other, ChartAxisTarget.Secondary, "#222222")));

        var titles = cut.FindAll(".mussel-axis-title");
        Assert.Equal(["Time", "Value", "Other"], titles.Select(static x => x.TextContent.Trim()));
        Assert.Equal(("8", "10.6", "start", null), Text(titles[0]));
        Assert.Empty(titles[0].QuerySelectorAll("circle"));
        Assert.Equal(("229.4", "#111111"), (Text(titles[1]).Y, Marker(titles[1]).Fill));
        Assert.Equal(("27.8", "#222222"), (Text(titles[2]).Y, Marker(titles[2]).Fill));
        Assert.Equal("54.4", cut.Find(".mussel-cross").GetAttribute("y1"));
    }

    [Fact]
    public void ATitleIsLeftOutWhileItsAxisIsNotDrawn()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<NumericAxis>(static axis => axis.Add(static p => p.Title, "Left"))
            .AddChildContent<SecondaryNumericAxis>(static axis => axis.Add(static p => p.Title, "Right"))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, static x => x.Value, ChartAxisTarget.Primary, null).Add(static p => p.IsVisible, false))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, static x => x.Other, ChartAxisTarget.Secondary, null)));

        Assert.Equal(["Right"], cut.FindAll(".mussel-axis-title").Select(static x => x.TextContent.Trim()));
    }

    [Fact]
    public void TitlesFollowTheAxisAndLeaveWithIt()
    {
        var cut = Render<MusselChartView>(parameters => parameters
            .Add(static p => p.TimeZone, TimeZoneInfo.Utc)
            .AddChildContent<TitledAxis>(static axis => axis.Add(static p => p.Title, "Before"))
            .AddChildContent<LineSeries<Sample>>(series => Line(series, static x => x.Value, ChartAxisTarget.Primary, null)));
        var axis = cut.FindComponent<TitledAxis>();

        axis.Render(static parameters => parameters.Add(static p => p.Title, "After"));
        Assert.Equal(("After", null), (cut.Find(".mussel-axis-title").TextContent.Trim(), cut.Find(".mussel-axis-title").GetAttribute("transform")));

        axis.Render(static parameters => parameters.Add(static p => p.Orientation, ChartOrientation.Vertical));
        Assert.EndsWith("rotate(-90)", cut.Find(".mussel-axis-title").GetAttribute("transform"), StringComparison.Ordinal);

        axis.Render(static parameters => parameters.Add(static p => p.Visible, false));
        Assert.Empty(cut.FindAll(".mussel-axis-title"));
    }

    private static ComponentParameterCollectionBuilder<LineSeries<Sample>> Line(ComponentParameterCollectionBuilder<LineSeries<Sample>> series, Func<Sample, double> y, ChartAxisTarget axis, string? color) =>
        series
            .Add(static p => p.Items, Items)
            .Add(static p => p.X, static x => x.Time)
            .Add(static p => p.Y, y)
            .Add(static p => p.YAxis, axis)
            .Add(static p => p.Color, color)
            .Add(static p => p.Title, axis.ToString());

    private static (string? X, string? Y, string? Anchor, string? Transform) Text(IElement title)
    {
        var text = title.QuerySelector("text")!;
        return (text.GetAttribute("x"), text.GetAttribute("y"), text.GetAttribute("text-anchor"), title.GetAttribute("transform"));
    }

    private static (string? X, string? Y, string? Fill) Marker(IElement title)
    {
        var circle = Assert.Single(title.QuerySelectorAll("circle"));
        return (circle.GetAttribute("cx"), circle.GetAttribute("cy"), circle.GetAttribute("fill"));
    }

    private static double Number(string? value) => Double.Parse(value!, CultureInfo.InvariantCulture);

    public sealed class TitledAxis : ComponentBase
    {
        [Parameter]
        public string? Title { get; set; }

        [Parameter]
        public ChartOrientation Orientation { get; set; } = ChartOrientation.Horizontal;

        [Parameter]
        public bool Visible { get; set; } = true;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<NumericAxis>(0);
            builder.AddAttribute(1, nameof(NumericAxis.Title), Title);
            builder.AddAttribute(2, nameof(NumericAxis.TitleOrientation), Orientation);
            builder.AddAttribute(3, nameof(NumericAxis.IsVisible), (bool?)Visible);
            builder.CloseComponent();
        }
    }
}
