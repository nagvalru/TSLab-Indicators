using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Total Order Book Volume", "Суммарный объём заявок в стакане из архива FinInfo")]
[HelperName("Archived Total Order Book Volume", Language = Constants.En)]
[HelperName("Суммарный объём заявок в стакане из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderAllDomVolume))]
[BlockHelperDescription(nameof(FinInfoReaderAllDomVolume), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderAllDomVolume), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderAllDomVolume : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderAllDomVolume.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderAllDomVolume.DataPath")]
    [BlockHelperDescription("FinInfoReaderAllDomVolume.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderAllDomVolume.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // The v4 archive stores the two sides separately. Read both from one snapshot.
        return FidArchive.ReadValues(source, DataPath, FidArchive.AllBidVolumeOffset, FidArchive.AllAskVolumeOffset);
    }
}
