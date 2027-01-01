using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Price Change", "Изменение цены из архива FinInfo")]
[HelperName("Archived Price Change", Language = Constants.En)]
[HelperName("Изменение цены из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderChange))]
[BlockHelperDescription(nameof(FinInfoReaderChange), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderChange), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderChange : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderChange.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderChange.DataPath")]
    [BlockHelperDescription("FinInfoReaderChange.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderChange.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Keep the signed price change supplied by the feed, including negative values.
        return FidArchive.ReadValues(source, DataPath, FidArchive.ChangeOffset);
    }
}

internal static partial class FidArchive
{
    internal const int ChangeOffset = 48;
}
