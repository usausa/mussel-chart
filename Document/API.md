# MusselChart API reference

## 📈 MusselChartView

Draws line, area, bar, range bar, scatter and bubble series on a date and time, a numeric or a category axis, mixed in one chart.  
Axes and series are written as child components, and every component passes other attributes such as `class` and `id` to its root element. The child components are rendered again when the chart gets parameters, not when the chart redraws itself. The element a chart measures (the root of `MusselChartView`, and the plot of the pie, radial bar, radar, heatmap and state timeline views) gets `data-attached` once its script is attached, and loses it when the script is disposed.  

| Name | Type | Default | Description |
|---|---|---|---|
| `Height` | `double` | `240` | Height in pixels; the width follows the container without scaling the text |
| `Palette` | `IReadOnlyList<string>?` | `ChartPalettes.DefaultLight` | Series colors |
| `Orientation` | `ChartOrientation` | `Vertical` | `Horizontal` swaps the axes for horizontal bars and rankings, with the first X at the top |
| `StackMode` | `ChartStackMode` | `Normal` | `Percent` scales each stack to 100% |
| `FillMode` | `ChartFillMode` | `Solid` | `Gradient` fades the fill of areas and bars toward the baseline; the `FillMode` of a series comes first. See Gradients in Series |
| `LegendVisible` | `bool?` | `null` | `null` shows the legend for two or more series with a title |
| `LegendMode`, `LegendValues` | `ChartLegendMode`, `ChartLegendValues` | `List`, `None` | A list, or a table, with `Last`, `First`, `Min`, `Max`, `Mean`, `Total`, `Count`, `Range` (the maximum minus the minimum) and `Difference` (the last minus the first) of the points in view: columns of the table, and `Max: 12` after the name in the list. The list puts the series of the second value axis in a group on the right |
| `LegendToggleEnabled` | `bool` | `false` | Clicking a legend item hides or shows its series; the last visible series stays. Hidden series show again when this is turned off, when the legend is hidden, or when a series leaves the legend |
| `LegendSortEnabled`, `LegendSortBy`, `LegendSortMode` | `bool`, `ChartLegendSortKey`, `ChartSortMode` | `false`, `Name`, `None` | Rows of the legend table in the order of a column shown in it. With `LegendSortEnabled`, clicking a header sorts by it descending, then ascending, then in the order of the series, and another header starts descending; bind `LegendSortBy` and `LegendSortMode` to set or save the order; they are taken as `SelectedItem` is (see Selection). Names compare their numbers as numbers and ignore case and accents, rows without values in view are the smallest, and equal rows keep the order of the series |
| `DataLabelsMode` | `ChartDataLabelsMode` | `None` | Values beside the points in view: `Last` (the last point of each series), `MinMax` (the largest and the smallest) or `All`; scatter and bubble series get none |
| `TrackballMode` | `ChartTrackballMode` | `Hover` | `None` turns the crosshair and the tooltip off for the pointer over this chart; a chart in a `TrackingGroup` still follows the others |
| `TooltipVisible` | `bool` | `true` | `false` keeps only the crosshair and the points |
| `TooltipSortMode` | `ChartSortMode` | `None` | Order of the rows of the tooltip by their values; `None`, and rows of equal values, keep the order of the series |
| `TooltipPinEnabled` | `bool` | `true` | A tap or a click pins the tooltip; it has no effect without the tooltip or with `TrackballMode` `None` |
| `TrackingGroup`, `TrackingGroupMode` | `string?`, `ChartTrackingGroupMode` | `null`, `Crosshair` | Charts of the same group follow the chart under the pointer; `Tooltip` also shows their tooltips |
| `SelectionMode`, `MultiSelectEnabled` | `ChartSelectionMode`, `bool` | `None`, `false` | `Item` selects the item under a tap or a click, and `Category` the X under it. A tap replaces the selection, and with `MultiSelectEnabled` adds to it or takes from it. See Selection |
| `SelectedItem`, `SelectedItems` | `object?`, `IReadOnlyList<ChartSelection>` | `null`, empty | The selection, as its first item and as the list of `(Series, Item)` in the order of the taps; bind one of them, with `SelectedItemChanged` or `SelectedItemsChanged`. See Selection |
| `KeyboardEnabled` | `bool` | `false` | `true` takes the keys on the plot and the legend. See Keyboard |
| `TimeRangeSelected` | `EventCallback<ChartTimeRange>` | | Reports the range of a drag across the plot or along the labels of a time X axis, and of a double click in the plot. See Time ranges |
| `ValueZoomEnabled` | `bool` | `false` | `true` zooms the value axes with a Shift drag across the plot. See Value zoom |
| `Downsampling` | `ChartDownsampling` | `Auto` | `Auto` draws lines and areas of many points from the first, the lowest, the highest and the last point of each step narrower than a pixel; `None` draws every point. See Downsampling |
| `Thresholds`, `ThresholdsMode` | `IReadOnlyList<ChartThreshold>?`, `ChartThresholdsMode` | `null`, `None` | Threshold `Lines` and `Bands` on the value axis of the `YAxis` of each threshold, in the `Color` of each threshold, the color of its `Level`, or `--mussel-secondary-text` without either; a band reaches the next threshold of the same axis, and `Secondary` without a second axis takes the value axis. Other views do not use `YAxis` |
| `Annotations` | `IReadOnlyList<ChartAnnotation>?` | `null` | `ChartReferenceLine` and `ChartReferenceBand` items: lines and ranges of averages, targets and events, with their `Label` in the plot. See Annotations |
| `Culture`, `TimeZone` | `CultureInfo?`, `TimeZoneInfo?` | current culture, zone of the browser | Formats and the zone of the times; dates use the Gregorian calendar of the culture, in a `LabelFormat` too; a `DateTime` without a kind is read in that zone; positions and lengths follow real time across a change of the offset, so the repeated hour of a change shows its labels twice; the default time labels use `/` and `:` in every culture, with the day or the month first as in the culture, and the tooltip adds the date when the view crosses midnight in the zone, and the year when it crosses a year |
| `EmptyText` | `string?` | `null` | Text drawn when there is no data |

A chart keeps the space of `Height` and stays hidden until the browser has measured its width, at most for a second, so that it opens at its final size. While an interactive chart is prerendered, it stays hidden until it starts.  
The pie, radial bar, radar, heatmap and state timeline views do the same.  
Without `TimeZone`, `MusselChartView` and `MusselStateTimelineView` take the zone of the browser when they measure their width, so each user of Interactive Server sees the times of their own zone. A zone that .NET does not know is taken as its current offset from UTC, without daylight saving time.  

### Axes

| Axis | Parameters |
|---|---|
| All | `IsVisible`, `Title`, `TitleOrientation`, `LabelsVisible`, `LabelFormat`, `MaxLabelCount`, `GridLinesVisible` |
| `DateTimeAxis` | The X axis of `X`: `WindowSize`, `Minimum`, `Maximum`, `LabelFormatter`; `WindowSize` is the time up to `Maximum` or the last point, without `Minimum`; `Minimum` and `Maximum` stay as set, so a bar or a bubble at them is cut in half, while an end taken from the points, the end of a window included, leaves half the spacing of bars and the radius of the largest bubble beyond them; a `Maximum` that is not after `Minimum` fixes neither end, and an end that the points are beyond is kept with the other end a second away, within the range of `DateTime` |
| `CategoryAxis` | The X axis of `Category`: `LabelPlacement` (`BetweenTicks` or `OnTicks`), `LabelMaxLength`, `LabelRotation`, `LabelFormatter`, `CategoryWidth` and `InitialScrollPosition`. `LabelRotation` turns the labels below the plot by -90 to 90 degrees, clockwise when positive; they take up to a third of the height, and a longer one is cut with `…`. A horizontal chart does not use it. See Category scrolling |
| `NumericXAxis` | The X axis of `XValue`: `Minimum`, `Maximum`, `SoftMinimum`, `SoftMaximum`, `NiceRange` and `LabelFormatter`, as on `NumericAxis` |
| `NumericAxis` | The value axis: `Minimum`, `Maximum`, `SoftMinimum`, `SoftMaximum`, `IncludeZero`, `NiceRange`, `LabelFormatter`, `ScaleDistribution` (`Linear` or `Log`) and `LogBase` (10); `IncludeZero` unset includes 0 while a bar or an area series of the axis is visible; values that are all 0 take 0 to 1; values that differ by no more than 10^-12 of their size count as equal; a value that is not finite is not used, a `Minimum` that is not below `Maximum` fixes neither end, and an end that the values are beyond is kept with the other end 1 away, or a tenth of the end away when 1 is below its precision |
| `SecondaryNumericAxis` | The second value axis, for series with `YAxis` set to `Secondary`, on the right, or at the top of a horizontal chart; such a series creates it without this component. The parameters of `NumericAxis` and `TickAlignment`: `AlignToPrimary` puts the ticks at the heights of the ticks of the value axis, widening an automatic range to as many nice steps (1, 2, 2.5 or 5 times a power of ten), splitting a fixed `Minimum` and `Maximum` into them and stepping from a single fixed end, without `MaxLabelCount`; `Independent` takes ticks of its own with 4-pixel marks at the edge of the plot. `GridLinesVisible` unset leaves the grid lines to the value axis |

