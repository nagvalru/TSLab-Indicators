using System.Buffers.Binary;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Служебные элементы · TT")]
[LocalizedHandlerName("Archived Buy Order Count", "Число заявок на покупку из архива FinInfo")]
[HelperName("Archived Buy Order Count", Language = Constants.En)]
[HelperName("Число заявок на покупку из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderBuyCount))]
[BlockHelperDescription(nameof(FinInfoReaderBuyCount), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderBuyCount), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderBuyCount : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderBuyCount.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderBuyCount.DataPath")]
    [BlockHelperDescription("FinInfoReaderBuyCount.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderBuyCount.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return FidArchive.ReadValues(source, DataPath, FidArchive.BuyCountOffset);
    }
}

internal static partial class FidArchive
{
    // FinInfo timestamps and bars use Moscow wall time. Time bars are half-open.
    // Tick counts do not measure elapsed time. Use only the timestamp supplied by the bar.
    private static long Cutoff(DateTime date, TimeSpan span)
    {
        DateTime end = span == TimeSpan.Zero ? date : date.Add(span).AddTicks(-1);
        return Stamp(end);
    }

    private static long ReadStamp(ReadOnlySpan<byte> record)
    {
        long binary = BinaryPrimitives.ReadInt64LittleEndian(record);
        if (DateTime.FromBinary(binary).Kind != DateTimeKind.Utc)
            throw new InvalidDataException("Expected a UTC timestamp in the .fid file.");
        return binary;
    }

    private static double SecondsFromTicks(long ticks)
    {
        // Converting the full tick count to double first can shift the result by one ULP.
        long seconds = Math.DivRem(ticks, TimeSpan.TicksPerSecond, out long fraction);
        return seconds + fraction / (double)TimeSpan.TicksPerSecond;
    }

    // Seek once to the last snapshot available for the first bar, including ties.
    private static long StartIndex(FileStream file, long count, long limit)
    {
        Span<byte> stamp = stackalloc byte[sizeof(long)];
        long lo = 0, hi = count;
        while (lo < hi)
        {
            long mid = lo + (hi - lo) / 2;
            file.Position = 1 + mid * RecordSize;
            file.ReadExactly(stamp);
            if (ReadStamp(stamp) <= limit) lo = mid + 1;
            else hi = mid;
        }
        return Math.Max(0, lo - 1);
    }

    internal static double[] ReadValues(ISecurity source, string folder, int offset, int? addOffset = null,
        int? divisorOffset = null, int? subtractOffset = null)
    {
        return ReadSeries<double>(source, folder, ReadNumber);

        double ReadNumber(ReadOnlySpan<byte> record)
        {
            double value = BinaryPrimitives.ReadSingleLittleEndian(record[offset..]);
            // Accumulate in double so a small order is not lost to Single rounding.
            if (addOffset is int other)
                value += BinaryPrimitives.ReadSingleLittleEndian(record[other..]);
            if (subtractOffset is int subtrahend)
                value -= BinaryPrimitives.ReadSingleLittleEndian(record[subtrahend..]);
            if (divisorOffset is int divisor)
            {
                // Select both fields from this record and divide after widening to double.
                double orders = BinaryPrimitives.ReadSingleLittleEndian(record[divisor..]);
                if (!double.IsFinite(orders) || !double.IsFinite(value))
                    throw new InvalidDataException("Invalid .fid ratio.");
                value = orders == 0 ? 0 : value / orders;
            }
            if (!double.IsFinite(value))
                throw new InvalidDataException("Invalid .fid record.");
            return value;
        }
    }

    private delegate T RecordValue<T>(ReadOnlySpan<byte> record) where T : struct;

    // Share timestamp selection, tie handling and validation across all field types.
    private static T[] ReadSeries<T>(ISecurity source, string folder, RecordValue<T> extract,
        bool includeTradeTime = false) where T : struct
    {
        var bars = source.Bars;
        int n = bars.Count;
        if (n == 0) return [];
        int interval = source.Interval;
        var span = source.IntervalBase switch
        {
            DataIntervals.SECONDS when interval > 0 => TimeSpan.FromSeconds(interval),
            DataIntervals.MINUTE when interval > 0 => TimeSpan.FromMinutes(interval),
            DataIntervals.DAYS when interval > 0 => TimeSpan.FromDays(interval),
            DataIntervals.TICK => TimeSpan.Zero,
            _ => throw new ArgumentException("Expected a time or tick interval.", nameof(source))
        };
        string path = FileName(folder, source.Symbol);
        T[] result = new T[n];

        // Like the original reader, capture the current update before replaying history.
        // The writer deduplicates snapshots and never converts another file version.
        new FinInfoWriter { DataPath = folder }.Capture(source, includeTradeTime);
        lock (Sync)
        {
            if (new FileInfo(path).LinkTarget != null)
                throw new IOException("Cannot read a linked .fid file.");
            FileStream stream;
            try { stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read); }
            catch (FileNotFoundException) { return result; }
            catch (DirectoryNotFoundException) { return result; }
            using var file = stream;
            if (file.Length == 0) return result;
            if (file.ReadByte() != Version || (file.Length - 1) % RecordSize != 0)
                throw new InvalidDataException("Expected a complete version 4 .fid file.");
            long count = (file.Length - 1) / RecordSize;
            if (count == 0) return result;

            long limit = Cutoff(bars[0].Date, span);
            long index = StartIndex(file, count, limit);
            // Check the ordering at the seek boundary as well as during sequential reads.
            Span<byte> record = stackalloc byte[RecordSize];
            long previous = long.MinValue;
            if (index > 0)
            {
                file.Position = 1 + (index - 1) * RecordSize;
                file.ReadExactly(record);
                previous = ReadStamp(record);
            }
            else file.Position = 1;
            file.ReadExactly(record);
            long next = ReadStamp(record);
            if (next < previous) throw new InvalidDataException("Unsorted .fid records.");
            T value = default;
            for (int i = 0; i < n; ++i)
            {
                if (i > 0) limit = Cutoff(bars[i].Date, span);
                while (index < count && next <= limit)
                {
                    if (record[FlagOffset] > 1)
                        throw new InvalidDataException("Invalid .fid trading flag.");
                    value = extract(record);
                    if (++index == count) break;
                    file.ReadExactly(record);
                    long stamp = ReadStamp(record);
                    if (stamp < next) throw new InvalidDataException("Unsorted .fid records.");
                    next = stamp;
                }
                result[i] = value;
            }
        }
        return result;
    }
}
