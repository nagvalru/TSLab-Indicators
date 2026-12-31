using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Profit of the Nth Most Recently Closed Position", "Прибыль N-й закрытой позиции с конца")]
[HelperName("Profit of the Nth Most Recently Closed Position", Language = Constants.En)]
[HelperName("Прибыль N-й закрытой позиции с конца", Language = Constants.Ru)]
[BlockDescription(nameof(NLastDealProfit))]
[BlockHelperDescription(nameof(NLastDealProfit), Constants.Ru)]
[BlockHelperDescription(nameof(NLastDealProfit), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class NLastDealProfit : IValuesHandler, IOneSourceHandler, ISecurityInputs, IDoubleReturns
{
    [BlockParameterName(nameof(NLastDealProfit) + "." + nameof(N))]
    [HelperName("Position number from the end", Constants.En)]
    [HelperName("Номер позиции с конца", Constants.Ru)]
    [BlockDescription(nameof(NLastDealProfit) + "." + nameof(N))]
    [BlockHelperDescription(nameof(NLastDealProfit) + "." + nameof(N), Constants.Ru)]
    [BlockHelperDescription(nameof(NLastDealProfit) + "." + nameof(N), Constants.En)]
    [HandlerParameter(true, "1", Name = "N", EditorMin = "1", Min = "1", Step = "1", NotOptimized = true)]
    public int N { get; set; } = 1;

    public double Execute(ISecurity source, int barNum)
    {
        int rank = N;
        if (rank < 1 || barNum < 0 || source?.Positions is not { } positions)
            return 0;

        if (rank == 1)
        {
            var last = positions.GetLastPositionClosed(barNum);
            return last is not null && last.ExitBarNum >= 0 && last.ExitBarNum <= barNum
                ? last.Profit() : 0;
        }

        // Keep only the N most recent exits. Never allocate N slots up front.
        // On tied bars a later entry wins, then a later item in the closed list.
        var recent = new PriorityQueue<IPosition, (int Exit, int Entry, int Order)>();
        int order = 0;
        foreach (var position in positions.GetClosedForBar(barNum))
        {
            int exit = position.ExitBarNum;
            if (exit < 0 || exit > barNum)
                continue;

            var key = (exit, position.EntryBarNum, order++);
            if (recent.Count == rank)
                recent.EnqueueDequeue(position, key);
            else
                recent.Enqueue(position, key);
        }

        // The oldest of these N exits is the requested position.
        return recent.Count == rank ? recent.Peek().Profit() : 0;
    }
}