Each value axis takes its range, its stacks and its 100% stacks from its own series, while bars of both axes share the slots of a column. The second axis, its thresholds and its `Y` annotations are drawn while one of its series is visible. While only series of the second axis are visible, the value axis, its thresholds and its `Y` annotations are not drawn, and the second axis takes ticks of its own and draws the grid lines in its place.  

An axis with a `Title` shows it while the axis is drawn, in 11 pixels as the labels, as ClamChart does. The title of a vertical axis goes on a row above the plot, at the left end for the left axis and at the right end for the right axis; `TitleOrientation` `Vertical` turns it by 90 degrees as Grafana does, reading upward on the left and downward on the right, outside the labels and centered on the plot. The title of a horizontal axis goes outside its labels, centered on the plot. While a chart has a second value axis, the title of each value axis carries a dot for each of its visible series, after the text for the right axis and before it otherwise, so that a turned title has its dots at the bottom.  
Without an X axis, the first series chooses it from the delegate it has, and the ends of a numeric X axis are not widened to the next tick.  
Without `LabelFormat` and `LabelFormatter`, the numbers of the value axis and of a numeric X axis take the compact number format with the decimals of the interval between ticks, per unit with `K`, `M`, `B` and `T`, so that next labels differ.  
Each such axis writes its labels in one form: while a tick other than 0 is smaller than 0.000001 in size, every tick other than 0 takes an exponent (`0`, `2e-7`, `4e-7`, `6e-7`, `8e-7`, `1e-6`; on a `Log` axis `1e-8`, `1e-4`, `1e0`), and while none is, the ticks keep the decimals (`1`, `1.0000001`, `1.0000002`). The levels of a radar chart and the labels of the color scale of a heatmap follow the same rule. The tooltip, the data labels, the legend and the summary still write each value on its own.  
A `Log` axis places values by their logarithm. Its automatic range covers the values above 0 and, with `NiceRange`, widens to powers of the base; without such values it is 1 to 100. A `Minimum`, `Maximum`, `SoftMinimum` or `SoftMaximum` at or below 0 is not used, and `IncludeZero` has no effect. Labels sit on 1, 2, 3, 5 and 7 times a power of ten, on 1, 2 and 5 times, on the powers, or on every other power or fewer, as many as there is room for and up to `MaxLabelCount`, and each takes the digits of its own power (`0.02`, `20K`); a range with fewer than two of them takes linear ticks when those are more. A `LogBase` of 2 labels the powers of two with three significant digits below 1 (`0.0156`), and any other base acts as 10. While a power of ten takes 36 pixels or more, the other multiples of each power get grid lines at 45% opacity.  
On a `Log` axis, values at or below 0 are drawn far below the plot and cut: a line falls out of the bottom, an area fills down to it, and neither gets markers, data labels or the live point there; `Last` labels no point while the last value is there. Bars start at the bottom of the axis, stacks add the values before taking the logarithm, and a smooth line is shaped on the logarithm. Thresholds and annotations sit at the logarithm of their values, an end at or below 0 reaches the bottom, and annotations widen the range only by their values above 0. The tooltip, the legend and the summary keep the original values. An axis of only 100% stacks stays linear, and while either value axis is `Log`, the second axis takes ticks of its own as with `Independent`.  
Categories merge the names of all series in order of appearance, hidden series included, and overlapping labels are thinned keeping both ends.  

### Series

| Series | Parameters |
|---|---|
| All | `Items`, one of `X` (`DateTime`), `XValue` (`double`) or `Category` (`string`), `Y`, `Title`, `Color`, `Thresholds`, `ColorBy` (`Value` or `Last`), `IsVisible`, `LegendVisible`, `ValueFormat`, `ValueFormatter`, `YAxis` (`Primary` or `Secondary`), `TrackItemChanges` (`true`) |
| `LineSeries` | `Thickness` (2), `Interpolation` (`Linear`, `Smooth`, `StepAfter` or `StepBefore`), `ShowMarkers` (`Auto`, `Always` or `Never`), `MarkerSize` (8), `MarkerShape` (`Circle`, `Square` or `Diamond`), `ConnectNulls` (`false`), `MaxGap` (`TimeSpan?`), `DashPattern` (dashes and gaps as multiples of `Thickness`), `LiveIndicatorVisible` (a point on the last point, while it is inside the axes) |
| `AreaSeries` | The line parameters, `FillOpacity` (0.1), `FillMode` (`null` takes the one of the chart) and `StackGroup` |
| `BarSeries` | `BarWidthRatio` (0.6), `MaxBarWidth` (24), `FillMode` (`null` takes the one of the chart), `ColorValue` and `StackGroup` |
| `RangeBarSeries` | `Low` and `High` instead of `Y`, `BarWidthRatio` (0.6) and `MaxBarWidth` (24) |
| `RangeAreaSeries` | `Low` and `High` instead of `Y`, `FillOpacity` (0.35), `Interpolation`, `ConnectNulls` and `MaxGap` |
| `ScatterSeries` | `MarkerSize` (8), `MarkerShape` (`Circle`, `Square` or `Diamond`), `FillOpacity` (0.5) and `ColorValue` |
| `BubbleSeries` | The scatter parameters, `Size`, `MinBubbleSize` (8), `MaxBubbleSize` (40) and `SizeIncludesZero` (`true`) |

The tooltip and the legend format values with `ValueFormat` or `ValueFormatter`. Without them, a series takes the `LabelFormat` or `LabelFormatter` of its value axis, except on an axis of only 100% stacks. The tooltip writes a number of a `NumericXAxis` in its `LabelFormat` or `LabelFormatter`. .NET makes the text when the pointer comes to another point, so on Blazor Server the tooltip follows the crosshair after a round trip. A point outside the axes gets no dot on hover and keeps its row in the tooltip.  
The compact number format writes a value below 1 with three significant digits without trailing zeros (`0.00457`), one below 0.000001 with an exponent (`1.23e-7`), one below 10,000 with up to two decimals, and a larger one with three significant digits and `K`, `M`, `B` or `T`.  

