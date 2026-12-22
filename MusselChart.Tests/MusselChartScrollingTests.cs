namespace MusselChart;

using System.Text.RegularExpressions;

using AngleSharp.Dom;

using Microsoft.AspNetCore.Components.Rendering;

using MusselChart.Internal;

public sealed partial class MusselChartScrollingTests : BunitContext
{
    private const double Width = 420;

    private const double Height = 240;

    private const double ScrollBar = 12;

    public MusselChartScrollingTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [Theory]
    [MemberData(nameof(Views))]
    public async Task TheWholeDrawingIsTheOneOfAChartWithThatMuchRoom(string name, ChartOrientation orientation)
    {
        var model = new Model { Orientation = orientation };
        Settings[name](model);
        var draft = await RenderChart(model);
        model.CategoryWidth += (Math.Round(Hidden(draft)) - Hidden(draft)) / model.Count;

        var wide = await RenderChart(model);
        var hidden = Hidden(wide);
        model.CategoryWidth = null;
        var normal = orientation == ChartOrientation.Vertical
            ? await RenderChart(model, Width + hidden, Height - ScrollBar)
            : await RenderChart(model, Width, Height + hidden);

        Assert.True(hidden > 300);
        Assert.Empty(normal.FindAll(".mussel-scroll"));
        AssertSameShapes(Shapes(normal, 0, 0), orientation == ChartOrientation.Vertical ? Shapes(wide, hidden, 0) : Shapes(wide, 0, hidden));
    }

