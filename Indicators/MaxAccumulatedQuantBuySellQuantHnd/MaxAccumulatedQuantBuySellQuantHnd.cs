using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Кластерный анализ · TT")]
[LocalizedHandlerName("Peak Accumulated Cluster Volume", "Максимальный накопленный объём в кластере")]
[HelperName("Peak Accumulated Cluster Volume", Language = Constants.En)]
[HelperName("Максимальный накопленный объём в кластере", Language = Constants.Ru)]
[BlockDescription(nameof(MaxAccumulatedQuantBuySellQuantHnd))]
[BlockHelperDescription(nameof(MaxAccumulatedQuantBuySellQuantHnd), Constants.Ru)]
[BlockHelperDescription(nameof(MaxAccumulatedQuantBuySellQuantHnd), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(3)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Width")]
[Input(2, TemplateTypes.DOUBLE, false, "ResetPeriod")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class MaxAccumulatedQuantBuySellQuantHnd : IStreamHandler, IContextUses, IDoubleReturns
{
    public IContext Context { private get; set; } = null!;

    [HelperName("Direction", Constants.En)]
    [HelperName("Направление", Constants.Ru)]
    [BlockDescription(nameof(MaxAccumulatedQuantBuySellQuantHnd) + "." + nameof(Direction))]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantBuySellQuantHnd) + "." + nameof(Direction), Constants.Ru)]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantBuySellQuantHnd) + "." + nameof(Direction), Constants.En)]
    [HandlerParameter(true, "Unknown", NotOptimized = true)]
    public TradeDirection Direction { get; set; } = TradeDirection.Unknown;

    [HelperName("Reset on a new day", Constants.En)]
    [HelperName("Сброс в начале дня", Constants.Ru)]
    [BlockDescription(nameof(MaxAccumulatedQuantBuySellQuantHnd) + "." + nameof(NewDayReset))]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantBuySellQuantHnd) + "." + nameof(NewDayReset), Constants.Ru)]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantBuySellQuantHnd) + "." + nameof(NewDayReset), Constants.En)]
    [HandlerParameter(true, "true", NotOptimized = true)]
    public bool NewDayReset { get; set; } = true;

    [HelperName("Count in days", Constants.En)]
    [HelperName("Считать в днях", Constants.Ru)]
    [BlockDescription(nameof(MaxAccumulatedQuantBuySellQuantHnd) + "." + nameof(UseDayNotBars))]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantBuySellQuantHnd) + "." + nameof(UseDayNotBars), Constants.Ru)]
    [BlockHelperDescription(nameof(MaxAccumulatedQuantBuySellQuantHnd) + "." + nameof(UseDayNotBars), Constants.En)]
    [HandlerParameter(true, "true", NotOptimized = true)]
    public bool UseDayNotBars { get; set; } = true;

    public IList<double> Execute(ISecurity source, IList<double> widths, IList<double> resetPeriods)
        => AccumulatedClusterPeak.Calculate(Context, source, widths, resetPeriods, Direction,
            UseDayNotBars, NewDayReset, AccumulatedClusterPeak.Output.Lots);
}
