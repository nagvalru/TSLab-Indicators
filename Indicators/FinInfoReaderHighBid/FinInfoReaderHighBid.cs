using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Highest Bid Price", "Наибольшая цена спроса из архива FinInfo")]
[HelperName("Archived Highest Bid Price", Language = Constants.En)]
[HelperName("Наибольшая цена спроса из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderHighBid))]
[BlockHelperDescription(nameof(FinInfoReaderHighBid), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderHighBid), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderHighBid : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderHighBid.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderHighBid.DataPath")]
    [BlockHelperDescription("FinInfoReaderHighBid.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderHighBid.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Use the session high supplied in the snapshot, independent of the loaded bars.
        return FidArchive.ReadValues(source, DataPath, FidArchive.HighBidOffset);
    }
}

internal static partial class FidArchive
{
    internal const int HighBidOffset = 60;
}