    [Theory]
    [InlineData(ChartOrientation.Vertical)]
    [InlineData(ChartOrientation.Horizontal)]
    public async Task CategoriesThatFitAreDrawnAsWithoutAWidth(ChartOrientation orientation)
    {
        var model = new Model { Orientation = orientation, CategoryWidth = null };
        var expected = Normalize((await RenderChart(model)).Markup);

        foreach (var width in new[] { 0, -36, 4, Double.NaN, Double.MaxValue, Double.PositiveInfinity, Double.NegativeInfinity })
        {
            model.CategoryWidth = width;

            Assert.Equal(expected, Normalize((await RenderChart(model)).Markup));
        }

        Assert.DoesNotContain("mussel-at-", expected, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(ChartOrientation.Vertical)]
    [InlineData(ChartOrientation.Horizontal)]
    public async Task CategoriesThatFitAgainEndTheScrolling(ChartOrientation orientation)
    {
        var model = new Model { Orientation = orientation, Count = 5, CategoryWidth = 20 };
        var expected = Normalize((await RenderChart(model)).Markup);
        model.Count = 40;
        var cut = await RenderChart(model);
        var scrolled = cut.FindAll(".mussel-scroll").Count;

        model.Count = 5;
        cut.Render(model.Apply);

        Assert.Equal(1, scrolled);
        Assert.Equal(expected, Normalize(cut.Markup));
    }

    [Fact]
    public async Task AChangedWidthIsDrawnAtOnce()
    {
        var cut = await RenderChart(new Model());

        cut.FindComponent<CategoryAxis>().Render(static parameters => parameters.Add(static p => p.CategoryWidth, 48));

        var (left, _, right, _) = Plot(cut);
        Assert.Equal(1920, right - left, 1);
    }

    [Fact]
    public async Task TheDrawingScrollsAsSoonAsTheCategoriesNeedMoreThanThePlot()
    {
        var model = new Model { CategoryWidth = null };
        var (left, _, right, _) = Plot(await RenderChart(model));

        model.CategoryWidth = (right - left - 1) / model.Count;
        var fitting = await RenderChart(model);
        model.CategoryWidth = (right - left + 1) / model.Count;
        var wide = await RenderChart(model);

        Assert.Empty(fitting.FindAll(".mussel-scroll"));
        Assert.Equal(1, Hidden(wide), 1);
    }

    [Theory]
    [InlineData(ChartOrientation.Vertical, ChartLabelPlacement.BetweenTicks)]
    [InlineData(ChartOrientation.Vertical, ChartLabelPlacement.OnTicks)]
    [InlineData(ChartOrientation.Horizontal, ChartLabelPlacement.BetweenTicks)]
    [InlineData(ChartOrientation.Horizontal, ChartLabelPlacement.OnTicks)]
    public async Task ThePlotIsAsLongAsAllCategoriesTogether(ChartOrientation orientation, ChartLabelPlacement placement)
    {
        var cut = await RenderChart(new Model { Orientation = orientation, LabelPlacement = placement });

        var (left, top, right, bottom) = Plot(cut);

        Assert.Equal(1440, orientation == ChartOrientation.Vertical ? right - left : bottom - top, 1);
    }

    [Fact]
    public async Task TheScrollBarLiesBetweenTheLabelsAndTheTitle()
    {
        var model = new Model { Title = "Product" };
        var wide = await RenderChart(model);
        model.CategoryWidth = null;
        var normal = await RenderChart(model);

        var label = Number(LabelsOf(wide)[0], "y");
        Assert.Equal(Number(LabelsOf(normal)[0], "y") - ScrollBar, label, 1);
        Assert.Equal(Plot(normal).Bottom - ScrollBar, Plot(wide).Bottom, 1);
        Assert.Equal(Number(normal.Find(".mussel-axis-title text"), "y"), Number(wide.Find(".mussel-axis-title text"), "y"));
        var title = Number(wide.Find(".mussel-axis-title text"), "y");
        var bar = Style(wide, "height");
        Assert.InRange(bar, label + ScrollBar, title - 6);
        Assert.Equal((0, Width), (Style(wide, "top"), Style(wide, "width")));
        var drawing = wide.Find(".mussel-scroll svg");
        Assert.Equal(bar - ScrollBar, Number(drawing, "height"), 1);
        Assert.Equal($"0 0 {drawing.GetAttribute("width")} {drawing.GetAttribute("height")}", drawing.GetAttribute("viewBox"));
    }

    [Fact]
    public async Task TheValueAxisFitsTheHeightLeftByTheScrollBar()
    {
        var model = new Model { Value = static x => x.Value / 50 };
        var wide = await RenderChart(model, Width, 194);
        model.CategoryWidth = null;
        var higher = await RenderChart(model, Width, 194);
        var normal = await RenderChart(model, Width, 194 - ScrollBar);

        Assert.NotEqual(ValueLabelsOf(higher), ValueLabelsOf(normal));
        Assert.Equal(ValueLabelsOf(normal), ValueLabelsOf(wide));
        Assert.Equal(Plot(normal).Left, View(wide).Left);
    }

    [Fact]
    public async Task TheScrollBarOfAHorizontalChartUsesItsRightMargin()
    {
        var model = new Model { Orientation = ChartOrientation.Horizontal, Title = "Product" };
        var wide = await RenderChart(model);
        model.CategoryWidth = null;
        var normal = await RenderChart(model);

        var (left, top, right, bottom) = View(wide);
        var drawing = wide.Find(".mussel-scroll svg");
        Assert.Equal(Plot(normal), (left, top, right, bottom));
        Assert.Equal(Width - ScrollBar, Number(drawing, "width"));
        Assert.Equal($"0 {Style(wide, "top")} {drawing.GetAttribute("width")} {drawing.GetAttribute("height")}", drawing.GetAttribute("viewBox"));
        Assert.True(right + ScrollBar <= Width - ScrollBar + 4);
        Assert.InRange(Style(wide, "top"), 0, top - 1);
        Assert.InRange(Style(wide, "top") + Style(wide, "height"), bottom + 1, Height);
    }

    [Fact]
    public async Task TheScrolledPartOfAHorizontalChartLiesOnWholePixels()
    {
        foreach (var height in new[] { 240, 240.25, 240.5, 240.75 })
        {
            var cut = await RenderChart(new Model { Orientation = ChartOrientation.Horizontal, Title = "Product", LabelPlacement = ChartLabelPlacement.OnTicks }, Width, height);

            Assert.Equal((0, 0), (Style(cut, "top") % 1, Style(cut, "height") % 1));
        }
    }

    [Fact]
    public async Task AxesTitlesAndTheirLabelsDoNotScroll()
    {
        var cut = await RenderChart(new Model { Title = "Product", ValueTitle = "Sales", Secondary = true, TickAlignment = ChartTickAlignment.Independent });

        Assert.Equal(["Item 1", "Item 4", "Item 7"], cut.FindAll(".mussel-scroll .mussel-axis text").Select(static x => x.TextContent).Take(3));
        Assert.Empty(cut.FindAll(".mussel-scroll .mussel-axis-title, .mussel-scroll .mussel-axis[data-axis]"));
        Assert.Equal(["Sales", "Product"], cut.FindAll(".mussel-fixed .mussel-axis-title text").Select(static x => x.TextContent).Where(static x => x.Length > 0).Order(StringComparer.Ordinal).Reverse());
        Assert.NotEmpty(cut.FindAll(".mussel-fixed .mussel-axis[data-axis].mussel-at-end text"));
        Assert.NotEmpty(cut.FindAll(".mussel-fixed .mussel-grid.mussel-at-end line"));
        Assert.DoesNotContain(cut.FindAll(".mussel-fixed .mussel-axis text"), static x => x.TextContent.StartsWith("Item", StringComparison.Ordinal));
        Assert.Empty(cut.FindAll(".mussel-fixed .mussel-plot, .mussel-fixed .mussel-cross, .mussel-fixed .mussel-hover, .mussel-fixed defs"));
    }

    [Fact]
    public async Task LabelsAtTheEndOfTheirLineStayAtTheEndOfTheView()
    {
        var cut = await RenderChart(new Model
        {
            Thresholds = [new ChartThreshold { Value = 60, Label = "High" }],
            Annotations = [new ChartReferenceLine { Value = 40, Label = "Target" }, new ChartReferenceBand { Start = 10, End = 20, Label = "Low" }]
        });

        var (left, _, right, _) = View(cut);
        var (plotLeft, _, plotRight, _) = Plot(cut);
        Assert.Equal((plotLeft, plotRight), (Number(cut.Find(".mussel-scroll .mussel-threshold"), "x1"), Number(cut.Find(".mussel-scroll .mussel-threshold"), "x2")));
        Assert.Equal(right, Number(cut.Find(".mussel-fixed .mussel-at-end .mussel-threshold-label"), "x"));
        Assert.Equal(["Target", "Low"], cut.FindAll(".mussel-fixed .mussel-annotation-label").Select(static x => x.TextContent));
        Assert.InRange(Number(cut.Find(".mussel-fixed .mussel-at-end .mussel-annotation-label"), "x"), right - 8, right);
        Assert.InRange(Number(cut.FindAll(".mussel-fixed .mussel-annotation-label")[1], "x"), left, left + 8);
        Assert.Empty(cut.FindAll(".mussel-scroll .mussel-threshold-label, .mussel-scroll .mussel-annotation-label"));
    }

    [Fact]
    public async Task ALongLabelOfABandIsCutAtTheView()
    {
        var model = new Model { Annotations = [new ChartReferenceBand { Start = 10, End = 40, Label = new string('n', 200) }] };
        var wide = await RenderChart(model);
        model.CategoryWidth = null;
        var normal = await RenderChart(model);

        var label = wide.Find(".mussel-annotation-label").TextContent;
        Assert.InRange(label.Length, 40, 80);
        Assert.Equal(normal.Find(".mussel-annotation-label").TextContent, label);
    }

    [Fact]
    public async Task AChartWithoutValuesSaysSoInTheMiddleOfTheView()
    {
        var cut = await RenderChart(new Model { Value = static _ => Double.NaN, EmptyText = "No data" });

        var text = Assert.Single(cut.FindAll(".mussel-empty text"));
        Assert.Equal("No data", text.TextContent);
        Assert.NotNull(text.Closest(".mussel-fixed .mussel-at-middle"));
        Assert.Equal(Width, Number(cut.Find(".mussel-fixed"), "width"));
    }

    [Theory]
    [InlineData(ChartInitialScrollPosition.Start, null)]
    [InlineData(ChartInitialScrollPosition.End, "end")]
    public async Task TheFirstPositionIsAskedForOnceTheWidthIsKnown(ChartInitialScrollPosition position, string? expected)
    {
        var cut = Render<MusselChartView>(new Model { InitialScrollPosition = position }.Apply);
        var before = cut.Find(".mussel-chart").GetAttribute("data-scroll");
        var classes = cut.Find(".mussel-wide").ClassName;

        await cut.InvokeAsync(() => cut.Instance.OnResize(Width));

        Assert.Null(before);
        Assert.Contains("mussel-unmeasured", classes, StringComparison.Ordinal);
        Assert.Equal("mussel-wide", cut.Find(".mussel-wide").ClassName);
        Assert.Equal(expected, cut.Find(".mussel-chart").GetAttribute("data-scroll"));
    }

    [Fact]
    public async Task TheFirstPositionIsAskedForWhenTheChartFirstScrolls()
    {
        var model = new Model { Count = 3, InitialScrollPosition = ChartInitialScrollPosition.End };
        var cut = await RenderChart(model);
        var fitting = cut.Find(".mussel-chart").GetAttribute("data-scroll");

        model.Count = 40;
        cut.Render(model.Apply);

        Assert.Null(fitting);
        Assert.Equal("end", cut.Find(".mussel-chart").GetAttribute("data-scroll"));
    }

    [Fact]
    public async Task TheFirstPositionWaitsUntilSomethingIsOutOfView()
    {
        var model = new Model { CategoryWidth = null, Value = static x => x.Value / 50, InitialScrollPosition = ChartInitialScrollPosition.End };
        var (left, _, right, _) = Plot(await RenderChart(model, Width, 194));
        model.CategoryWidth = (right - left + 1) / model.Count;
        var cut = await RenderChart(model, Width, 194);
        var hidden = Hidden(cut);
        var waiting = cut.Find(".mussel-chart").GetAttribute("data-scroll");

        model.CategoryWidth = 36;
        cut.Render(model.Apply);

        Assert.Equal((0, null), (hidden, waiting));
        Assert.Equal("end", cut.Find(".mussel-chart").GetAttribute("data-scroll"));
    }

    [Theory]
    [InlineData(ChartInitialScrollPosition.Start, null)]
    [InlineData(ChartInitialScrollPosition.End, "end")]
    public async Task ALaterChangeOfTheFirstPositionDoesNothing(ChartInitialScrollPosition position, string? expected)
    {
        var model = new Model { InitialScrollPosition = position };
        var cut = await RenderChart(model);

        model.InitialScrollPosition = position == ChartInitialScrollPosition.Start ? ChartInitialScrollPosition.End : ChartInitialScrollPosition.Start;
        cut.Render(model.Apply);
        model.Count = 60;
        cut.Render(model.Apply);

        Assert.Equal(expected, cut.Find(".mussel-chart").GetAttribute("data-scroll"));
    }

    [Fact]
    public async Task ATapIsReadInTheWholeDrawing()
    {
        var picked = new List<object?>();
        var model = new Model { Picked = picked.Add };
        var cut = await RenderChart(model);
        var (left, _, _, bottom) = Plot(cut);

        await cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnTapAsync(left + (36 * 30.5), bottom - 4));
        var bars = cut.FindAll(".mussel-bars rect.mussel-selected").Count;
        await cut.InvokeAsync(() => new ChartScriptBridge(cut.Instance).OnTapAsync(-1e6, -1e6));

        Assert.Equal(["Item 31", null], picked.Select(static x => (x as Item)?.Name));
        Assert.Equal(1, bars);
        Assert.Empty(cut.FindAll(".mussel-bars rect.mussel-selected"));
    }

