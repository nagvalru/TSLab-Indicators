using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Total Bid Volume", "Суммарный объём заявок на покупку из архива FinInfo")]
[HelperName("Archived Total Bid Volume", Language = Constants.En)]
[HelperName("Суммарный объём заявок на покупку из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderAllBidVolume))]
[BlockHelperDescription(nameof(FinInfoReaderAllBidVolume), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderAllBidVolume), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderAllBidVolume : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderAllBidVolume.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderAllBidVolume.DataPath")]
    [BlockHelperDescription("FinInfoReaderAllBidVolume.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderAllBidVolume.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return FidArchive.ReadValues(source, DataPath, FidArchive.AllBidVolumeOffset);
    }
}

internal static partial class FidArchive
{
    // AllBidVolume is the final Single of a v4 record. It includes every bid level.
    internal const int AllBidVolumeOffset = 169;
}
