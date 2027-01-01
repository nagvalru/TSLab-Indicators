using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Order Book Volume Delta", "Дельта объёма в стакане из архива FinInfo")]
[HelperName("Archived Order Book Volume Delta", Language = Constants.En)]
[HelperName("Дельта объёма в стакане из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderDeltaVolume))]
[BlockHelperDescription(nameof(FinInfoReaderDeltaVolume), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderDeltaVolume), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderDeltaVolume : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderDeltaVolume.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderDeltaVolume.DataPath")]
    [BlockHelperDescription("FinInfoReaderDeltaVolume.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderDeltaVolume.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Read both volumes from the same record, even when the timestamp occurs twice.
        return FidArchive.ReadValues(source, DataPath, FidArchive.AllAskVolumeOffset,
            subtractOffset: FidArchive.AllBidVolumeOffset);
    }
}
