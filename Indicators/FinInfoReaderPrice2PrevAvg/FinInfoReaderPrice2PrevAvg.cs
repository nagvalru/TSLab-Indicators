using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Last Trade Price Relative to the Previous Day’s Valuation", "Цена последней сделки относительно оценки предыдущего дня из архива FinInfo")]
[HelperName("Archived Last Trade Price Relative to the Previous Day’s Valuation", Language = Constants.En)]
[HelperName("Цена последней сделки относительно оценки предыдущего дня из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderPrice2PrevAvg))]
[BlockHelperDescription(nameof(FinInfoReaderPrice2PrevAvg), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderPrice2PrevAvg), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderPrice2PrevAvg : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderPrice2PrevAvg.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderPrice2PrevAvg.DataPath")]
    [BlockHelperDescription("FinInfoReaderPrice2PrevAvg.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderPrice2PrevAvg.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Read the provider's value directly. The archive does not define a universal unit or conversion.
        return FidArchive.ReadValues(source, DataPath, FidArchive.Price2PrevAvgOffset);
    }
}

internal static partial class FidArchive
{
    internal const int Price2PrevAvgOffset = 97;
}
