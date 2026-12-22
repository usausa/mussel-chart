namespace MusselChart;

using AngleSharp.Dom;

public sealed class MusselStatDeltaTests : BunitContext
{
    private static readonly double[] Trend = [1, 3, 2];

    [Theory]
    [InlineData(ChartStatLayoutMode.Vertical, ChartDeltaPlacement.Bottom)]
    [InlineData(ChartStatLayoutMode.Vertical, ChartDeltaPlacement.Auto)]
    [InlineData(ChartStatLayoutMode.Horizontal, ChartDeltaPlacement.Bottom)]
    [InlineData(ChartStatLayoutMode.Auto, ChartDeltaPlacement.Bottom)]
    public void TheDeltaGoesBelowTheValue(ChartStatLayoutMode layout, ChartDeltaPlacement placement)
    {
        var cut = RenderTile(parameters => parameters
            .Add(static p => p.LayoutMode, layout)
            .Add(static p => p.DeltaPlacement, placement)
            .Add(static p => p.TrendValues, Trend));

        Assert.Equal(["mussel-stat-header", "mussel-stat-rest"], Classes(cut.Find(".mussel-stat-content")));
        Assert.Equal(["mussel-stat-title", "mussel-stat-value"], Classes(cut.Find(".mussel-stat-header")));
        Assert.Equal(["mussel-stat-below", "mussel-stat-trend"], Classes(cut.Find(".mussel-stat-rest")));
        Assert.Equal(["mussel-stat-delta mussel-stat-good", "mussel-stat-caption"], Classes(cut.Find(".mussel-stat-below")));
    }

    [Theory]
    [InlineData(ChartStatLayoutMode.Vertical, ChartDeltaPlacement.Right)]
    [InlineData(ChartStatLayoutMode.Horizontal, ChartDeltaPlacement.Right)]
    [InlineData(ChartStatLayoutMode.Horizontal, ChartDeltaPlacement.Auto)]
    [InlineData(ChartStatLayoutMode.Auto, ChartDeltaPlacement.Right)]
    public void TheDeltaGoesToTheRightOfTheValue(ChartStatLayoutMode layout, ChartDeltaPlacement placement)
    {
        var cut = RenderTile(parameters => parameters
            .Add(static p => p.LayoutMode, layout)
            .Add(static p => p.DeltaPlacement, placement)
            .Add(static p => p.TrendValues, Trend));

        Assert.Equal(["mussel-stat-header mussel-stat-beside", "mussel-stat-rest"], Classes(cut.Find(".mussel-stat-content")));
        Assert.Equal(["mussel-stat-title", "mussel-stat-row"], Classes(cut.Find(".mussel-stat-header")));
        Assert.Equal(["mussel-stat-value", "mussel-stat-delta mussel-stat-good", "mussel-stat-caption"], Classes(cut.Find(".mussel-stat-row")));
        Assert.Equal(["mussel-stat-trend"], Classes(cut.Find(".mussel-stat-rest")));
    }

    [Fact]
    public void ATileWithoutATitleHasOnlyTheRowOfTheValue()
    {
        var cut = Render<MusselStatView>(static parameters => parameters
            .Add(static p => p.Value, 110)
            .Add(static p => p.PreviousValue, 100)
            .Add(static p => p.DeltaPlacement, ChartDeltaPlacement.Right));

        Assert.Equal(["mussel-stat-row"], Classes(cut.Find(".mussel-stat-header")));
    }

    [Fact]
    public void AnAutoTileWithAnAutoPlacementLeavesTheChoiceToTheStyleSheet()
    {
        var cut = RenderTile(static parameters => parameters
            .Add(static p => p.LayoutMode, ChartStatLayoutMode.Auto)
            .Add(static p => p.DeltaPlacement, ChartDeltaPlacement.Auto));

        Assert.Equal(["mussel-stat-header mussel-stat-tall", "mussel-stat-header mussel-stat-beside mussel-stat-wide", "mussel-stat-rest"], Classes(cut.Find(".mussel-stat-content")));
        Assert.Equal(["mussel-stat-title", "mussel-stat-value"], Classes(cut.Find(".mussel-stat-tall")));
        Assert.Equal(["mussel-stat-title", "mussel-stat-row"], Classes(cut.Find(".mussel-stat-wide")));
        Assert.Equal(["mussel-stat-below mussel-stat-tall"], Classes(cut.Find(".mussel-stat-rest")));
    }

