using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Theoretical Option Price", "Теоретическая цена опциона из архива FinInfo")]
[HelperName("Archived Theoretical Option Price", Language = Constants.En)]
[HelperName("Теоретическая цена опциона из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderTheoreticPrice))]
[BlockHelperDescription(nameof(FinInfoReaderTheoreticPrice), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderTheoreticPrice), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderTheoreticPrice : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderTheoreticPrice.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderTheoreticPrice.DataPath")]
    [BlockHelperDescription("FinInfoReaderTheoreticPrice.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderTheoreticPrice.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Use the provider's theoretical option price, independent of last trade and volatility.
        return FidArchive.ReadValues(source, DataPath, FidArchive.TheoreticalPriceOffset);
    }
}

internal static partial class FidArchive
{
    internal const int TheoreticalPriceOffset = 133;
}
