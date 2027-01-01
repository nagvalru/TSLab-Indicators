using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Sell Order Volume", "Объём заявок на продажу из архива FinInfo")]
[HelperName("Archived Sell Order Volume", Language = Constants.En)]
[HelperName("Объём заявок на продажу из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderSellSqty))]
[BlockHelperDescription(nameof(FinInfoReaderSellSqty), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderSellSqty), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderSellSqty : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderSellSqty.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderSellSqty.DataPath")]
    [BlockHelperDescription("FinInfoReaderSellSqty.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderSellSqty.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // SellSqty is the feed total. It can differ from the sum of visible ask levels.
        return FidArchive.ReadValues(source, DataPath, FidArchive.SellSqtyOffset);
    }
}
