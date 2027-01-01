using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Lower Price Limit", "Нижний лимит цены из архива FinInfo")]
[HelperName("Archived Lower Price Limit", Language = Constants.En)]
[HelperName("Нижний лимит цены из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderPriceMin))]
[BlockHelperDescription(nameof(FinInfoReaderPriceMin), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderPriceMin), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderPriceMin : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderPriceMin.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderPriceMin.DataPath")]
    [BlockHelperDescription("FinInfoReaderPriceMin.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderPriceMin.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // The exchange limit can differ from both the bar low and the lowest trade of the session.
        return FidArchive.ReadValues(source, DataPath, FidArchive.PriceMinOffset);
    }
}

internal static partial class FidArchive
{
    internal const int PriceMinOffset = 105;
}
