using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Last Trade Price", "Цена последней сделки из архива FinInfo")]
[HelperName("Archived Last Trade Price", Language = Constants.En)]
[HelperName("Цена последней сделки из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderLastPrice))]
[BlockHelperDescription(nameof(FinInfoReaderLastPrice), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderLastPrice), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderLastPrice : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderLastPrice.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderLastPrice.DataPath")]
    [BlockHelperDescription("FinInfoReaderLastPrice.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderLastPrice.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Use the provider's last trade, not the bar close or the archived ClosePrice.
        return FidArchive.ReadValues(source, DataPath, FidArchive.LastPriceOffset);
    }
}

internal static partial class FidArchive
{
    internal const int LastPriceOffset = 65;
}
