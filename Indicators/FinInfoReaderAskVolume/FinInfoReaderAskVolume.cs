using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Best Ask Size", "Объём по лучшей цене продажи из архива FinInfo")]
[HelperName("Archived Best Ask Size", Language = Constants.En)]
[HelperName("Объём по лучшей цене продажи из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderAskVolume))]
[BlockHelperDescription(nameof(FinInfoReaderAskVolume), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderAskVolume), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderAskVolume : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderAskVolume.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderAskVolume.DataPath")]
    [BlockHelperDescription("FinInfoReaderAskVolume.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderAskVolume.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return FidArchive.ReadValues(source, DataPath, FidArchive.AskVolumeOffset);
    }
}

internal static partial class FidArchive
{
    // Size of the first sell level in a version 4 snapshot, distinct from AllAskVolume.
    internal const int AskVolumeOffset = 141;
}
