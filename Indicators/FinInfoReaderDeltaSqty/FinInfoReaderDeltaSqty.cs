using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Order Volume Delta", "Дельта объёма заявок из архива FinInfo")]
[HelperName("Archived Order Volume Delta", Language = Constants.En)]
[HelperName("Дельта объёма заявок из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderDeltaSqty))]
[BlockHelperDescription(nameof(FinInfoReaderDeltaSqty), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderDeltaSqty), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderDeltaSqty : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderDeltaSqty.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderDeltaSqty.DataPath")]
    [BlockHelperDescription("FinInfoReaderDeltaSqty.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderDeltaSqty.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Read both volumes from the same record, even when the timestamp occurs twice.
        return FidArchive.ReadValues(source, DataPath, FidArchive.BuySqtyOffset,
            subtractOffset: FidArchive.SellSqtyOffset);
    }
}