| Item | Rule |
|---|---|
| Grouping | Each bar series and each stack takes an equal slot of the column, narrowed by `MaxBarWidth` and centered; a group uses the `BarWidthRatio` of its first visible series |
| Stacking | Series of the same kind, the same `StackGroup` and the same value axis stack at the same X: positive values up from 0, negative values down from 0, and `Percent` scales each side to its own total. Segments of bars are separated by 2 pixels. The tooltip keeps the original values, and an axis of only 100% stacks labels percentages |
| Colors by thresholds | The `Thresholds` of a series color it by its value: from each `Value` up, the series takes the `Color` of the threshold, or the fixed color of its `Level` as in tiles and gauges, and below the first one its own color. With `ColorBy` `Value`, a line and an area change color at the height of each threshold, and each bar, point, marker, live point and tooltip mark takes the color of its value; the legend keeps the color of the series. With `Last`, the whole series and its legend take the color of the last value in view, or their own color without a value there. A series in a stack takes the color of the height it reaches in the stack, as a percentage in a 100% stack, while `Last` uses its own value. A range bar takes the color of its high value, and a range area changes color by height. `ColorValue` of a bar, scatter or bubble series gives another value to color each item by, which the tooltip does not show; without a finite one, an item takes the color of the series. The `Thresholds` of the chart draw lines and bands and do not color a series |
| Gradients | An area fades to nothing and a bar to 40% at the baseline: 0, or the end of the axis nearest to it. The full color is at the value of the fill in view farthest from the baseline, above and below it, and at the end of the value axis for a value past it. An area counts both points of each part in view, also a point just outside the X axis, but not a point without a fill, and a bar counts while a part of it is in view. A series whose `Thresholds` give several colors is drawn as with `Solid`, and range bars and range areas have no gradient |
| Dashed lines | `DashPattern` repeats its lengths, and an odd number of them twice; a length that is negative or not finite counts as 0, and a pattern without a length above 0 draws a solid line. The ends of a line are round, so each dash is longer and each gap shorter by the thickness, and `[1, 1]` looks solid. The legend marks the series with a dashed line |
| Missing values | A `Y` that is `NaN` or infinite breaks a line and an area. `ConnectNulls` joins the points on both sides of it, on any X axis. On a time axis, `MaxGap` breaks the line between points further apart than it, and with `ConnectNulls` joins across missing values up to it; a `MaxGap` of 0 or less is not used. A tap on a joined part selects the nearer of its two points, and a tap in a gap selects nothing |
| Missing names | A `Category` of `null` counts as an empty name when other items of the series have one, so such items share one category |
| Smooth lines | `Smooth` draws a monotone cubic curve through the points, as `smooth` of Grafana: it does not swell past the points, is flat where the slope turns, takes the slope of one side at the ends and next to a gap, and is straight between two points and where X does not grow |
| Steps | `StepAfter` keeps the value of a point until the next point, and `StepBefore` takes the value of the next point from the point before, as `stepAfter` and `stepBefore` of Grafana. The crosshair, the tooltip and the data labels use the points, not the corners |
| Areas | An area drops from both ends of its line to 0. The bottom of a stacked area follows the line of the series right below in its shape, so the series of a stack meet whatever their `Interpolation`; a segment whose ends lie on different series below, as next to a gap, takes the shape of its own series |
| Markers | `ShowMarkers` `Auto` marks every point while the visible points are on average at least 2 × (3 + 2 × `Thickness`) pixels apart, as `auto` of Grafana, and otherwise only a point that has a gap or the end of the data on both sides. `Always` marks every point and `Never` none. A marker is filled with the series color above its line, and `MarkerSize` of 0 draws none. Circles and squares are drawn with the line in pieces of 32 points, while each diamond is an element of its own and slower on many points. The data labels and the clip of the plot keep clear of the markers, while the legend, the tooltip dot and the live point stay as they are |
| Range bars | A bar from the low to the high value; swapped values are drawn from the smaller one, a point without both values is skipped, a bar shorter than 1 pixel is drawn as 1 pixel, the value axis does not include 0 and the tooltip shows `12 – 25` |
| Range areas | A band from the low to the high value without an outline, in the rules of range bars for swapped and missing values, the value axis and the tooltip. Hovering marks both ends, a point that has a gap or the end of the data on both sides gets a dot of 8 pixels on both ends, `ConnectNulls` and `MaxGap` work as in a line, and it has no data labels |
| Scatter | Points filled at `FillOpacity` and outlined with the series color; a point past an end of the X axis is drawn while its shape reaches into the plot, and the crosshair and the tooltip leave it out. With only scatter and bubble series, the crosshair snaps to the nearest point inside the plot in both directions and the tooltip shows only that point |
| Bubbles | The area grows from 0 to the largest size among the visible bubble series: 0 and below get `MinBubbleSize` and the largest value gets `MaxBubbleSize`. `SizeIncludesZero` set to `false` starts from the smallest value. A point without a size is skipped, larger bubbles are drawn first, and the automatic ends of the axes grow by the radius of the largest bubble, as does the end of a time window without `Maximum`, which keeps its length |
| Updates | A series reads its `Items` again only when another list or delegate is passed, when the list raises `CollectionChanged`, when an item raises `PropertyChanged` and when `RefreshAsync()` of the chart is called, so an array or a list changed in place draws nothing until then; parameters that only change the look, such as `Color`, `Title` and the formats, draw again without reading, while `Thresholds`, `Annotations` and `Palette` are read at each render. Items added at the end and removed from the front of a `ChartRingBuffer` or an `ObservableCollection`, and the last item of an `ObservableCollection` replaced by another one, are read alone on a time axis with absolute values, while every series reads such a list and the series of each stack read the same one; other changes, numeric and category axes and `Percent` stacks read every item. `TrackItemChanges` watches the items that implement `INotifyPropertyChanged`, except those of a `ChartRingBuffer`: a change of the last item reads it alone, and of any other item every item. A new `TimeZone`, a new `ScaleDistribution` or a new delegate such as `Y` reads every point again; a static lambda, or one that uses only `this`, stays the same at each render, while one that captures a local variable does not. Scatter and bubble points already drawn keep their attributes when the window moves, and are written again when the scale of an axis or of the bubbles changes, as with a growing automatic time range or a new value range. Lines, areas and their markers keep their attributes when the scale changes, while an axis writes its numbers in a unit ten or more times smaller where one takes more than 1,000 pixels, as on a range narrower than 0.2 on a plot 200 pixels high, and ten or more times larger where one takes fewer than 0.001, as a second on a time axis of a month, or where they pass 16 million, and every point is written again when that unit changes; a smooth line also writes the 32 points before a new point once every 32 points, to shape the curve where they meet; while the points that leave a `ChartRingBuffer` would show in the plot, as with a window wider than the buffer, or would shape the first curve of a smooth line in it, the up to 32 points at the start of a line are also written again at each new point |

### Data labels

Labels are placed in this order, and a label that does not fit in the plot or comes within 2 pixels of one placed before it is left out: the last point of each series, the largest, the smallest, then the others.  

| Element | Placement |
|---|---|
| Bar | 4 pixels outside the end of its value, or 4 pixels inside it when there is no room outside |
| Stacked bar | The middle of its segment, only when it fits |
| Range bar | The high value at the high end and the low value at the low end |
| Line and area | Above the point (right of it in a horizontal chart), or below it (left of it) when there is no room |

Labels are 11 pixels in `--mussel-secondary-text`, and white or dark by the color of the bar inside bars. They take the format of the legend; a series of a 100% stack shows its share of the stack, in the `LabelFormat` or `LabelFormatter` of an axis of only 100% stacks, otherwise like `35%`. Labels already drawn keep their attributes when the window moves, as scatter points do.  

### Annotations

`ChartReferenceLine` has `Value`, `Time` and `DashPattern`, and `ChartReferenceBand` has `Start`, `End`, `StartTime` and `EndTime`. Both take `Axis` (`Y` by default, or `X`), `YAxis`, `Label` and `Color` from `ChartAnnotation`, with the names of ClamChart.  
Thresholds mark where the state of a value changes: they take the colors of their `Level`, a band reaches the next threshold, and they stay out of the range. Annotations mark averages, targets, events and periods: they are gray without `Color`, a band has its own two ends, and a `Y` annotation widens the automatic range of its value axis so that it stays in view.  

| Item | Rule |
|---|---|
| Y | `Value`, `Start` and `End` on the value axis of `YAxis`; `Secondary` without a second axis takes the value axis. They widen an automatic range but not a fixed end; a line outside the range is not drawn and a band is cut to it |
| X | `Time`, `StartTime` and `EndTime` on a time axis, where a `DateTime` without a kind is read in `TimeZone`; `Value`, `Start` and `End` on a numeric axis, and as the index of the category from 0 on a category axis, which draws none without categories. They do not widen the range. A line and its label are drawn while the line is in view; a band across an edge of the plot is cut there |
| Ends | An annotation without finite values for its axis is not drawn and does not widen the range, as a band with one end; a band with its ends swapped is drawn from the smaller one |
| Look | A line is 1 pixel, dashed `4 4` by default. `DashPattern` gives the lengths of dashes and gaps in pixels, repeated when odd: an empty list draws a solid line, a length that is negative or not finite counts as 0, and lengths that add up to 0 draw a solid line. A band is filled at 15%. Without `Color`, lines and labels take `--mussel-secondary-text` and bands `--mussel-muted-text`. Bands lie under the grid lines with the threshold bands, lines over the series, and labels over the lines |
| Labels | 11 pixels in the color of the annotation: above the right end of a horizontal line, right of the top of a vertical line, and inside the top left corner of a band, cut to the width of the band in view. A band across the start of the X axis puts its label at the start of the part in view. Labels are not thinned, so the labels of annotations close to each other may overlap, and the label of a line near an edge of the plot runs past it |
| Horizontal | The annotations turn with the axes: a `Y` line is vertical and an `X` line horizontal, and a band across the top of the plot puts its label at the top of the part in view |
| Updates | `X` annotations keep their attributes when the window moves, and only the label of a band across the start of the window moves with it; `Y` annotations are written again when the value range changes |

### Pinned tooltip

A tap or a click of the primary button pins the tooltip in every view that has one, so it stays while the pointer moves on, its text can be selected, and one taller than the window scrolls. Turn it off with `TooltipPinEnabled` where a pinned tooltip would cover the points to select.  