    [Theory]
    [InlineData(ChartOrientation.Vertical, false)]
    [InlineData(ChartOrientation.Vertical, true)]
    [InlineData(ChartOrientation.Horizontal, false)]
    [InlineData(ChartOrientation.Horizontal, true)]
    public async Task ThePlotIsCutAsInANormalChart(ChartOrientation orientation, bool live)
    {
        var cut = await RenderChart(new Model { Orientation = orientation, Secondary = live, Live = live });

        var rect = cut.Find("clipPath rect");
        var (left, top, right, bottom) = (Number(rect, "x"), Number(rect, "y"), Number(rect, "x") + Number(rect, "width"), Number(rect, "y") + Number(rect, "height"));
        var (clipLeft, clipTop, clipRight, clipBottom) = Clip(cut)[0];
        var hidden = Hidden(cut);
        Assert.Equal(left, clipLeft, 1);
        Assert.Equal(orientation == ChartOrientation.Vertical ? 0 : top, clipTop, 1);
        Assert.Equal(right - (orientation == ChartOrientation.Vertical ? hidden : 0), clipRight, 0.11);
        Assert.Equal(bottom - (orientation == ChartOrientation.Horizontal ? hidden : 0), clipBottom, 0.11);
    }

    [Fact]
    public async Task TheLabelsAreCutWhereTheFirstAndTheLastOneEnd()
    {
        var vertical = await RenderChart(new Model { Title = "Product", LabelPlacement = ChartLabelPlacement.OnTicks });
        var horizontal = await RenderChart(new Model { Title = "Product", LabelPlacement = ChartLabelPlacement.OnTicks, Orientation = ChartOrientation.Horizontal });

        var (left, _, right, _) = View(vertical);
        var boxes = Clip(vertical);
        Assert.Equal(3, boxes.Length);
        Assert.InRange(left - boxes[1].Left, 18, 26);
        Assert.InRange(boxes[1].Right, right, Width);
        Assert.Equal((0, Width, Style(vertical, "height")), (boxes[2].Left, boxes[2].Right, boxes[2].Bottom));
        Assert.Equal((boxes[2].Top, ScrollBar), (boxes[1].Bottom, Math.Round(boxes[2].Bottom - boxes[2].Top, 1)));

        (left, var top, _, var bottom) = View(horizontal);
        boxes = Clip(horizontal);
        Assert.Equal(3, boxes.Length);
        Assert.Equal(0, boxes[1].Left);
        Assert.InRange(boxes[1].Right, left - 8, left);
        Assert.InRange(boxes[1].Top, top - 14, top - 6);
        Assert.InRange(boxes[1].Bottom, bottom + 6, bottom + 14);
        Assert.Equal((Width - ScrollBar, Width), (boxes[2].Left, boxes[2].Right));
    }

