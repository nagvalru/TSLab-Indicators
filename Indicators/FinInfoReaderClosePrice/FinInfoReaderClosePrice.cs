using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Closing Price", "Цена закрытия из архива FinInfo")]
[HelperName("Archived Closing Price", Language = Constants.En)]
[HelperName("Цена закрытия из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderClosePrice))]
[BlockHelperDescription(nameof(FinInfoReaderClosePrice), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderClosePrice), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderClosePrice : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderClosePrice.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderClosePrice.DataPath")]
    [BlockHelperDescription("FinInfoReaderClosePrice.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderClosePrice.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Read the provider's closing price, which can differ from the bar close.
        return FidArchive.ReadValues(source, DataPath, FidArchive.ClosePriceOffset);
    }
}

internal static partial class FidArchive
{
    internal const int ClosePriceOffset = 56;
}