| Item | Rule |
| --- | --- |
| Moving and ending | A tap on another point moves the pin. A tap on the same point or on a place with nothing to show, Escape and a tap outside the view end it, and the legend and the tooltip itself leave it. A press that moves 5 pixels or more is not a tap |
| New data | The pin follows the X (the time, the number or the name of the category) or the item (the slice, the ring, the cell or the axis by its name, the band by its row and start), with its values read again. It ends when the point leaves the view or the data |
| With a selection | One tap does both at the same place, and the pin ends with a tap that takes a point out of the selection or finds nothing to select. Escape and a tap outside the view leave the selection |
| `TrackingGroup` | Only the chart of the tap is pinned, and it does not follow the other charts until the pin ends |

### Selection

A tap or a click of the primary button selects, while a press that moves 5 pixels or more does not. Tapping the selected item again clears it, and tapping a place with nothing to select clears the whole selection. The legend does not select, and the selection is not shared with a `TrackingGroup`. The chart selects at the tap and then calls the callbacks. When `SelectedItem` or `SelectedItems` is passed with its callback (the `@bind` form) and the app answers the callback with another value, the chart shows the value of the app, even when it equals the value passed before. A value passed without its callback is taken only when it differs from the value passed before, so passing the same value again keeps the tap; to undo it, pass the tapped value and then, at a later render, the earlier one. `SelectedItems` is compared by its contents.  

```razor
<MusselChartView SelectionMode="ChartSelectionMode.Item" MultiSelectEnabled="true" @bind-SelectedItems="selected">
    ...
</MusselChartView>

@code {
    private IReadOnlyList<ChartSelection> selected = [];
}
```

| Item | Rule |
|---|---|
| `Item` | The marker of a scatter or a bubble series within 22 pixels, or within the radius of a larger bubble; the point of a line or an area at the nearest X, within half the spacing of its points, whose value is within 22 pixels; inside the plot, the bar in the slot under the tap, also above or below its end; and the area under the tap, at the nearer of the two points around it. Of equal candidates, the series drawn on top is taken |
| `Category` | The X of what `Item` would select, or the X under the tap inside the plot. The selection is the item at the nearest X of the first visible series with a value there, with a `null` `Series`. Tapping an X again clears every selection at it |
| Look | `Item` dims the line and area series without a selected point, the other bars and the other markers, and `Category` the bars and the markers at other X, to 35% over 150 ms; labels inside bars dim with their bar. A selected point of a line or an area, or every line and area at the X with `Category`, gets a marker of the size and shape of the series that grows from 60%, on both ends in a range area, and only the marker of an added point moves. Nothing moves when the system asks for reduced motion |
| `SelectedItem`, `SelectedItems` | Two views of one selection. Passing `SelectedItem` selects only that item, and an empty list is no selection. When both change at once, the list is taken. While `MultiSelectEnabled` is `false`, only the first of the list is used and the list is not written back; turning it off leaves the first selected |
| Callbacks | `SelectedItemsChanged` is called after every tap that changes the selection, and otherwise when the items or their series change; `SelectedItemChanged` when the first one changes. A series that is found for an item passed with a `null` `Series` is not a change |
| Finding items | Items are matched with `Equals`. An item with a `null` `Series` is the first match of the series in their order, visible series before hidden ones. An item with a `Series` is looked for in that series only, or in all when that series is no longer in the chart. Equal items take different points, and those without a point left are cleared |
| Updates | A selected item keeps its place while an equal item is there, and is looked for from the start otherwise. An item that is not in the data yet stays in the selection without a mark until it comes, also when another is tapped. One that leaves the data is cleared alone. A hidden series keeps its selection without drawing it, and `None` clears the selection |

### Time ranges

With `TimeRangeSelected` set on a chart with a time X axis, a drag or a double click with the primary button of a mouse or a pen reports a `ChartTimeRange`, whose `Start` and `End` are in UTC (`DateTimeKind.Utc`) and not rounded. The chart does not change its time range by itself, so set `Minimum` and `Maximum` of the `DateTimeAxis` from the range.  

| Action | Rule |
|---|---|
| Drag across the plot | Reports the times under the ends of the drag, which starts inside the plot and goes on outside it, with the band cut to the plot. A press that moves less than 5 pixels is a tap, and a range narrower than 5 pixels is not reported. The band spans the plot across the time axis in `--mussel-primary-text` at 20% with a 1-pixel line of `--mussel-secondary-text` inside, the pointer is `zoom-in` while dragging, and the tooltip and the crosshair keep following the pointer |
| Drag along the axis | Reports the range in view moved by the drag, with the same length, up to the first and the last time of a `DateTime`. The drag starts from the plot to the edge of the chart, on the labels or the title of the axis, where the pointer is `grab`; an axis without labels is not dragged. What follows the time moves with the pointer from the first pixel, and a drag of less than 5 pixels moves back and is not reported. After the release the chart stays moved until it gets another `Minimum`, `Maximum` or `WindowSize`, the callback ends, or the chart is pressed. The tooltip is hidden while the chart is moved |
| Double click in the plot | Reports the range in view widened to twice its length around its center, up to the first and the last time of a `DateTime`. While the value axes are zoomed, it ends that zoom instead. With `SelectionMode`, its two clicks select as well |

Escape cancels a drag and goes no further. Touch neither drags nor double-clicks, other charts of a `TrackingGroup` neither show the band nor move, and the text of the chart cannot be selected.  
`MusselStateTimelineView` takes `TimeRangeSelected` in the same way, along its time range.  

### Value zoom

With `ValueZoomEnabled`, a Shift drag across the plot along the value axis zooms the value axes to the values under the ends of the drag, on an X axis of any kind.  

| Item | Rule |
|---|---|
| Drag | Shift is held when the primary button of a mouse or a pen is pressed inside the plot, also on a chart with `TimeRangeSelected`. The drag goes on outside the plot, with the band cut to the plot. A press that moves less than 5 pixels is a tap, and a range narrower than 5 pixels does not zoom. The band spans the plot across the value axis in the look of a time range, and Escape cancels the drag |
| Range | Both value axes take the same part of their height, and `NiceRange` does not widen it. Thresholds and annotations follow their axis. A zoomed chart zooms further in the same way, until the values of the ends cannot be told apart |
| End | A double click in the plot, turning `ValueZoomEnabled` off, another `StackMode`, and another `Minimum`, `Maximum`, `SoftMinimum`, `SoftMaximum`, `IncludeZero`, `NiceRange` or `ScaleDistribution` of a value axis show the whole range again. New data keeps the zoom |

Touch does not drag, other charts of a `TrackingGroup` do not zoom, and the text of the chart cannot be selected.  

### Category scrolling

With `CategoryWidth` on the `CategoryAxis`, each category takes at least that many pixels, and a chart without room for all of them scrolls along its X axis. A chart with room for all is drawn as without `CategoryWidth`, and a `CategoryWidth` that is not a finite number above 0 is not used.  

| Item | Rule |
|---|---|
| Parts | The plot and the labels of the categories scroll. The value axes, the titles, the legend, and the labels of thresholds and of `Y` annotations stay in view |
| Scroll bar | The scroll bar takes 12 pixels of `Height` between the labels and the title of the X axis. A horizontal chart scrolls down within `Height`, with the scroll bar at its right edge |
| Scrolling | Only the user scrolls: with the scroll bar, Shift and the wheel, a touchpad or a finger, and on a horizontal chart with the wheel alone. New categories, another `SelectedItem` and the pointer in another chart of a `TrackingGroup` do not scroll. With `KeyboardEnabled`, a key that moves to a category out of view scrolls to it |
| First position | `InitialScrollPosition` is `Start` (default) or `End`, and applies once, when the chart first has something to scroll. After that the position is kept, so a chart at its end does not follow new categories |
| Crosshair and tooltip | They show the categories in view: beside the plot, the category at the edge of the view is taken, and after a scroll the one under the pointer is taken again. Other charts of a `TrackingGroup` show a category while its center is in view |
| Touch | A swipe along the X axis scrolls, and hides the crosshair and the tooltip |

### Keyboard

With `KeyboardEnabled`, the Tab key stops once on the plot and once on a legend that can be clicked. The keys do what the pointer does, with a 2-pixel frame around the part that has the focus.  

| Key | `MusselChartView` | Other views |
|---|---|---|
| ← → | The point beside. Held, the crosshair glides at 100 pixels a second, twice as fast with Shift, and stops on the points | The slice, the ring, the axis, the cell or the band beside |
| ↑ ↓ | With `SelectionMode` `Item`, the series to select, whose point has a ring. On a chart of only scatter and bubble series, the series | The row of a heatmap or a state timeline; the series of a radar with `Item` |
| Home, End | The first and the last point in the plot | The first and the last item, or those of the row |
| Enter, Space | Pins and selects, as a tap | As a tap |
| Space held with ← → | The range between the two points, reported by `TimeRangeSelected` when Space is released | The range from the end of one band to the end of the other |
| `-` | As a double click in the plot | As a double click in the plot |
| Page Up, Page Down | With `TimeRangeSelected` and the labels of the X axis, moves the range back or forward by half of its length | The same in a state timeline |
| Escape | Drops the range being taken; otherwise ends the pin and hides the crosshair, and keeps the selection | The same |

