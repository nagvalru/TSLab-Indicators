using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Change in Archived Order Count Delta", "Изменение дельты заявок из архива FinInfo")]
[HelperName("Change in Archived Order Count Delta", Language = Constants.En)]
[HelperName("Изменение дельты заявок из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderDeltaCountMoment))]
[BlockHelperDescription(nameof(FinInfoReaderDeltaCountMoment), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderDeltaCountMoment), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderDeltaCountMoment : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderDeltaCountMoment.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderDeltaCountMoment.DataPath")]
    [BlockHelperDescription("FinInfoReaderDeltaCountMoment.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderDeltaCountMoment.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    [BlockParameterName("FinInfoReaderDeltaCountMoment.Period")]
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription("FinInfoReaderDeltaCountMoment.Period")]
    [BlockHelperDescription("FinInfoReaderDeltaCountMoment.Period", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderDeltaCountMoment.Period", Constants.En)]
    [HandlerParameter(true, "1", Min = "1", Max = "10", Step = "1", EditorMin = "1", EditorMax = "10")]
    public int Period { get; set; } = 1;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Period;
        if (period is < 1 or > 10)
            throw new ArgumentOutOfRangeException(nameof(Period));

        // Read both counts once per snapshot. Work backwards to keep earlier deltas intact.
        var delta = FidArchive.ReadValues(source, DataPath, FidArchive.BuyCountOffset,
            subtractOffset: FidArchive.SellCountOffset);
        for (int i = delta.Length - 1; i >= 0; --i)
            delta[i] -= delta[Math.Max(0, i - period)];
        return delta;
    }
}
