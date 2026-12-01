namespace MusselChart.Internal;

using System.Globalization;
using System.Text;

internal ref struct ChartSummaryText
{
    private readonly StringBuilder builder;

    private readonly bool japanese;

    private readonly CultureInfo culture;

    private bool itemWritten;

    public ChartSummaryText(CultureInfo language, CultureInfo culture)
    {
        builder = ChartStringBuilder.Rent();
        japanese = String.Equals(language.TwoLetterISOLanguageName, "ja", StringComparison.Ordinal);
        this.culture = culture;
    }

    public void BeginSeries(string? title, int number)
    {
        if (builder.Length > 0)
        {
            builder.Append(japanese ? "。" : "; ");
        }

        itemWritten = false;
        if (!String.IsNullOrEmpty(title))
        {
            builder.Append(title).Append(japanese ? "、" : ": ");
        }
        else if (number > 0)
        {
            builder.Append(japanese ? "系列 " : "Series ").Append(culture, $"{number}").Append(japanese ? "、" : ": ");
        }
    }

    public void AddCount(int count)
    {
        BeginItem();
        builder.Append(culture, $"{count}").Append(japanese ? " 点" : count == 1 ? " point" : " points");
    }

    public void AddMaximum(string value, string position) => AddValue(japanese ? "最大" : "max", value, position);

    public void AddMinimum(string value, string position) => AddValue(japanese ? "最小" : "min", value, position);

    public readonly string? Build()
    {
        var text = ChartStringBuilder.ToStringAndReturn(builder);
        return text.Length > 0 ? text : null;
    }

    private void AddValue(string word, string value, string position)
    {
        BeginItem();
        builder.Append(word).Append(' ').Append(value).Append(japanese ? "（" : " (").Append(position).Append(japanese ? "）" : ")");
    }

    private void BeginItem()
    {
        if (itemWritten)
        {
            builder.Append(japanese ? "、" : ", ");
        }

        itemWritten = true;
    }
}