| Item | Rule |
|---|---|
| Start | The place under the pointer, or else the middle of the plot; the first item of a pie, a radial bar and a radar. An arrow on a pinned chart ends the pin and goes on from it |
| Horizontal | A horizontal chart swaps the arrows. Arrows with no use in a view, and every key with Ctrl, Alt or the Windows key, are left to the page |
| New data | The place follows its point, and takes the nearest one when it leaves the view. Moving the pointer over the plot, or over another chart of its `TrackingGroup`, goes back to the pointer |
| Downsampling | The keys stop on the points that are drawn |
| `CategoryWidth` | The keys scroll to the categories out of view |
| Legend | The arrows, Home and End move over the items, or over the headers and the rows of a table, and Enter and Space click one |
| `TrackballMode` | With `None` the plot is no stop, while the legend still is |

The value zoom has no key. `MusselStatView` and `MusselSparklineView` take no keys.  

### Downsampling

With `Downsampling` `Auto`, a visible line, area or range area series whose X is a time or a number in ascending order keeps the first, the lowest, the highest and the last point of each step of the X axis, so that peaks stay; a range area keeps its lowest low and its highest high. Steps are powers of two of ticks, or of the unit of a numeric axis, from 0.4 to 1 pixel wide, aligned to their multiples, so that a new point changes only the last step. A point without a value is kept as a gap. The series of a stack keep the X kept by any of them, and a stack with a series that cannot be downsampled draws every point.  
The line, the area, the markers and the tooltip use the kept points; the legend, the data labels, the screen reader summary, the selection, the live point and the range of the value axis use every point.  
Only the steps in view and one point past each end are kept, and the points kept for the last four ranges and step widths of a series are reused, as when Reset goes back to the whole range, until the points change. Lines, areas, bars and markers are written only where they reach the plot.  

### Screen readers

The SVG of a chart gets `role="img"` and an `aria-label` that sums up the visible series with points in view, so that a screen reader reads one sentence instead of every label; the legend reads as before. Each series gives its title, or `Series 2` by its place among the series while two or more are visible, the number of its points in view, and its largest and smallest values with their X, the first of equal values; a range bar takes its low end for the smallest: `CPU: 180 points, max 92.5% (12:03:10), min 4.1% (12:00:20)`.  
Values take the format of the legend, and the X is written as in the tooltip. The words are Japanese (`CPU、180 点、最大 92.5%（12:03:10）、最小 4.1%（12:00:20）`) when `Culture`, or the UI culture without it, is Japanese, and English otherwise. An `aria-label` or `aria-labelledby` given to the chart goes to its root element, and the SVG then gets neither attribute, as with a chart without points in view.  

## 🍩 MusselPieChartView

Shows the shares of a whole from `ChartEntry` items.  
The default is a donut with the total in the center; `InnerRadius = 0` draws a pie and `StartAngle = 270` with `SweepAngle = 180` the upper half.  
Angles are degrees clockwise from 12 o'clock.  

| Name | Type | Default | Description |
|---|---|---|---|
| `Items` | `IReadOnlyList<ChartEntry>?` | `null` | Label, value and color of each slice; values that are not positive or not finite are skipped |
| `Height`, `Palette` | `double`, `IReadOnlyList<string>?` | `240`, `ChartPalettes.DefaultLight` | Height in pixels and the colors in data order; slices beyond the palette are gray |
| `InnerRadius` | `double` | `0.6` | Hole as a fraction of the radius, from 0 to 0.95 |
| `StartAngle`, `SweepAngle` | `double` | `0`, `360` | Start and length of the sweep |
| `SegmentGap` | `double` | `2` | Parallel gap between slices, none at the ends of a partial sweep |
| `SortMode` | `ChartSortMode` | `None` | Order of the slices; colors keep the data order |
| `MaxSlices`, `OthersThreshold`, `OthersLabel` | `int`, `double`, `string` | `8`, `0`, `Other` | The smallest items over the limit and two or more items below the share become one merged slice |
| `LabelsMode`, `LabelContent` | `ChartPieLabelsMode`, `ChartPieLabelContent` | `None`, `Percent` | `Inside` draws the labels that fit in their slices; `Outside` draws them beside the pie with leader lines |
| `LegendVisible`, `LegendPosition`, `LegendValueMode` | `bool?`, `ChartLegendPosition`, `ChartLegendValueMode` | `null`, `Bottom`, `None` | The legend and the value or the percentage in it; `null` shows the legend |
| `LegendToggleEnabled` | `bool` | `false` | Clicking a legend item hides or shows the slice by its name; the merged slice and the last visible slice stay. Hidden slices show again when this is turned off or the legend is hidden, and hiding the selected slice clears the selection |
| `SelectionMode`, `MultiSelectEnabled`, `SelectedItem`, `SelectedItems` | `ChartSelectionMode`, `bool`, `ChartEntry?`, `IReadOnlyList<ChartEntry>` | `None`, `false`, `null`, empty | A tap or a click on a slice selects its item, and so does a click on a legend item without `LegendToggleEnabled`; `Category` acts as `Item`. The selected slices move 6 pixels out and the others dim, and the pie is 6 pixels smaller while `SelectionMode` is not `None`. The merged slice is not selected, and tapping it keeps the selection. Taps and items follow the rules of `MusselChartView` |
| `CenterValueMode`, `CenterValue`, `CenterLabel` | `ChartCenterValueMode`, `double?`, `string?` | `Auto`, `null`, `null` | The hole, shrunk to fit: `Auto` shows the selected slice with its name and percentage under it, or the sum of several selected slices in view with its percentage, or else the total or `CenterValue` with the label under it; `Total` the total or `CenterValue`; `Selected` only the selected slices; `None` nothing. A value that is not finite shows nothing |
| `CenterValueFormat`, `CenterValueFormatter` | `string?`, `Func<double, string>?` | `null` | Format of the center value; when neither is set, `ValueFormat` and `ValueFormatter` apply |
| `ValueFormat`, `ValueFormatter`, `Culture` | | | Format of the slice values; the default is the compact number |
| `TrackballMode`, `TooltipVisible`, `TooltipPinEnabled`, `EmptyText` | | `Hover`, `true`, `true`, `null` | Hovering dims the other slices while none is selected, and shows the tooltip |
| `KeyboardEnabled` | `bool` | `false` | `true` takes the keys, as in `MusselChartView` |

## ⭕ MusselRadialBarView

Concentric rings that compare several progress values, the first item being the outermost ring, like the Grafana gauge.  

