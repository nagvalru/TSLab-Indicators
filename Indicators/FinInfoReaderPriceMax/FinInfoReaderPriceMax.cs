using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Upper Price Limit", "Верхний лимит цены из архива FinInfo")]
[HelperName("Archived Upper Price Limit", Language = Constants.En)]
[HelperName("Верхний лимит цены из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderPriceMax))]
[BlockHelperDescription(nameof(FinInfoReaderPriceMax), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderPriceMax), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderPriceMax : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderPriceMax.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderPriceMax.DataPath")]
    [BlockHelperDescription("FinInfoReaderPriceMax.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderPriceMax.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // The exchange limit can differ from both the bar high and the highest trade of the session.
        return FidArchive.ReadValues(source, DataPath, FidArchive.PriceMaxOffset);
    }
}

internal static partial class FidArchive
{
    internal const int PriceMaxOffset = 101;
}
