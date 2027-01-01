using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Best Ask Price", "Лучшая цена продажи из архива FinInfo")]
[HelperName("Archived Best Ask Price", Language = Constants.En)]
[HelperName("Лучшая цена продажи из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderAsk))]
[BlockHelperDescription(nameof(FinInfoReaderAsk), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderAsk), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderAsk : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderAsk.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderAsk.DataPath")]
    [BlockHelperDescription("FinInfoReaderAsk.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderAsk.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return FidArchive.ReadValues(source, DataPath, FidArchive.AskOffset);
    }
}

internal static partial class FidArchive
{
    // First price after the three timestamps in a v4 record.
    internal const int AskOffset = 24;
}