    [Theory]
    [InlineData(ChartDeltaPlacement.Bottom)]
    [InlineData(ChartDeltaPlacement.Right)]
    [InlineData(ChartDeltaPlacement.Auto)]
    public void ATileWithoutADeltaKeepsItsLayout(ChartDeltaPlacement placement)
    {
        var cut = Render<MusselStatView>(parameters => parameters
            .Add(static p => p.Title, "Requests")
            .Add(static p => p.Value, 100)
            .Add(static p => p.PreviousValue, 0)
            .Add(static p => p.DeltaCaption, "last month")
            .Add(static p => p.LayoutMode, ChartStatLayoutMode.Auto)
            .Add(static p => p.DeltaPlacement, placement));

        Assert.Equal(["mussel-stat-header"], Classes(cut.Find(".mussel-stat-content")));
        Assert.Equal(["mussel-stat-title", "mussel-stat-value"], Classes(cut.Find(".mussel-stat-header")));
        Assert.DoesNotContain("last month", cut.Markup, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(110, true, "+10.0%", "mussel-stat-delta mussel-stat-good", "M5 0L10 8H0Z")]
    [InlineData(110, false, "+10.0%", "mussel-stat-delta mussel-stat-bad", "M5 0L10 8H0Z")]
    [InlineData(90, true, "-10.0%", "mussel-stat-delta mussel-stat-bad", "M0 0H10L5 8Z")]
    [InlineData(100, true, "0.0%", "mussel-stat-delta", null)]
    public void TheArrowAndTheColorFollowTheChange(double value, bool increaseIsGood, string text, string classes, string? arrow)
    {
        var cut = Render<MusselStatView>(parameters => parameters
            .Add(static p => p.Value, value)
            .Add(static p => p.PreviousValue, 100)
            .Add(static p => p.IncreaseIsGood, increaseIsGood));

        var delta = cut.Find(".mussel-stat-delta");
        Assert.Equal(text, delta.TextContent.Trim());
        Assert.Equal(classes, delta.ClassName);
        Assert.Equal(arrow, cut.FindAll(".mussel-stat-arrow path").SingleOrDefault()?.GetAttribute("d"));
        Assert.Empty(cut.FindAll(".mussel-stat-caption"));
    }

    [Fact]
    public void TheDeltaIsWrittenWithItsModeItsFormatAndTheCulture()
    {
        var cut = Render<MusselStatView>(static parameters => parameters
            .Add(static p => p.Value, 1234.5)
            .Add(static p => p.PreviousValue, 1000)
            .Add(static p => p.DeltaMode, ChartDeltaMode.Absolute)
            .Add(static p => p.DeltaFormat, "+0.00;-0.00")
            .Add(static p => p.Culture, CultureInfo.GetCultureInfo("de-DE")));

        Assert.Equal("+234,50", cut.Find(".mussel-stat-delta").TextContent.Trim());

        cut.Render(static parameters => parameters.Add(static p => p.Delta, -2));

        Assert.Equal("-2,00", cut.Find(".mussel-stat-delta").TextContent.Trim());
    }

    [Fact]
    public void TheUnitTakesNoRoomWithoutText()
    {
        var cut = RenderTile(static parameters => parameters.Add(static p => p.Unit, string.Empty));

        Assert.Equal(["mussel-stat-number"], Classes(cut.Find(".mussel-stat-value")));
    }

    private static IEnumerable<string?> Classes(IElement element) => element.Children.Select(static x => x.ClassName ?? x.GetAttribute("class"));

    private IRenderedComponent<MusselStatView> RenderTile(Action<ComponentParameterCollectionBuilder<MusselStatView>> configure) =>
        Render<MusselStatView>(parameters =>
        {
            parameters
                .Add(static p => p.Title, "Requests")
                .Add(static p => p.Value, 12840)
                .Add(static p => p.PreviousValue, 11867)
                .Add(static p => p.DeltaCaption, "last month");
            configure(parameters);
        });
}
