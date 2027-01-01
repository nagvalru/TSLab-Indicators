using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Lowest Ask Price", "Наименьшая цена предложения из архива FinInfo")]
[HelperName("Archived Lowest Ask Price", Language = Constants.En)]
[HelperName("Наименьшая цена предложения из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderLowOffer))]
[BlockHelperDescription(nameof(FinInfoReaderLowOffer), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderLowOffer), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderLowOffer : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderLowOffer.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderLowOffer.DataPath")]
    [BlockHelperDescription("FinInfoReaderLowOffer.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderLowOffer.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Use the provider's lowest ask for the session, independent of the loaded bars.
        return FidArchive.ReadValues(source, DataPath, FidArchive.LowOfferOffset);
    }
}

internal static partial class FidArchive
{
    internal const int LowOfferOffset = 69;
}
