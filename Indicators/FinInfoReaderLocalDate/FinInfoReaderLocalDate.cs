using System.Buffers.Binary;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("FinInfo Snapshot Recording Time", "Время записи снимка FinInfo")]
[HelperName("FinInfo Snapshot Recording Time", Language = Constants.En)]
[HelperName("Время записи снимка FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderLocalDate))]
[BlockHelperDescription(nameof(FinInfoReaderLocalDate), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderLocalDate), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderLocalDate : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderLocalDate.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderLocalDate.DataPath")]
    [BlockHelperDescription("FinInfoReaderLocalDate.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderLocalDate.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return FidArchive.ReadSnapshotTime(source, DataPath);
    }
}

internal static partial class FidArchive
{
    internal static double[] ReadSnapshotTime(ISecurity source, string folder) =>
        ReadSeries<double>(source, folder, SnapshotTimeSeconds);

    private static double SnapshotTimeSeconds(ReadOnlySpan<byte> record)
    {
        // ReadSeries selects by LastUpdate. LocalDate is the computer clock at capture.
        long raw = BinaryPrimitives.ReadInt64LittleEndian(record[sizeof(long)..]);
        if (raw == 0) return 0;
        var utc = DateTime.FromBinary(raw);
        if (utc.Kind != DateTimeKind.Utc)
            throw new InvalidDataException("Expected a UTC recording time in the .fid file.");
        if (utc.Ticks == 0) return 0;
        return SecondsFromTicks(TimeZoneInfo.ConvertTimeFromUtc(utc, Exchange).Ticks);
    }
}
