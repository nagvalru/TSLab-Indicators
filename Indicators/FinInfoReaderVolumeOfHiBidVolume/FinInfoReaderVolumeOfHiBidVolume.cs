using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Largest Bid Size", "Наибольший объём заявок на покупку из архива FinInfo")]
[HelperName("Archived Largest Bid Size", Language = Constants.En)]
[HelperName("Наибольший объём заявок на покупку из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderVolumeOfHiBidVolume))]
[BlockHelperDescription(nameof(FinInfoReaderVolumeOfHiBidVolume), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderVolumeOfHiBidVolume), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderVolumeOfHiBidVolume : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderVolumeOfHiBidVolume.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderVolumeOfHiBidVolume.DataPath")]
    [BlockHelperDescription("FinInfoReaderVolumeOfHiBidVolume.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderVolumeOfHiBidVolume.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // VolumeOfHiBidVolume holds the largest quantity at a single bid price.
        return FidArchive.ReadValues(source, DataPath, FidArchive.VolumeOfHiBidVolumeOffset);
    }
}

internal static partial class FidArchive
{
    internal const int VolumeOfHiBidVolumeOffset = 161;
}
