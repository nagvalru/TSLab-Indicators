using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Total Ask Volume", "Суммарный объём заявок на продажу из архива FinInfo")]
[HelperName("Archived Total Ask Volume", Language = Constants.En)]
[HelperName("Суммарный объём заявок на продажу из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderAllAskVolume))]
[BlockHelperDescription(nameof(FinInfoReaderAllAskVolume), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderAllAskVolume), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderAllAskVolume : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderAllAskVolume.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderAllAskVolume.DataPath")]
    [BlockHelperDescription("FinInfoReaderAllAskVolume.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderAllAskVolume.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return FidArchive.ReadValues(source, DataPath, FidArchive.AllAskVolumeOffset);
    }
}

internal static partial class FidArchive
{
    // Version 4 stores the sum over all ask levels as a Single, followed by
    // total bid volume. It is distinct from SellCount, SellSqty and best ask size.
    internal const int AllAskVolumeOffset = 165;
}
