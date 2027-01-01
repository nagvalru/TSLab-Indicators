using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Best Bid Size", "Объём по лучшей цене покупки из архива FinInfo")]
[HelperName("Archived Best Bid Size", Language = Constants.En)]
[HelperName("Объём по лучшей цене покупки из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderBidVolume))]
[BlockHelperDescription(nameof(FinInfoReaderBidVolume), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderBidVolume), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderBidVolume : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderBidVolume.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderBidVolume.DataPath")]
    [BlockHelperDescription("FinInfoReaderBidVolume.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderBidVolume.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return FidArchive.ReadValues(source, DataPath, FidArchive.BidVolumeOffset);
    }
}

internal static partial class FidArchive
{
    // Size of the first buy level in a version 4 snapshot, distinct from AllBidVolume.
    internal const int BidVolumeOffset = 145;
}
