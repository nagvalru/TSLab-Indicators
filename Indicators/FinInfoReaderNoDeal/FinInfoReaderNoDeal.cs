using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Daily Trade Count", "Число сделок за день из архива FinInfo")]
[HelperName("Archived Daily Trade Count", Language = Constants.En)]
[HelperName("Число сделок за день из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderNoDeal))]
[BlockHelperDescription(nameof(FinInfoReaderNoDeal), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderNoDeal), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderNoDeal : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderNoDeal.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderNoDeal.DataPath")]
    [BlockHelperDescription("FinInfoReaderNoDeal.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderNoDeal.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Use the provider's cumulative trade count for the trading day, independent of the loaded bars.
        return FidArchive.ReadValues(source, DataPath, FidArchive.NoDealOffset);
    }
}

internal static partial class FidArchive
{
    internal const int NoDealOffset = 81;
}
