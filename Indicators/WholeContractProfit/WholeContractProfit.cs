using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Счета · TT")]
[LocalizedHandlerName("Total Profit per Contract", "Вся прибыль на контракт")]
[HelperName("Total Profit per Contract", Language = Constants.En)]
[HelperName("Вся прибыль на контракт", Language = Constants.Ru)]
[BlockDescription(nameof(WholeContractProfit))]
[BlockHelperDescription(nameof(WholeContractProfit), Constants.Ru)]
[BlockHelperDescription(nameof(WholeContractProfit), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class WholeContractProfit : IValuesHandler, IOneSourceHandler, ISecurityInputs, IDoubleReturns
{
    private readonly PositionProfitPerContract _perContract = new();

    public double Execute(ISecurity? security, int barNum)
    {
        if (barNum < 0 || security?.Positions is not { } positions)
            return 0d;

        // A position that closes later still contributes only its open part here.
        // Recompute for this bar so repeats and changes in history cannot double count exits.
        double sum = 0, correction = 0;
        foreach (var position in positions.GetClosedOrActiveForBar(barNum))
        {
            double value = _perContract.Execute(position, barNum);
            // Keep small results when large gains and losses cancel each other.
            double next = sum + value;
            correction += Math.Abs(sum) >= Math.Abs(value)
                ? (sum - next) + value
                : (value - next) + sum;
            sum = next;
        }
        double result = sum + correction;
        return double.IsFinite(result) ? result : 0d;
    }
}
