using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Last Trade Price for the Previous Trading Day", "Цена последней сделки предыдущего торгового дня из архива FinInfo")]
[HelperName("Archived Last Trade Price for the Previous Trading Day", Language = Constants.En)]
[HelperName("Цена последней сделки предыдущего торгового дня из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderPrevPrice))]
[BlockHelperDescription(nameof(FinInfoReaderPrevPrice), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderPrevPrice), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderPrevPrice : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderPrevPrice.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderPrevPrice.DataPath")]
    [BlockHelperDescription("FinInfoReaderPrevPrice.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderPrevPrice.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Use the last trade of the previous trading day reported by the provider, even on the first chart bar.
        return FidArchive.ReadValues(source, DataPath, FidArchive.PrevPriceOffset);
    }
}

internal static partial class FidArchive
{
    internal const int PrevPriceOffset = 93;
}
