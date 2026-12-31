using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Profit of the Last Closed Position by Entry Name", "Прибыль последней закрытой позиции по имени")]
[HelperName("Profit of the Last Closed Position by Entry Name", Language = Constants.En)]
[HelperName("Прибыль последней закрытой позиции по имени", Language = Constants.Ru)]
[BlockDescription(nameof(LastClosedNamedPositionProfit))]
[BlockHelperDescription(nameof(LastClosedNamedPositionProfit), Constants.Ru)]
[BlockHelperDescription(nameof(LastClosedNamedPositionProfit), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class LastClosedNamedPositionProfit : IValuesHandler, IOneSourceHandler, ISecurityInputs, IDoubleReturns
{
    [BlockParameterName(nameof(LastClosedNamedPositionProfit) + "." + nameof(Name))]
    [HelperName("Entry block name", Constants.En)]
    [HelperName("Имя блока открытия", Constants.Ru)]
    [BlockDescription(nameof(LastClosedNamedPositionProfit) + "." + nameof(Name))]
    [BlockHelperDescription(nameof(LastClosedNamedPositionProfit) + "." + nameof(Name), Constants.Ru)]
    [BlockHelperDescription(nameof(LastClosedNamedPositionProfit) + "." + nameof(Name), Constants.En)]
    [HandlerParameter(true, "", Name = "Name", NotOptimized = true)]
    public string Name { get; set; } = "";

    public double Execute(ISecurity source, int barNum)
    {
        if (barNum < 0 || source?.Positions is not { } positions)
            return 0;

        IPosition? latest = null;
        int lastExit = -1;
        foreach (var position in positions.GetClosedForBar(barNum))
        {
            int exit = position.ExitBarNum;
            if (exit < 0 || exit > barNum || exit < lastExit ||
                !string.Equals(position.EntrySignalName, Name, System.StringComparison.Ordinal))
                continue;

            // Prefer a later entry on a shared exit bar. For an exact tie, keep the later list item.
            if (exit == lastExit && position.EntryBarNum < latest!.EntryBarNum)
                continue;

            latest = position;
            lastExit = exit;
        }

        return latest?.Profit() ?? 0;
    }
}
