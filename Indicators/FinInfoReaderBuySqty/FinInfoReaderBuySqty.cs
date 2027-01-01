using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Buy Order Volume", "Объём заявок на покупку из архива FinInfo")]
[HelperName("Archived Buy Order Volume", Language = Constants.En)]
[HelperName("Объём заявок на покупку из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderBuySqty))]
[BlockHelperDescription(nameof(FinInfoReaderBuySqty), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderBuySqty), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderBuySqty : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderBuySqty.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderBuySqty.DataPath")]
    [BlockHelperDescription("FinInfoReaderBuySqty.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderBuySqty.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // The feed reports BuySqty independently of the visible bid levels.
        return FidArchive.ReadValues(source, DataPath, FidArchive.BuySqtyOffset);
    }
}
