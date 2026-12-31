using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Cumulative Loss", "Накопленный убыток")]
[HelperName("Cumulative Loss", Language = Constants.En)]
[HelperName("Накопленный убыток", Language = Constants.Ru)]
[BlockDescription(nameof(CumulatedLoss))]
[BlockHelperDescription(nameof(CumulatedLoss), Constants.Ru)]
[BlockHelperDescription(nameof(CumulatedLoss), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class CumulatedLoss : IValuesHandler, IOneSourceHandler, ISecurityInputs, IDoubleReturns
{
    public double Execute(ISecurity source, int barNum)
    {
        if (barNum < 0 || source?.Positions is not { } positions)
            return 0;

        // A position contributes its final result once, on and after the full exit.
        // Query by bar on every call so reruns and changes of instrument cannot
        // carry losses forward from a different history.
        double loss = 0;
        foreach (var position in positions.GetClosedForBar(barNum))
        {
            if (position.ExitBarNum > barNum)
                continue;

            double profit = position.Profit();
            if (profit < 0)
                loss += profit;
        }
        return loss;
    }
}
