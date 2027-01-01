using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Session Open", "Цена открытия сессии из архива FinInfo")]
[HelperName("Archived Session Open", Language = Constants.En)]
[HelperName("Цена открытия сессии из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderOpenPrice))]
[BlockHelperDescription(nameof(FinInfoReaderOpenPrice), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderOpenPrice), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderOpenPrice : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderOpenPrice.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderOpenPrice.DataPath")]
    [BlockHelperDescription("FinInfoReaderOpenPrice.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderOpenPrice.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Use the session open reported by the provider, even when the chart starts mid-session.
        return FidArchive.ReadValues(source, DataPath, FidArchive.OpenPriceOffset);
    }
}

internal static partial class FidArchive
{
    internal const int OpenPriceOffset = 89;
}