| Name | Type | Default | Description |
|---|---|---|---|
| `Items` | `IReadOnlyList<ChartEntry>?` | `null` | Label, value, color and the maximum of each ring |
| `Height`, `Palette` | `double`, `IReadOnlyList<string>?` | `240`, `ChartPalettes.DefaultLight` | Height in pixels and the ring colors |
| `Minimum`, `Maximum` | `double` | `0`, `100` | Range of every ring; the maximum of an item comes first when it is finite; a range that is not finite, or whose maximum is not above `Minimum`, makes the item count as a value that is not finite, for `Total` and `EmptyText` too |
| `StartAngle`, `SweepAngle` | `double` | `0`, `360` | Start and length of the rings; `250` and `220` give the gauge open at the bottom |
| `InnerRadius`, `RingThickness`, `RingSpacing` | `double`, `double?`, `double` | `0.4`, `null`, `4` | `null` divides the area outside `InnerRadius`, up to 1/6 of the radius |
| `CapStyle` | `ChartCapStyle` | `Flat` | Ends of the rings and the track |
| `DisplayMode`, `SegmentCount`, `SegmentGap` | `ChartRadialBarMode`, `int`, `double` | `Basic`, `20`, `2` | `Segmented` lights a cell when its start is before the value; fewer cells on short rings; `OverflowMode` and the `FillMode` and `CapStyle` of the rings work in `Basic` only, while the threshold ring follows `FillMode` in both |
| `FillMode` | `ChartFillMode` | `Solid` | `Gradient` draws a sweep of the threshold colors, or of the shades of the ring color |
| `TrackVisible`, `BarGlow`, `ThresholdMarkersVisible` | `bool` | `true`, `false`, `false` | The rest of each ring; a glow under the values and the threshold ring; a thin ring of the threshold ranges outside the rings |
| `ThresholdLabelsVisible` | `bool` | `false` | Writes the `Value` of each threshold from 0 to 100, like `60%`, once outside the outermost ring; the rings shrink to make room, and a label that would cover one before it is left out |
| `OverflowMode` | `ChartOverflowMode` | `Clamp` | `Wrap` draws the part over the maximum on top of the first lap in a darker color |
| `Thresholds` | `IReadOnlyList<ChartThreshold>?` | `null` | Colors by the percentage of the range from `Minimum` to `Maximum`; below the first threshold, a ring keeps its own color |
| `ValueMappings` | `IReadOnlyList<ChartValueMapping>?` | `null` | `Text` in place of a value equal to the number in `Value`, in the center, the legend and the tooltip, and its `Color`, or that of its `Level`, for the whole ring instead of the thresholds |
| `SelectionMode`, `MultiSelectEnabled`, `SelectedItem`, `SelectedItems` | `ChartSelectionMode`, `bool`, `ChartEntry?`, `IReadOnlyList<ChartEntry>` | `None`, `false`, `null`, empty | A tap or a click on a ring or on its legend item selects its item and dims the other rings; `Category` acts as `Item`. Taps and items follow the rules of `MusselChartView` |
| `CenterValueMode`, `CenterText`, `CenterLabel` | `ChartCenterValueMode`, `string?`, `string?` | `Auto`, `null`, `null` | `Auto` shows the ring selected last, or else the outermost ring, as a percentage with its name, or nothing when its value is not finite; `Selected` only the ring selected last; `Total` the sum of the finite values, or nothing when the sum is not finite; `CenterText` takes the place of the value in every mode, `None` included, while an item has a finite value, except for a selected ring in `Auto` and `Selected`; with no finite value in any item, `EmptyText` is drawn instead of the center |
| `ValueFormat`, `ValueFormatter`, `Culture` | | | Format of the values; the default is the compact number |
| `LegendVisible`, `LegendPosition`, `LegendValueMode` | `bool?`, `ChartLegendPosition`, `ChartLegendValueMode` | `null`, `Right`, `None` | The legend and the value or the percentage in it; `null` shows the legend |
| `TrackballMode`, `TooltipVisible`, `TooltipPinEnabled`, `EmptyText` | | `Hover`, `true`, `true`, `null` | Hovering dims the other rings while none is selected, and shows the tooltip |
| `KeyboardEnabled` | `bool` | `false` | `true` takes the keys, as in `MusselChartView` |

⚠️ `Gradient` uses a CSS `conic-gradient` in a `foreignObject`, since SVG has no sweep gradient.  

## 🕸 MusselRadarChartView

Compares several series on axes that spread from the center, one axis per item.  
`RadarSeries` are written as child components, rendered again when the chart gets parameters.  

| Name | Type | Default | Description |
|---|---|---|---|
| `Height`, `Palette` | `double`, `IReadOnlyList<string>?` | `240`, `ChartPalettes.DefaultLight` | Height in pixels and the series colors |
| `Minimum`, `Maximum` | `double?` | `null` | Value at the center and at the outer ring; `null`, or a value that is not finite, is chosen from the visible series with 0 included and nice levels, and so are both ends when `Minimum` is not below `Maximum`; values that are all 0 take 0 to 1 |
| `GridShape`, `LevelCount` | `ChartRadarGridShape`, `int` | `Polygon`, `5` | Shape of the rings and the most rings; fewer than 3 items always use circles |
| `ValueFormat`, `ValueFormatter`, `Culture` | | | Format of the levels and of the series that set neither `ValueFormat` nor `ValueFormatter`; without either, the levels keep the decimals of the interval between them |
| `LegendVisible`, `LegendPosition`, `LegendToggleEnabled` | `bool?`, `ChartLegendPosition`, `bool` | `null`, `Bottom`, `false` | `null` shows the legend for two or more series with a title; clicking an item hides or shows its series, and the last visible series stays. Hidden series show again when the toggle is turned off, when the legend is hidden, or when a series leaves the legend |
| `TrackballMode`, `TooltipVisible`, `TooltipPinEnabled`, `EmptyText` | | `Hover`, `true`, `true`, `null` | Hovering marks the axis in that direction and shows the values of every series |
| `KeyboardEnabled` | `bool` | `false` | `true` takes the keys, as in `MusselChartView` |
| `SelectionMode`, `MultiSelectEnabled`, `SelectedItem`, `SelectedItems` | `ChartSelectionMode`, `bool`, `object?`, `IReadOnlyList<RadarSelection>` | `None`, `false`, `null`, empty | `Item` selects the point within 22 pixels of a tap or a click, marks it and dims the series without a selected point; `Category` selects the axis in that direction, marks the point of every series on it and writes its name in `--mussel-primary-text`, with the item of the first visible series that has a value there and a `null` `Series`. Taps and items follow the rules of `MusselChartView` |

| `RadarSeries<TItem>` | Description |
|---|---|
| `Items`, `Category`, `Y` | Items, the name and the value; `ChartEntry` items need no delegates |
| `Title`, `Color`, `IsVisible`, `LegendVisible`, `ValueFormat`, `ValueFormatter`, `TrackItemChanges` | As in the other series |
| `Thickness`, `FillOpacity` | Line width (2) and the opacity of the fill (0.15) |

Item names become axes in the order they first appear across all the series, hidden ones included.  
Items without a name take axes by position, an item without a value is skipped and its neighbors are joined, and a name repeated in one series keeps its first value.  

## 🟩 MusselHeatmapView

Shows values as shades of color, as a matrix such as days by hours, or as a calendar of daily values with one column per week.  
The colors follow the Grafana heatmap, spread over 64 steps.  

| Name | Type | Default | Description |
|---|---|---|---|
| `Items` | `IReadOnlyList<TItem>?` | `null` | Items; `ChartEntry` items make one row without delegates |
| `Row`, `Column`, `Value` | `Func<TItem, string?>?`, `Func<TItem, string?>?`, `Func<TItem, double>?` | `null` | Row name, column name and value of a matrix; without `Row` the matrix has one row |
| `Date` | `Func<TItem, DateTime>?` | `null` | Date of a calendar |
| `TrackItemChanges` | `bool` | `true` | Draws again when an item raises `PropertyChanged`, as in the series of `MusselChartView` |
| `LayoutMode` | `ChartHeatmapLayoutMode` | `Matrix` | A `Matrix` or a `Calendar` |
| `Height` | `double` | `240` | Height in pixels |
| `Minimum`, `Maximum` | `double?` | `null` | Values at the two ends of the colors; `null`, or a value that is not finite, takes the smallest and the largest value, and so do both ends when `Minimum` is not below `Maximum`; values that differ by no more than 10^-12 of their size count as equal and take one color; an end that the values are beyond is kept with the other end 1 away, or a tenth of the end away when 1 is below its precision |
| `ColorScale` | `IReadOnlyList<string>` | `ChartPalettes.OrangesLight` | Hex colors from low to high values, two or more, with their alpha; a missing or unreadable color is gray (`#B5B3AA`); `OrangesDark` suits a dark theme |
| `CellGap` | `double` | `1` | Space after each cell |
| `ValueFormat`, `ValueFormatter`, `Culture` | | | Format of the values; without either format, the labels of the color scale keep the decimals of the interval between them, and below 1 also three significant digits (`0.00123`, `0.00235`), as the scale splits its range evenly; the week starts on the `FirstDayOfWeek` of the culture |
| `LegendVisible`, `LegendPosition` | `bool?`, `ChartLegendPosition` | `null`, `Bottom` | The color scale and its side; `null` shows it |
| `TrackballMode`, `TooltipVisible`, `TooltipPinEnabled`, `EmptyText` | | `Hover`, `true`, `true`, `null` | Hovering frames the cell and shows the tooltip |
| `KeyboardEnabled` | `bool` | `false` | `true` takes the keys, as in `MusselChartView` |
| `SelectionMode`, `MultiSelectEnabled`, `SelectedItem`, `SelectedItems` | `ChartSelectionMode`, `bool`, `TItem?`, `IReadOnlyList<TItem>` | `None`, `false`, `default`, empty | A tap or a click on a cell with a value selects its item and frames the cell; `Category` acts as `Item`. When `TItem` is a value type, bind `SelectedItems`, as the `default` of `SelectedItem` may be an item; when it is a reference type, write `TItem` to bind `SelectedItem`, as below. Taps and items follow the rules of `MusselChartView` |

Rows and columns follow the order of appearance, the first value of a cell is used and a cell without a value is drawn in `--mussel-track`. A matrix has a cell for every pair of a row name and a column name, those without a value included; when the cells are more than an `int` holds, it draws no cells and shows `EmptyText`.  
A calendar runs from the first to the last date, up to the latest 1,000 weeks, with square cells and the month above the week where it starts. The months and the dates of the tooltips use the Gregorian calendar of the culture.  

