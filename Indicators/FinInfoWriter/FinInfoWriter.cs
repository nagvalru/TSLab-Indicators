using System.Buffers.Binary;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Служебные элементы · TT")]
[LocalizedHandlerName("Record FinInfo Snapshots", "Запись снимков FinInfo")]
[HelperName("Record FinInfo Snapshots", Language = Constants.En)]
[HelperName("Запись снимков FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoWriter))]
[BlockHelperDescription(nameof(FinInfoWriter), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoWriter), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(0)]
public sealed class FinInfoWriter : IOneSourceHandler, IStreamHandler, ISecurityInputs
{
    [BlockParameterName("FinInfoWriter.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoWriter.DataPath")]
    [BlockHelperDescription("FinInfoWriter.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoWriter.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public void Execute(ISecurity source) => Capture(source, includeTradeTime: false);

    internal void Capture(ISecurity source, bool includeTradeTime)
    {
        ArgumentNullException.ThrowIfNull(source);
        var fi = source.FinInfo;
        if (fi is null || fi.LastUpdate.Ticks == 0) return;

        // Preserve the v4 field order. The trading flag is stored after HighBid.
        double[] fields =
        [
            fi.Ask ?? 0, fi.AvgPrice ?? 0, fi.Bid ?? 0, fi.BuyCount ?? 0, fi.BuyDeposit ?? 0,
            fi.BuySqty ?? 0, fi.Change ?? 0, fi.ChangePercent ?? 0, fi.ClosePrice ?? 0, fi.HighBid ?? 0,
            fi.LastPrice ?? 0, fi.LowOffer ?? 0, fi.MaxDeal ?? 0, fi.MinDeal ?? 0, fi.NoDeal ?? 0,
            fi.OpenInterest ?? 0, fi.OpenPrice ?? 0, fi.PrevPrice ?? 0, fi.Price2PrevAvg ?? 0,
            fi.PriceMax ?? 0, fi.PriceMin ?? 0, fi.SellCount ?? 0, fi.SellDeposit ?? 0,
            fi.SellSqty ?? 0, fi.StepPrice ?? 0, fi.SumQty ?? 0, fi.SumVolume ?? 0,
            fi.TheoreticalPrice ?? 0, fi.Volatility ?? 0,
            0, 0, 0, 0, 0, 0, 0, 0 // Ask/bid sizes, prices and sizes of maxima, side totals.
        ];
        if (!fields.Any(v => double.IsFinite(v) && Math.Abs(v) >= 1e-6)) return;

        int last = Math.Max(0, source.Bars.Count - 1);
        ReadSide(source.GetSellQueue(last), fields, 0);
        ReadSide(source.GetBuyQueue(last), fields, 1);
        var record = FidArchive.Encode(fi, fields);
        FidArchive.Append(DataPath, source.Symbol, record, includeTradeTime);
    }

    private static void ReadSide(IReadOnlyList<IQueueData>? levels, double[] fields, int side)
    {
        if (levels is not { Count: > 0 }) return;
        fields[side * 2] = levels[0].Price;
        fields[29 + side] = levels[0].Quantity;
        foreach (var level in levels)
        {
            double volume = level.Quantity;
            fields[35 + side] += volume;
            if (volume <= fields[33 + side]) continue;
            fields[31 + side] = level.Price;
            fields[33 + side] = volume;
        }
    }
}

internal static partial class FidArchive
{
    internal const byte Version = 4;
    internal const int RecordSize = 173;
    internal const int BuyCountOffset = 36;
    internal const int SellCountOffset = 109;
    private const int TradeTimeOffset = 16;
    private const int FlagOffset = 64;
    private const int FirstValue = 24;
    private static readonly object Sync = new();
    private static readonly TimeZoneInfo Exchange = TimeZoneInfo.FindSystemTimeZoneById("Russian Standard Time");

    // The existing files use Moscow wall time converted to UTC, stored by DateTime.ToBinary.
    private static long Stamp(DateTime time) =>
        TimeZoneInfo.ConvertTimeToUtc(new DateTime(time.Ticks), Exchange).ToBinary();

    internal static byte[] Encode(FinInfo fi, double[] fields)
    {
        var record = new byte[RecordSize];
        BinaryPrimitives.WriteInt64LittleEndian(record, Stamp(fi.LastUpdate));
        BinaryPrimitives.WriteInt64LittleEndian(record.AsSpan(8), DateTime.UtcNow.ToBinary());
        BinaryPrimitives.WriteInt64LittleEndian(record.AsSpan(TradeTimeOffset), Stamp(fi.LastTradeUpdate ?? default));
        record[FlagOffset] = fi.IsTradingEnabled ? (byte)1 : (byte)0;
        int offset = FirstValue;
        foreach (var value in fields)
        {
            if (offset == FlagOffset) offset++;
            float number = (float)value;
            if (!float.IsFinite(number)) throw new InvalidDataException("Invalid FinInfo value.");
            BinaryPrimitives.WriteSingleLittleEndian(record.AsSpan(offset), number);
            offset += sizeof(float);
        }
        return record;
    }

    internal static string FileName(string folder, string symbol)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        ArgumentException.ThrowIfNullOrWhiteSpace(symbol);
        if (symbol.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            symbol.IndexOfAny(['/', '\\', ':']) >= 0 || symbol is "." or "..")
            throw new ArgumentException("Expected a single instrument symbol.", nameof(symbol));
        string path = Environment.ExpandEnvironmentVariables(folder);
        if (!Path.IsPathFullyQualified(path))
            throw new ArgumentException("Expected a full folder path.", nameof(folder));
        return Path.Combine(Path.GetFullPath(path), symbol + ".fid");
    }

    private static bool Changed(ReadOnlySpan<byte> old, ReadOnlySpan<byte> current)
    {
        bool changed = old[FlagOffset] != current[FlagOffset];
        for (int i = FirstValue; i < RecordSize; i += sizeof(float))
        {
            if (i == FlagOffset) i++;
            float a = BinaryPrimitives.ReadSingleLittleEndian(old[i..]);
            float b = BinaryPrimitives.ReadSingleLittleEndian(current[i..]);
            if (!float.IsFinite(a)) throw new InvalidDataException("Invalid .fid record.");
            if (Math.Abs(a - b) >= 1e-6f) changed = true;
        }
        return changed;
    }

    internal static void Append(string folder, string symbol, byte[] record, bool includeTradeTime = false)
    {
        string path = FileName(folder, symbol);
        lock (Sync)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            if (new FileInfo(path).LinkTarget != null)
                throw new IOException("Cannot append to a linked .fid file.");
            using var file = new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read);
            if (file.Length == 0)
                file.WriteByte(Version);
            else if (file.ReadByte() != Version || (file.Length - 1) % RecordSize != 0)
                throw new InvalidDataException("Expected a complete version 4 .fid file.");

            // Read the actual tail even after a restart or an external file replacement.
            if (file.Length > 1)
            {
                Span<byte> previous = stackalloc byte[RecordSize];
                file.Seek(-RecordSize, SeekOrigin.End);
                file.ReadExactly(previous);
                DateTime last = DateTime.FromBinary(BinaryPrimitives.ReadInt64LittleEndian(previous));
                if (last.Kind != DateTimeKind.Utc || previous[FlagOffset] > 1)
                    throw new InvalidDataException("Invalid .fid record.");
                DateTime time = DateTime.FromBinary(BinaryPrimitives.ReadInt64LittleEndian(record));
                // Only the trade-time reader needs updates with unchanged price, volume and flag.
                bool tradeTimeChanged = includeTradeTime && !previous.Slice(TradeTimeOffset, sizeof(long))
                    .SequenceEqual(record.AsSpan(TradeTimeOffset, sizeof(long)));
                if (time < last || (!Changed(previous, record) && !tradeTimeChanged)) return;
            }
            file.Write(record);
        }
    }
}
