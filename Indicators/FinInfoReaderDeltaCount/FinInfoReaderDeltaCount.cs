using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Order Count Delta", "Дельта заявок из архива FinInfo")]
[HelperName("Archived Order Count Delta", Language = Constants.En)]
[HelperName("Дельта заявок из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderDeltaCount))]
[BlockHelperDescription(nameof(FinInfoReaderDeltaCount), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderDeltaCount), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderDeltaCount : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderDeltaCount.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderDeltaCount.DataPath")]
    [BlockHelperDescription("FinInfoReaderDeltaCount.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderDeltaCount.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Read both counts from the same record, even when the timestamp occurs twice.
        return FidArchive.ReadValues(source, DataPath, FidArchive.BuyCountOffset,
            subtractOffset: FidArchive.SellCountOffset);
    }
}
