using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Счета · TT")]
[LocalizedHandlerName("Daily Profit per Contract", "Прибыль за день на контракт")]
[HelperName("Daily Profit per Contract", Language = Constants.En)]
[HelperName("Прибыль за день на контракт", Language = Constants.Ru)]
[BlockDescription(nameof(WholeDayContractProfit))]
[BlockHelperDescription(nameof(WholeDayContractProfit), Constants.Ru)]
[BlockHelperDescription(nameof(WholeDayContractProfit), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class WholeDayContractProfit : IValuesHandler, IOneSourceHandler, ISecurityInputs, IDoubleReturns
{
    private readonly WholeContractProfit _total = new();

    public double Execute(ISecurity? security, int barNum)
    {
        if (barNum <= 0 || security?.Bars is not { } bars || barNum >= bars.Count)
            return 0d;

        // Only search the available prefix. The prior date may be several days ago.
        DateTime day = bars[barNum].Date.Date;
        int lo = 0, hi = barNum;
        while (lo < hi)
        {
            int mid = lo + ((hi - lo) >> 1);
            if (bars[mid].Date < day)
                lo = mid + 1;
            else
                hi = mid;
        }

        // If the history starts today, the first loaded bar is the reference.
        // Price both ends per contract, even for a position closed during the day.
        int reference = lo > 0 ? lo - 1 : 0;
        double previous = _total.Execute(security, reference);
        double current = _total.Execute(security, barNum);
        double change = current - previous;
        return double.IsFinite(change) ? change : 0d;
    }
}
