using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Update Time", "Время обновления из архива FinInfo")]
[HelperName("Archived Update Time", Language = Constants.En)]
[HelperName("Время обновления из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderLastUpdate))]
[BlockHelperDescription(nameof(FinInfoReaderLastUpdate), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderLastUpdate), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderLastUpdate : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderLastUpdate.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderLastUpdate.DataPath")]
    [BlockHelperDescription("FinInfoReaderLastUpdate.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderLastUpdate.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return FidArchive.ReadUpdateTime(source, DataPath);
    }
}

internal static partial class FidArchive
{
    internal static double[] ReadUpdateTime(ISecurity source, string folder) =>
        ReadSeries<double>(source, folder, UpdateTimeSeconds);

    private static double UpdateTimeSeconds(ReadOnlySpan<byte> record)
    {
        // The first timestamp identifies the provider update used in bar selection.
        var utc = DateTime.FromBinary(ReadStamp(record));
        return SecondsFromTicks(TimeZoneInfo.ConvertTimeFromUtc(utc, Exchange).Ticks);
    }
}