    private static readonly Dictionary<string, Action<Model>> Settings = new(StringComparer.Ordinal)
    {
        ["bars"] = static _ => { },
        ["on ticks"] = static x => x.LabelPlacement = ChartLabelPlacement.OnTicks,
        ["titles"] = static x => (x.Title, x.ValueTitle, x.SecondaryTitle, x.Secondary, x.TitleOrientation) = ("Product", "Sales", "Users", true, ChartOrientation.Horizontal),
        ["turned titles"] = static x => (x.Title, x.ValueTitle, x.SecondaryTitle, x.Secondary, x.TitleOrientation) = ("Product", "Sales", "Users", true, ChartOrientation.Vertical),
        ["second axis"] = static x => (x.Secondary, x.TickAlignment) = (true, ChartTickAlignment.Independent),
        ["marks"] = static x => (x.Secondary, x.Thresholds, x.Annotations) = (true, Limits, Notes),
        ["data labels"] = static x => (x.Secondary, x.DataLabelsMode) = (true, ChartDataLabelsMode.All),
        ["grid lines"] = static x => x.GridLinesVisible = true,
        ["live line"] = static x => (x.Secondary, x.Live) = (true, true),
        ["no labels"] = static x => (x.LabelsVisible, x.Secondary) = (false, true)
    };

