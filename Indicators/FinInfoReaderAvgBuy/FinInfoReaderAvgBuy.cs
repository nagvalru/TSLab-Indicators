using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Average Buy Order Size", "Средний объём заявки на покупку из архива FinInfo")]
[HelperName("Archived Average Buy Order Size", Language = Constants.En)]
[HelperName("Средний объём заявки на покупку из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderAvgBuy))]
[BlockHelperDescription(nameof(FinInfoReaderAvgBuy), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderAvgBuy), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderAvgBuy : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderAvgBuy.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderAvgBuy.DataPath")]
    [BlockHelperDescription("FinInfoReaderAvgBuy.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderAvgBuy.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return FidArchive.ReadValues(source, DataPath, FidArchive.BuySqtyOffset,
            divisorOffset: FidArchive.BuyCountOffset);
    }
}

internal static partial class FidArchive
{
    // BuySqty is supplied by the feed, independently of visible order book depth.
    internal const int BuySqtyOffset = 44;
}
