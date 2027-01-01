using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Average Sell Order Size", "Средний объём заявки на продажу из архива FinInfo")]
[HelperName("Archived Average Sell Order Size", Language = Constants.En)]
[HelperName("Средний объём заявки на продажу из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderAvgSell))]
[BlockHelperDescription(nameof(FinInfoReaderAvgSell), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderAvgSell), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderAvgSell : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderAvgSell.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderAvgSell.DataPath")]
    [BlockHelperDescription("FinInfoReaderAvgSell.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderAvgSell.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return FidArchive.ReadValues(source, DataPath, FidArchive.SellSqtyOffset,
            divisorOffset: FidArchive.SellCountOffset);
    }
}

internal static partial class FidArchive
{
    // SellSqty is supplied by the feed, independently of visible order book depth.
    internal const int SellSqtyOffset = 117;
}