    private static readonly IReadOnlyList<ChartThreshold> Limits = [new() { Value = 60, Label = "High" }, new() { Value = 500, Label = "Many", YAxis = ChartAxisTarget.Secondary }];

    private static readonly IReadOnlyList<ChartAnnotation> Notes =
    [
        new ChartReferenceLine { Value = 40, Label = "Target" },
        new ChartReferenceBand { Start = 10, End = 20, Label = "Low" },
        new ChartReferenceLine { Axis = ChartAnnotationAxis.X, Value = 5, Label = "Launch" },
        new ChartReferenceBand { Axis = ChartAnnotationAxis.X, Start = 12, End = 14, Label = "Sale" }
    ];

    public static TheoryData<string, ChartOrientation> Views
    {
        get
        {
            var data = new TheoryData<string, ChartOrientation>();
            foreach (var name in Settings.Keys)
            {
                data.Add(name, ChartOrientation.Vertical);
                data.Add(name, ChartOrientation.Horizontal);
            }

            return data;
        }
    }

    private static double Hidden(IRenderedComponent<MusselChartView> cut)
    {
        var drawing = cut.Find(".mussel-scroll svg");
        return IsHorizontal(cut) ? Number(drawing, "height") - Style(cut, "height") : Number(drawing, "width") - Number(cut.Find(".mussel-fixed"), "width");
    }

