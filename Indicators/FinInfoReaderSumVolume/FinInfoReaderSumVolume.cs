using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Trade Turnover", "Денежный оборот из архива FinInfo")]
[HelperName("Archived Trade Turnover", Language = Constants.En)]
[HelperName("Денежный оборот из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderSumVolume))]
[BlockHelperDescription(nameof(FinInfoReaderSumVolume), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderSumVolume), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderSumVolume : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderSumVolume.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderSumVolume.DataPath")]
    [BlockHelperDescription("FinInfoReaderSumVolume.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderSumVolume.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Use the provider's monetary turnover as recorded, without currency conversion.
        return FidArchive.ReadValues(source, DataPath, FidArchive.SumVolumeOffset);
    }
}

internal static partial class FidArchive
{
    internal const int SumVolumeOffset = 129;
}
