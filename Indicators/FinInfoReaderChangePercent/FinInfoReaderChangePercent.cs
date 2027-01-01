using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Percentage Price Change", "Изменение цены в процентах из архива FinInfo")]
[HelperName("Archived Percentage Price Change", Language = Constants.En)]
[HelperName("Изменение цены в процентах из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderChangePercent))]
[BlockHelperDescription(nameof(FinInfoReaderChangePercent), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderChangePercent), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderChangePercent : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderChangePercent.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderChangePercent.DataPath")]
    [BlockHelperDescription("FinInfoReaderChangePercent.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderChangePercent.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // ChangePercent is already in percent. Keep its sign and scale.
        return FidArchive.ReadValues(source, DataPath, FidArchive.ChangePercentOffset);
    }
}

internal static partial class FidArchive
{
    internal const int ChangePercentOffset = 52;
}
