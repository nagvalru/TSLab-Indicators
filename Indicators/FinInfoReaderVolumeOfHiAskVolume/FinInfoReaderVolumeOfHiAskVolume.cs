using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Largest Ask Size", "Наибольший объём заявок на продажу из архива FinInfo")]
[HelperName("Archived Largest Ask Size", Language = Constants.En)]
[HelperName("Наибольший объём заявок на продажу из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderVolumeOfHiAskVolume))]
[BlockHelperDescription(nameof(FinInfoReaderVolumeOfHiAskVolume), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderVolumeOfHiAskVolume), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderVolumeOfHiAskVolume : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderVolumeOfHiAskVolume.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderVolumeOfHiAskVolume.DataPath")]
    [BlockHelperDescription("FinInfoReaderVolumeOfHiAskVolume.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderVolumeOfHiAskVolume.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // VolumeOfHiAskVolume holds the largest quantity at a single ask price.
        return FidArchive.ReadValues(source, DataPath, FidArchive.VolumeOfHiAskVolumeOffset);
    }
}

internal static partial class FidArchive
{
    internal const int VolumeOfHiAskVolumeOffset = 157;
}
