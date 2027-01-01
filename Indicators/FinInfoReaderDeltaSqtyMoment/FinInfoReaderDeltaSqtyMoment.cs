using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Change in Archived Order Volume Delta", "Изменение дельты объёма заявок из архива FinInfo")]
[HelperName("Change in Archived Order Volume Delta", Language = Constants.En)]
[HelperName("Изменение дельты объёма заявок из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderDeltaSqtyMoment))]
[BlockHelperDescription(nameof(FinInfoReaderDeltaSqtyMoment), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderDeltaSqtyMoment), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderDeltaSqtyMoment : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderDeltaSqtyMoment.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderDeltaSqtyMoment.DataPath")]
    [BlockHelperDescription("FinInfoReaderDeltaSqtyMoment.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderDeltaSqtyMoment.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    [BlockParameterName("FinInfoReaderDeltaSqtyMoment.Period")]
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription("FinInfoReaderDeltaSqtyMoment.Period")]
    [BlockHelperDescription("FinInfoReaderDeltaSqtyMoment.Period", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderDeltaSqtyMoment.Period", Constants.En)]
    [HandlerParameter(true, "1", Min = "1", Max = "10", Step = "1", EditorMin = "1", EditorMax = "10")]
    public int Period { get; set; } = 1;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Period;
        if (period is < 1 or > 10)
            throw new ArgumentOutOfRangeException(nameof(Period));

        // Read both volumes once per snapshot. Work backwards to keep earlier deltas intact.
        var delta = FidArchive.ReadValues(source, DataPath, FidArchive.BuySqtyOffset,
            subtractOffset: FidArchive.SellSqtyOffset);
        for (int i = delta.Length - 1; i >= 0; --i)
            delta[i] -= delta[Math.Max(0, i - period)];
        return delta;
    }
}