`SelectedItem` is bound to a nullable variable, so without `TItem` the compiler takes the item type as nullable too, and warns of a possible null (CS8602) in `Row`, `Column` and `Value`:

```razor
<MusselHeatmapView TItem="Access" Items="accesses" Row="x => x.Day" Column="x => x.Hour" Value="x => x.Count"
                   SelectionMode="ChartSelectionMode.Item" @bind-SelectedItem="selected" />

@code {
    private readonly List<Access> accesses = [];

    private Access? selected;

    private sealed record Access(string Day, string Hour, double Count);
}
```

## 🚥 MusselStateTimelineView

Shows how states change over time, one row per entity, like the Grafana state timeline.  
Each item is the start of a state, which lasts until the next start in its row.  

| Name | Type | Default | Description |
|---|---|---|---|
| `Items` | `IReadOnlyList<TItem>?` | `null` | Items |
| `Row`, `Start`, `End` | `Func<TItem, string?>?`, `Func<TItem, DateTime>?`, `Func<TItem, DateTime?>?` | `null` | Row name, the start and the optional end; without `Row` everything is one row; an end that is not after the start is ignored, and the state lasts until the next start of its row |
| `State` | `Func<TItem, object?>?` | `null` | Text or a number; `null`, `NaN` and infinities end the previous state |
| `TrackItemChanges` | `bool` | `true` | Draws again when an item raises `PropertyChanged`, as in the series of `MusselChartView` |
| `Height` | `double` | `240` | Height in pixels |
| `Minimum`, `Maximum` | `DateTime?` | `null` | Time range; `null` takes the first start and the last start or end, so pass the current time as `Maximum`; a `Maximum` that is not after `Minimum` fixes neither end, and an end that the states are beyond is kept with the other end a second away |
| `ValueMappings` | `IReadOnlyList<ChartValueMapping>?` | `null` | `Value` to match, `Text`, `Color` and `Level` of a state; numbers of the built-in types match as `double` (`1.5` matches `1.50m`, but `0.1` does not match `0.1f`), and other `IFormattable` values by their text in the invariant culture |
| `Thresholds` | `IReadOnlyList<ChartThreshold>?` | `null` | Steps of numeric states, named by `Label` or like `< 60` and `60+`. When some states are numbers, the legend shows the steps |
| `MergeValues` | `bool` | `true` | Merges equal states next to each other, and numbers in the same threshold step, which then do not use `ValueMappings` |
| `ShowValue`, `AlignValue` | `ChartVisibilityMode`, `ChartValueAlignment` | `Auto`, `Left` | Text on each band; `Auto` writes it where its first two characters fit |
| `RowHeight`, `FillOpacity`, `LineWidth` | `double` | `0.9`, `0.7`, `0` | Share of the height taken by the bands, the fill and the outline |
| `ValueFormat`, `ValueFormatter`, `Culture`, `TimeZone` | | | Format of numeric states and the zone of the times; as in the main chart, the times use `/` and `:`, the order of the day and the month follows the culture, and the tooltip adds the date when the view or the band crosses midnight, and the year when the view crosses a year |
| `LegendVisible`, `LegendPosition` | `bool?`, `ChartLegendPosition` | `null`, `Bottom` | The states or the threshold steps; `null` shows them |
| `TrackballMode`, `TooltipVisible`, `TooltipPinEnabled`, `EmptyText` | | `Hover`, `true`, `true`, `null` | The tooltip shows the start and the end, the state and the duration (`2h 30m`); an end beyond the range is shown as the end of the range, and the duration stops there |
| `KeyboardEnabled` | `bool` | `false` | `true` takes the keys, as in `MusselChartView` |
| `SelectionMode`, `MultiSelectEnabled`, `SelectedItem`, `SelectedItems` | `ChartSelectionMode`, `bool`, `TItem?`, `IReadOnlyList<TItem>` | `None`, `false`, `default`, empty | A tap or a click on a band selects its item and frames the band; `Category` acts as `Item`. A merged band selects its first item wherever it is tapped, has a frame while any of its items is selected, and a tap on it then clears all of them. The selection is cleared when its item leaves the data, even when the band stays. When `TItem` is a value type, bind `SelectedItems`, as the `default` of `SelectedItem` may be an item; when it is a reference type, write `TItem` to bind `SelectedItem`, as in `MusselHeatmapView`. Taps and items follow the rules of `MusselChartView` |
| `TimeRangeSelected` | `EventCallback<ChartTimeRange>` | | Reports the range of a drag across the plot or along the time labels, and of a double click in the plot, as in `MusselChartView` |

Numbers without thresholds take a green to yellow to red scale between the smallest and the largest number of their row and have no legend, and text without a mapping is green, or with thresholds in the color of the lowest step. Thresholds without a step at `-∞` get one below their first step, named like `< 60`; it and the steps with neither `Color` nor `Level` are gray (`#B5B3AA`). A lone step at `-∞` without `Label` has no name: its bands carry no text, the legend leaves it out, and the tooltip leaves the state empty.  

## 🔢 MusselStatView

A KPI tile that fills the height of its container.  

| Name | Description |
|---|---|
| `Title`, `Value`, `Unit` | Title, value and unit; `NaN` and infinities show `EmptyText` (`-` when it is not set) without the unit |
| `ValueFormat`, `ValueFormatter`, `Culture` | Format of the value; the default is the compact number |
| `PreviousValue`, `Delta`, `DeltaMode` | The change from `PreviousValue`, with a triangle: a `Percent` of the size of `PreviousValue` (default) or an `Absolute` difference. `Delta` gives the change itself (`0.05` is 5 %) and comes first. There is no delta when either value is empty or not finite, or for a `Percent` of 0 |
| `DeltaFormat`, `DeltaCaption`, `IncreaseIsGood` | Format of the delta (by default its sign with `P1`, or with the compact number for `Absolute`), the text after it, such as `vs last month`, and whether an increase is good (`true`). A good change is in `--mussel-good` and a bad one in `--mussel-critical`; one that the default format rounds to 0 is in the secondary text color without a triangle. A `Gradient` tile writes the delta in the color of its text |
| `DeltaPlacement` | `Bottom` (default) puts the delta below the value, on the left, or on the right in `Horizontal`; `Right` puts it at the right end of the row of the value, and a `Horizontal` tile puts the value halfway between its title and the delta, or at the left without a title; `Auto` takes `Bottom` in the vertical layout and `Right` in the horizontal one, as Grafana does |
| `TrendValues`, `TrendPlacement` | Trend line at the `Bottom`, in the `Background` or `None`; a value that is not finite breaks the line |
| `Thresholds` | State by value; an empty value and a value below the first threshold take the color of the tile without thresholds, `Fill` or the first color of `Palette` |
| `ValueMappings` | `Text` in place of a value equal to the number in `Value`, without the unit, and its `Color`, or that of its `Level`, before `Fill` and `Thresholds` |
| `ColorMode`, `FillMode`, `Fill`, `Palette` | `None`, `Value`, `Indicator` or `Background`, solid or gradient |
| `LayoutMode` | `Vertical` (default) stacks the title and the value; `Horizontal` puts the value and the unit at the top right; `Auto` takes `Horizontal` while the tile is at least 2.5 times as wide as it is high, as the wide layout of Grafana. An `Auto` tile takes its width and height from its container and not from its content (a CSS size container): without a height it keeps the minimum of 86 pixels, and where nothing stretches its width, as in a flex row or an inline block, it is 0 pixels wide without `flex: 1` or a width. The default stays `Vertical`, while ClamChart defaults to `Auto` |

What does not fit whole is left out. In height, the trend at the `Bottom` goes first and then the delta; a `Vertical` or `Horizontal` tile without a height grows with its content instead. In width, the row of a delta at the `Right` loses `DeltaCaption`, then the delta and then `Unit`, and a `DeltaCaption` below the value is cut with `…` before it is left out.  

## ✨ MusselSparklineView

| Name | Description |
|---|---|
| `Values`, `Kind` | Values as a `Line`, an `Area`, `Bar`s or `WinLoss`, where wins fill the upper half and losses the lower half; a value that is not finite breaks a line or an area, a point with a gap or the end of the values on both sides is not drawn, and a bar leaves its place empty |
| `Color`, `Palette`, `Thickness` | Colors and the line width |
| `NegativeColor` | Negative bars and losses; `null` is the color of the bars and `--mussel-critical` for losses |
| `Minimum`, `Maximum`, `Height` | Fixed range and the height in pixels; a value that is not finite is not fixed, a `Minimum` that is not below `Maximum` fixes neither end, and a fixed end that the values are beyond is kept with the other end a tenth of the end away, or 1 away when the end is 0; values that differ by no more than 10^-12 of their size count as equal; `Bar` widens the range to include 0, and `WinLoss` does not use it |

