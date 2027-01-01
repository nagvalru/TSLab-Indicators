using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Lowest Trade Price", "Минимальная цена сделки из архива FinInfo")]
[HelperName("Archived Lowest Trade Price", Language = Constants.En)]
[HelperName("Минимальная цена сделки из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderMinDeal))]
[BlockHelperDescription(nameof(FinInfoReaderMinDeal), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderMinDeal), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderMinDeal : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderMinDeal.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderMinDeal.DataPath")]
    [BlockHelperDescription("FinInfoReaderMinDeal.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderMinDeal.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Use the provider's lowest trade price for the session, independent of the loaded bars.
        return FidArchive.ReadValues(source, DataPath, FidArchive.MinDealOffset);
    }
}

internal static partial class FidArchive
{
    internal const int MinDealOffset = 77;
}
