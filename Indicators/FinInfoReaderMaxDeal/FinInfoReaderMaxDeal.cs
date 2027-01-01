using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Highest Trade Price", "Максимальная цена сделки из архива FinInfo")]
[HelperName("Archived Highest Trade Price", Language = Constants.En)]
[HelperName("Максимальная цена сделки из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderMaxDeal))]
[BlockHelperDescription(nameof(FinInfoReaderMaxDeal), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderMaxDeal), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderMaxDeal : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderMaxDeal.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderMaxDeal.DataPath")]
    [BlockHelperDescription("FinInfoReaderMaxDeal.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderMaxDeal.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Use the provider's highest trade price for the session, independent of the loaded bars.
        return FidArchive.ReadValues(source, DataPath, FidArchive.MaxDealOffset);
    }
}

internal static partial class FidArchive
{
    internal const int MaxDealOffset = 73;
}