## 📶 MusselBarGaugeView

| Name | Description |
|---|---|
| `Items` | `ChartEntry` with a label, a value, a color, a maximum and a target; a value that is not finite shows `-` and an empty bar |
| `Minimum`, `Maximum` | Range of every item; the maximum of an item comes first when it is finite; a range that is not finite, or whose maximum is not above `Minimum`, shows `-` and an empty bar |
| `Orientation`, `Height` | `Horizontal` (default) stacks rows whose height follows `BarThickness`; `Vertical` places columns that share the width, `Height` (240) pixels high, with the value above, the name below and the bar growing upward between them, as ClamChart and Grafana do |
| `DisplayMode`, `SegmentWidth`, `BarThickness` | `Basic` or `Segmented` bars; `BarThickness` is the width of a vertical bar |
| `LabelPosition`, `ValueVisible`, `ValueMode` | Names at the `Top`, on the `Left` (one column for every bar, up to 40 % of the width) or `None`, and the value as a `Value`, a `Percent` or a `ValueOfMaximum`; a vertical gauge puts the names of `Top` and `Left` below the bars |
| `ValueFormat`, `ValueFormatter`, `Culture` | Format of the numbers |
| `SelectionMode`, `MultiSelectEnabled`, `SelectedItem`, `SelectedItems` | A tap or a click on a row, with its name, bar and value, selects its item and dims the other rows; `Category` acts as `Item`, and the space between the rows clears the selection, unless the app handles `onclick` of the view. Taps and items follow the rules of `MusselChartView` |
| `KeyboardEnabled` | `true` takes the keys while `SelectionMode` is not `None`: the arrows move over the rows, and Enter and Space select. See Keyboard |
| `TrackVisible`, `Thresholds`, `Color`, `Palette` | Track, threshold colors by percentage and the bar color; a bar below the first threshold and a `-` take the color of the item, `Color` or the first color of `Palette`; `Segmented` always draws the cells that are not lit |
| `FillMode` | `Gradient` fills a `Basic` bar with the threshold colors up to its value, each changing halfway between two thresholds, without the line at its end; `Segmented` does not use it |
| `ValueMappings` | `Text` in place of a value equal to the number in `Value`, and its `Color`, or that of its `Level`, for the whole bar instead of the thresholds |

The bar of `Basic`, its fill and the line at its end, moves to a new length over a second, as in Grafana, while `Segmented` lights its cells at once, as the LCD gauge of Grafana does. A bar does not move when it first appears, and stays still when the system asks for reduced motion (`prefers-reduced-motion: reduce`).  

## 🧰 ChartRingBuffer

| Member | Description |
|---|---|
| `ChartRingBuffer<T>(capacity)` | Keeps the latest `capacity` items; thread safe |
| `Push`, `Clear` | Adds an item, or removes every item so that charts read again |
| `Count`, `Capacity`, `Sequence`, `ToArray` | Items in the buffer, the size, the number of items pushed so far and a copy |
| `CollectionChanged` | Raised as `Reset` after each `Push` and `Clear`, on the thread that called them |

Every view watches items that implement `INotifyCollectionChanged`, such as this buffer and `ObservableCollection`, and draws again by itself when they change. Other views than `MusselChartView` read every item then. An array or a list changed in place is read again only when another one is passed or `RefreshAsync()` of the view is called, which reads all its data, watches the items again and may be called from any thread.  
Series of one chart that share a buffer read the same items, and items pushed while the chart reads show at the next update.  

## 🖼️ Export

Every view has `ExportSvgAsync(options, cancellationToken)` and `ExportImageAsync(options, cancellationToken)`, which return a `ChartExportResult`: `Content` (a `Stream` at its start that the app disposes, or `null` when nothing was exported) and `Error` (`ChartExportError.TooLarge` for an image larger than the canvas of the browser allows). A view that takes no space on the page, such as one inside `display: none`, returns neither.  
Before the browser has measured the width of the view (for `MusselStatView`, `MusselSparklineView` and `MusselBarGaugeView`, before their first interactive render) and after the view is disposed, both throw `InvalidOperationException`. An export still running when the view is disposed returns a result without `Content` and `Error`.  
The view is exported as it is shown, with the selection and the series hidden from the legend, and a chart that scrolls with all of its categories. Tooltips, the crosshair and the other marks of the pointer, and the band of a range drag are left out, the live point is drawn without its pulse, and animations, such as the length of bar gauges, are drawn at their end.  
The image has the size of the view on the page, widened by the text and marks that stick out of the view by more than a pixel, as they show on the page. For an image of a fixed size, export a view with the same settings in a container of that size.  
Classes, styles and `data-*` attributes are not exported: colors, lines and text formats are written as attributes, positions in pixels, the gradients of rings as thin arcs, and the HTML of legends, tiles and bar gauges as SVG text and shapes, so the SVG looks the same without the CSS and in apps such as Word. The language of the page goes in `xml:lang`, so a generic font such as `sans-serif` is the one of the page.  

| `ChartSvgExportOptions` | Default | Description |
|---|---|---|
| `IncludeLegend` | `true` | The legend, as a list or a table. Without it, the image is the rest of the view |
| `Background` | `Theme` | `ChartExportBackground`: `Theme` (the color behind the view on the page) or `Transparent` |
| `EmbedFonts` | `false` | Embeds the fonts the page loaded with `@font-face` and the view uses |

`ChartImageExportOptions` has the same members except `EmbedFonts` (fonts are always embedded), and also `Format` (`ChartImageFormat`: `Png` or `Jpeg`, `Png` by default), `Scale` (`1`) and `Quality` (`0.92`, JPEG only). A `Scale` that is not a finite number above 0 counts as `1`, and a `Quality` that is not a number from 0 to 1 counts as `0.92`. JPEG always uses the `Theme` background.  

## 🎨 Theme

Link `_content/MusselChart/MusselChart.css` in the page head. Colors come from CSS variables, which an app changes from any selector and in any file order. `mussel-dark` on a container or on the view itself switches to the dark values, the same class as the other Mussel libraries. A value an app sets on the element with `mussel-dark`, or on an element inside it, is used in both themes, so include `.mussel-dark` in the selector to change a dark value. A shared color set above that element, such as on `:root`, gives way to the dark values.  

These are shared with the other Mussel libraries. Their light defaults follow the look of each library, so set them on a container to give several libraries the same colors.  

| Variable | Use |
|---|---|
| `--mussel-primary-text`, `--mussel-secondary-text`, `--mussel-muted-text` | Text, axis labels, empty text, annotations without a color and the scroll bar of a chart |
| `--mussel-grid-line`, `--mussel-track` | Grid lines, legend lines, the tracks of gauges and rings, and empty cells of heatmaps |
| `--mussel-unlit` | Cells of segmented rings that are not lit |
| `--mussel-tooltip-background`, `--mussel-tooltip-border`, `--mussel-tooltip-text` | Tooltip |
| `--mussel-good`, `--mussel-warning`, `--mussel-serious`, `--mussel-critical` | Threshold lines and bands, the losses of sparklines and the deltas of tiles |
| `--mussel-font-family` | Font family |

The level colors of `MusselRadialBarView`, `MusselBarGaugeView`, `MusselStatView` and `MusselStateTimelineView` stay the dark values in both themes and do not follow these variables. Series, slices and rings beyond the palette, and every view with an empty palette, are gray (`#B5B3AA`). Shades and gradients of a color, and the text on it, are worked out from hex colors (`#RGB`, `#RGBA`, `#RRGGBB` or `#RRGGBBAA`); shades keep the alpha of the color. The text drawn on a color, that is the inside labels of `MusselPieChartView`, the data labels inside bars of `MusselChartView`, the text on the bands of `MusselStateTimelineView` and the text of a `Gradient` tile of `MusselStatView`, is white or dark by the lightness of the color, which does not count its transparency, so for translucent colors set `fill` on `.mussel-pie-label`, `.mussel-data-label` or `.mussel-timeline-text` in a global stylesheet. The text of a `Gradient` tile cannot be changed from an app, so give such a tile an opaque `Fill`. The colors of `MusselStatView` and `MusselRadialBarView`, and the marks of tooltips, are CSS colors of up to 64 characters; a color that is empty, longer, with `url(`, or with characters other than ASCII letters and digits, space and `# ( ) , . % - /` is not used: the tile and the rings take the color they would take without it, down to gray, and a tooltip shows no mark.  

## 🚧 Not supported yet

Logarithmic X axes, and animations other than the live point, the length of bar gauges and the selection.  
