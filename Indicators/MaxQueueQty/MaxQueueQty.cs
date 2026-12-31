using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Price of the Largest Order Book Level", "Цена уровня с наибольшим объёмом заявок")]
[HelperName("Price of the Largest Order Book Level", Language = Constants.En)]
[HelperName("Цена уровня с наибольшим объёмом заявок", Language = Constants.Ru)]
[BlockDescription(nameof(MaxQueueQty))]
[BlockHelperDescription(nameof(MaxQueueQty), Constants.Ru)]
[BlockHelperDescription(nameof(MaxQueueQty), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class MaxQueueQty : IBar2DoubleHandler
{
    private int _rowCount = 10;

    [HelperName("Use asks", Constants.En)]
    [HelperName("Заявки на продажу", Constants.Ru)]
    [BlockDescription(nameof(MaxQueueQty) + "." + nameof(AskZone))]
    [BlockHelperDescription(nameof(MaxQueueQty) + "." + nameof(AskZone), Constants.Ru)]
    [BlockHelperDescription(nameof(MaxQueueQty) + "." + nameof(AskZone), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true)]
    public bool AskZone { get; set; }

    [HelperName("Number of levels", Constants.En)]
    [HelperName("Число строк", Constants.Ru)]
    [BlockDescription(nameof(MaxQueueQty) + "." + nameof(RowCount))]
    [BlockHelperDescription(nameof(MaxQueueQty) + "." + nameof(RowCount), Constants.Ru)]
    [BlockHelperDescription(nameof(MaxQueueQty) + "." + nameof(RowCount), Constants.En)]
    [HandlerParameter(true, "10", Min = "1", EditorMin = "1", Step = "1", NotOptimized = true)]
    public int RowCount
    {
        get => _rowCount;
        set
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _rowCount = value;
        }
    }

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int count = source.Bars.Count;
        if (count == 0) return Array.Empty<double>();

        // Request the latest snapshot once. This line is not a history of price levels.
        var book = AskZone ? source.GetSellQueue(count - 1) : source.GetBuyQueue(count - 1);
        var result = new double[count];
        if (book is null) return result;
        int limit = Math.Min(RowCount, book.Count);
        double largest = 0, price = 0;
        for (int i = 0; i < limit; i++)
        {
            var level = book[i];
            double volume = level.Quantity;
            // Keep the first level on a tie, even when two quantities are very close.
            if (!(volume > largest) || !double.IsFinite(volume) || !double.IsFinite(level.Price))
                continue;
            largest = volume;
            price = level.Price;
        }
        Array.Fill(result, price);
        return result;
    }
}
