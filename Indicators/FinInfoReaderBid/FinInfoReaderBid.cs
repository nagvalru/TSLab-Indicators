using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Best Bid Price", "Лучшая цена покупки из архива FinInfo")]
[HelperName("Archived Best Bid Price", Language = Constants.En)]
[HelperName("Лучшая цена покупки из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderBid))]
[BlockHelperDescription(nameof(FinInfoReaderBid), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderBid), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderBid : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderBid.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderBid.DataPath")]
    [BlockHelperDescription("FinInfoReaderBid.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderBid.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return FidArchive.ReadValues(source, DataPath, FidArchive.BidOffset);
    }
}

internal static partial class FidArchive
{
    // The bid follows Ask and AvgPrice in a v4 record.
    internal const int BidOffset = 32;
}