    private static bool IsHorizontal(IRenderedComponent<MusselChartView> cut) => cut.Find(".mussel-chart").GetAttribute("data-orientation") == "horizontal";

    private static IElement[] LabelsOf(IRenderedComponent<MusselChartView> cut) =>
        [.. cut.FindAll(".mussel-axis text").Where(static x => x.TextContent.StartsWith("Item", StringComparison.Ordinal))];

    private static (string Text, double Y)[] ValueLabelsOf(IRenderedComponent<MusselChartView> cut) =>
        [.. cut.FindAll(".mussel-axis text").Where(static x => !x.TextContent.StartsWith("Item", StringComparison.Ordinal)).Select(static x => (x.TextContent, Number(x, "y")))];

    private static (double Left, double Top, double Right, double Bottom) Plot(IRenderedComponent<MusselChartView> cut)
    {
        var cross = cut.Find(".mussel-cross:not(.mussel-cross-across)");
        var across = cut.Find(".mussel-cross-across");
        return (Number(across, "x1"), Number(cross, "y1"), Number(across, "x2"), Number(cross, "y2"));
    }

    private static (double Left, double Top, double Right, double Bottom) View(IRenderedComponent<MusselChartView> cut)
    {
        var parts = cut.Find(".mussel-scroll").GetAttribute("data-view")!.Split(' ').Select(static x => Double.Parse(x, CultureInfo.InvariantCulture)).ToArray();
        return (parts[0], parts[1], parts[2], parts[3]);
    }

    private static double Style(IRenderedComponent<MusselChartView> cut, string name) =>
        Double.Parse(StyleLength().Matches(cut.Find(".mussel-scroll").GetAttribute("style")!).First(x => x.Groups[1].Value == name).Groups[2].Value, CultureInfo.InvariantCulture);

    private static (double Left, double Top, double Right, double Bottom)[] Clip(IRenderedComponent<MusselChartView> cut)
    {
        var top = Style(cut, "top");
        return [.. ClipBox().Matches(cut.Find(".mussel-scroll").GetAttribute("style")!).Select(x => (Number(x, 1), top + Number(x, 2), Number(x, 3), top + Number(x, 4)))];
    }

    private static double Number(Match match, int group) => Double.Parse(match.Groups[group].Value, CultureInfo.InvariantCulture);

    private static double Number(IElement element, string name) => Double.Parse(element.GetAttribute(name)!, CultureInfo.InvariantCulture);

    private static ILookup<string, double[]> Shapes(IRenderedComponent<MusselChartView> cut, double right, double bottom) =>
        cut.FindAll(".mussel-chart-svg line, .mussel-chart-svg path, .mussel-chart-svg rect, .mussel-chart-svg circle, .mussel-chart-svg text")
            .Where(static x => !x.ClassList.Contains("mussel-pan-area"))
            .Select(x => Describe(x, right, bottom))
            .ToLookup(static x => x.Key, static x => x.Numbers);

    private static (string Key, double[] Numbers) Describe(IElement shape, double right, double bottom)
    {
        var (x, y) = Offset(shape, right, bottom);
        var turned = shape.Closest("[transform]");
        var key = new List<string> { shape.LocalName, shape.LocalName == "text" ? shape.TextContent.Trim() : string.Empty };
        var numbers = new List<double>();
        for (var element = shape; element.LocalName != "svg"; element = element.ParentElement!)
        {
            foreach (var attribute in element.Attributes.Where(static x => (x.Name != "id") && !x.Name.StartsWith("b-", StringComparison.Ordinal)).OrderBy(static x => x.Name, StringComparer.Ordinal))
            {
                if (attribute.Name == "class")
                {
                    key.Add(String.Join('.', attribute.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries).Where(static x => !x.StartsWith("mussel-at-", StringComparison.Ordinal))));
                    continue;
                }

                var value = ClipId().Replace(attribute.Value, "url");
                var found = Digits().Matches(value).Select(static x => Double.Parse(x.Value, CultureInfo.InvariantCulture)).ToArray();
                if ((turned is null) || (element == turned))
                {
                    Shift(attribute.Name, value, found, x, y);
                }

                key.Add(attribute.Name + "=" + Digits().Replace(value, "#"));
                numbers.AddRange(found);
            }
        }

