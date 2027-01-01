using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Average Price", "Средняя цена из архива FinInfo")]
[HelperName("Archived Average Price", Language = Constants.En)]
[HelperName("Средняя цена из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderAvgPrice))]
[BlockHelperDescription(nameof(FinInfoReaderAvgPrice), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderAvgPrice), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderAvgPrice : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderAvgPrice.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderAvgPrice.DataPath")]
    [BlockHelperDescription("FinInfoReaderAvgPrice.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderAvgPrice.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return FidArchive.ReadValues(source, DataPath, FidArchive.AvgPriceOffset);
    }
}

internal static partial class FidArchive
{
    // Average price supplied in FinInfo, between Ask and Bid in a v4 record.
    internal const int AvgPriceOffset = 28;
}