        return (String.Join(' ', key.Where(static x => x.Length > 0)), [.. numbers]);
    }

    private static (double X, double Y) Offset(IElement shape, double right, double bottom)
    {
        if (shape.Closest(".mussel-at-end") is not null)
        {
            return (right, bottom);
        }

        return shape.Closest(".mussel-at-middle") is null ? (0, 0) : (right / 2, right > 0 ? -ScrollBar : bottom / 2);
    }

    private static void Shift(string name, string value, double[] numbers, double right, double bottom)
    {
        if (value is [.., '%'])
        {
            return;
        }

        if (name is "x" or "x1" or "x2" or "cx")
        {
            numbers[0] += right;
        }
        else if (name is "y" or "y1" or "y2" or "cy")
        {
            numbers[0] += bottom;
        }
        else if (name == "transform")
        {
            var start = value.StartsWith("rotate", StringComparison.Ordinal) ? 1 : 0;
            numbers[start] += right;
            numbers[start + 1] += bottom;
        }
    }

    private static void AssertSameShapes(ILookup<string, double[]> expected, ILookup<string, double[]> actual)
    {
        Assert.Equal(expected.Select(static x => (x.Key, x.Count())).Order(), actual.Select(static x => (x.Key, x.Count())).Order());
        foreach (var group in expected)
        {
            foreach (var (first, second) in group.Zip(actual[group.Key]))
            {
                for (var i = 0; i < first.Length; i++)
                {
                    Assert.True(Math.Abs(first[i] - second[i]) < 0.16, $"{group.Key}: {String.Join(' ', first)} / {String.Join(' ', second)}");
                }
            }
        }
    }

    private static string Normalize(string markup) => ClipId().Replace(ElementId().Replace(markup, "id"), "url");

    [GeneratedRegex(@"(top|width|height):(-?[\d.]+)px")]
    private static partial Regex StyleLength();

    [GeneratedRegex(@"M(-?[\d.]+) (-?[\d.]+)H(-?[\d.]+)V(-?[\d.]+)H")]
    private static partial Regex ClipBox();

    [GeneratedRegex(@"-?\d+(?:\.\d+)?")]
    private static partial Regex Digits();

    [GeneratedRegex(@"url\(#[^)]*\)")]
    private static partial Regex ClipId();

    [GeneratedRegex(@"id=""[^""]*""|blazor:[\w-]+=""[^""]*""")]
    private static partial Regex ElementId();

    private async Task<IRenderedComponent<MusselChartView>> RenderChart(Model model, double width = Width, double height = Height)
    {
        var cut = Render<MusselChartView>(parameters =>
        {
            model.Apply(parameters);
            parameters.Add(static p => p.Height, height);
        });
        await cut.InvokeAsync(() => cut.Instance.OnResize(width)).ConfigureAwait(true);
        return cut;
    }

    private sealed class Model
    {
        public int Count { get; set; } = 40;

        public double? CategoryWidth { get; set; } = 36;

        public ChartInitialScrollPosition InitialScrollPosition { get; set; }

        public ChartLabelPlacement LabelPlacement { get; set; }

        public ChartOrientation Orientation { get; set; }

        public ChartOrientation TitleOrientation { get; set; }

        public ChartTickAlignment TickAlignment { get; set; }

        public ChartDataLabelsMode DataLabelsMode { get; set; }

        public bool Secondary { get; set; }

        public bool Live { get; set; }

        public bool LabelsVisible { get; set; } = true;

        public bool? GridLinesVisible { get; set; }

        public string? Title { get; set; }

        public string? ValueTitle { get; set; }

        public string? SecondaryTitle { get; set; }

        public string? EmptyText { get; set; }

        public IReadOnlyList<ChartThreshold>? Thresholds { get; set; }

        public IReadOnlyList<ChartAnnotation>? Annotations { get; set; }

        public Func<Item, double> Value { get; set; } = static x => x.Value;

        public Action<object?>? Picked { get; set; }

        public void Apply(ComponentParameterCollectionBuilder<MusselChartView> parameters)
        {
            parameters
                .Add(static p => p.Culture, CultureInfo.InvariantCulture)
                .Add(static p => p.Orientation, Orientation)
                .Add(static p => p.DataLabelsMode, DataLabelsMode)
                .Add(static p => p.EmptyText, EmptyText)
                .Add(static p => p.Thresholds, Thresholds)
                .Add(static p => p.ThresholdsMode, ChartThresholdsMode.Lines | ChartThresholdsMode.Bands)
                .Add(static p => p.Annotations, Annotations)
                .Add(static p => p.ChildContent, Content);
            if (Picked is not null)
            {
                parameters
                    .Add(static p => p.SelectionMode, ChartSelectionMode.Item)
                    .Add(static p => p.SelectedItemChanged, Picked);
            }
        }

        private void Content(RenderTreeBuilder builder)
        {
            Item[] items = [.. Enumerable.Range(0, Count).Select(static i => new Item("Item " + (i + 1), 40 + ((i * 37) % 53), 500 + ((i * 131) % 400)))];
            builder.OpenComponent<CategoryAxis>(0);
            builder.AddAttribute(1, nameof(CategoryAxis.CategoryWidth), CategoryWidth);
            builder.AddAttribute(2, nameof(CategoryAxis.InitialScrollPosition), InitialScrollPosition);
            builder.AddAttribute(3, nameof(CategoryAxis.LabelPlacement), LabelPlacement);
            builder.AddAttribute(4, nameof(CategoryAxis.LabelsVisible), LabelsVisible);
            builder.AddAttribute(5, nameof(CategoryAxis.GridLinesVisible), GridLinesVisible);
            builder.AddAttribute(6, nameof(CategoryAxis.Title), Title);
            builder.AddAttribute(7, nameof(CategoryAxis.TitleOrientation), Orientation == ChartOrientation.Horizontal ? TitleOrientation : ChartOrientation.Horizontal);
            builder.CloseComponent();
            builder.OpenComponent<NumericAxis>(8);
            builder.AddAttribute(9, nameof(NumericAxis.LabelsVisible), LabelsVisible);
            builder.AddAttribute(10, nameof(NumericAxis.Title), ValueTitle);
            builder.AddAttribute(11, nameof(NumericAxis.TitleOrientation), TitleOrientation);
            builder.CloseComponent();
            if (Secondary)
            {
                builder.OpenComponent<SecondaryNumericAxis>(12);
                builder.AddAttribute(13, nameof(SecondaryNumericAxis.LabelsVisible), LabelsVisible);
                builder.AddAttribute(14, nameof(SecondaryNumericAxis.Title), SecondaryTitle);
                builder.AddAttribute(15, nameof(SecondaryNumericAxis.TitleOrientation), TitleOrientation);
                builder.AddAttribute(16, nameof(SecondaryNumericAxis.TickAlignment), TickAlignment);
                builder.CloseComponent();
                builder.OpenComponent<LineSeries<Item>>(17);
                builder.AddAttribute(18, nameof(LineSeries<>.Items), items);
                builder.AddAttribute(19, nameof(LineSeries<>.Category), (Func<Item, string?>)(static x => x.Name));
                builder.AddAttribute(20, nameof(LineSeries<>.Y), (Func<Item, double>)(static x => x.Second));
                builder.AddAttribute(21, nameof(LineSeries<>.YAxis), ChartAxisTarget.Secondary);
                builder.AddAttribute(22, nameof(LineSeries<>.ShowMarkers), ChartVisibilityMode.Always);
                builder.AddAttribute(23, nameof(LineSeries<>.LiveIndicatorVisible), Live);
                builder.CloseComponent();
            }

            builder.OpenComponent<BarSeries<Item>>(24);
            builder.AddAttribute(25, nameof(BarSeries<>.Items), items);
            builder.AddAttribute(26, nameof(BarSeries<>.Category), (Func<Item, string?>)(static x => x.Name));
            builder.AddAttribute(27, nameof(BarSeries<>.Y), Value);
            builder.CloseComponent();
        }
    }

    private sealed record Item(string Name, double Value, double Second);
}
