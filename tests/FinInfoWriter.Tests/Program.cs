using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
    ++checks;
}
static IQueueData Level(double price, double size)
{
    var t = DispatchProxy.Create<IQueueData, TestProxy>();
    ((TestProxy)(object)t).Read = (m, _) => m.Name switch
    {
        "get_Price" => price,
        "get_Quantity" => size,
        _ => throw new NotSupportedException(m.Name)
    };
    return t;
}

var sec = DispatchProxy.Create<ISecurity, TestProxy>();
var start = new DateTime(2026, 12, 8, 11, 0, 0);
var symbol = "FI";
FinInfo? info = null;
IQueueData[]? bids = null, asks = null;
int length = 5;
((TestProxy)(object)sec).Read = (m, args) =>
{
    if (m.Name is "GetBuyQueue" or "GetSellQueue")
        Check((int)args[0]! == Math.Max(0, length - 1), "Snapshot index");
    return m.Name switch
    {
        "get_FinInfo" => info, "get_Symbol" => symbol, "get_Bars" => new IDataBar[length],
        "GetBuyQueue" => bids, "GetSellQueue" => asks,
        _ => throw new NotSupportedException(m.Name)
    };
};
var block = new FinInfoWriter();
Check(block.DataPath == @"C:\Data", "Default folder");
try { block.Execute(null!); throw new Exception("Null source"); }
catch (ArgumentNullException) { ++checks; }
var temp = Directory.CreateTempSubdirectory("TT-FinInfo-");
try
{
    var parent = temp.FullName;
    string folder = Path.Combine(parent, "records");
    string path = Path.Combine(folder, "FI.fid");
    block.DataPath = folder;
    byte[] Read() => File.Exists(path) ? File.ReadAllBytes(path) : [];
    byte[] Run(FinInfo? snapshot, int count)
    {
        info = snapshot;
        var before = Read();
        block.Execute(sec);
        byte[] result = Read();
        Check(result.Length == (count == 0 ? 0 : 1 + 173 * count), $"Record count {count}: {result.Length}");
        Check(result.Length == 0 || result[0] == 4, "Version");
        Check(result.AsSpan().StartsWith(before), "Append only");
        return result;
    }
    FinInfo Snapshot(int secOffset, double buy, double sell) =>
        new() { LastUpdate = start.AddSeconds(secOffset), BuyCount = buy, SellCount = sell };
    Run(null, 0);
    Run(new FinInfo { BuyCount = 7 }, 0);
    Run(Snapshot(0, 0, 0), 0);
    Run(Snapshot(0, Math.BitDecrement(1e-6), 0), 0);
    Check(!Directory.Exists(folder), "No data, no directory");
    var first = Run(Snapshot(0, 11, 23), 1);
    Check(DateTime.FromBinary(BitConverter.ToInt64(first, 1)) == start.AddHours(-3), "UTC timestamp");
    Check(BitConverter.ToSingle(first, 37) == 11 && BitConverter.ToSingle(first, 110) == 23, "Counts");
    Run(Snapshot(0, 11, 23), 1);
    Run(Snapshot(1, 11, 23), 1);
    Run(Snapshot(2, 12, 23), 2);
    Run(Snapshot(1, 90, 90), 2);
    Run(Snapshot(2, 12, 24), 3);
    var baseline = Run(Snapshot(3, 14, 25), 4);
    block = new FinInfoWriter { DataPath = folder };
    Run(Snapshot(86400, 14, 25), 4);
    var updated = Snapshot(86400, 14, 25);
    updated.IsTradingEnabled = true;
    Run(updated, 5);
    updated.LastTradeUpdate = updated.LastUpdate;
    Run(updated, 5);
    asks = [Level(101, 12), Level(102, 7), Level(103, 14)];
    bids = [Level(100, 5), Level(99, 8), Level(98, 8)];
    var book = Run(updated, 6);
    float Value(int offset) => BitConverter.ToSingle(book, book.Length - 173 + offset);
    Check(Value(24) == 101 && Value(32) == 100, "Best prices");
    Check(Value(141) == 12 && Value(145) == 5, "Best quantities");
    Check(Value(149) == 103 && Value(153) == 99, "First maximum");
    Check(Value(157) == 14 && Value(161) == 8, "Maximum volumes");
    Check(Value(165) == 33 && Value(169) == 21, "Total volumes");
    Run(updated, 6);
    asks = bids = [];
    Run(updated, 7);
    File.WriteAllBytes(path, baseline);
    Run(Snapshot(3, 14, 25), 4);
    Run(Snapshot(3, 14, 26), 5);
    foreach (var corrupt in new byte[][] { [1], [2], [3], [5], [4, 1], baseline[..^1], new byte[174] })
    {
        File.WriteAllBytes(path, corrupt);
        try { block.Execute(sec); throw new Exception("Invalid archive"); }
        catch (InvalidDataException) { Check(corrupt.SequenceEqual(Read()), "Preserve unrecognized bytes"); }
    }
    File.WriteAllBytes(path, [4]);
    Run(Snapshot(1, 10, 0), 1);
    using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
    {
        try { block.Execute(sec); throw new Exception("Locked file"); }
        catch (IOException) { ++checks; }
    }
    Run(Snapshot(2, 10, MathF.BitDecrement(1e-6f)), 1);
    Run(Snapshot(3, 10, 1e-6), 2);
    Run(Snapshot(4, 10, -1e-6), 3);
    File.Delete(path);
    Run(Snapshot(1, 1e-6, 0), 1);
    File.Delete(path);
    Run(Snapshot(1, -1e-6, 0), 1);
    File.Delete(path);
    foreach (string invalid in new[] { "../other", @"..\other", "x:y", ".", "" })
    {
        symbol = invalid;
        try { block.Execute(sec); throw new Exception("Invalid symbol"); }
        catch (ArgumentException) { Check(!File.Exists(Path.Combine(parent, "other.fid")), "No path traversal"); }
    }
    symbol = "FI";
    block.DataPath = "relative";
    try { block.Execute(sec); throw new Exception("Invalid path"); }
    catch (ArgumentException) { ++checks; }
    block.DataPath = folder;
    var fractional = Snapshot(1, 0, 0);
    fractional.NoDeal = 15;
    fractional.OpenInterest = 123.75;
    var unrounded = Run(fractional, 1);
    Check(BitConverter.ToSingle(unrounded, 82) == 15 && BitConverter.ToSingle(unrounded, 86) == 123.75f,
        "Preserve fractional open interest in the v4 Single field");
    fractional.OpenInterest = 123.5;
    Run(fractional, 2);
    File.Delete(path);
    var random = new Random(361);
    int expected = 0, prev = -1;
    for (int i = 0; i < 256; i++)
    {
        length = random.Next(0, 100);
        int next = random.Next(8);
        if (next != prev) ++expected;
        var bytes = Run(Snapshot(i, next, 10), expected);
        Check(BitConverter.ToSingle(bytes, bytes.Length - 173 + 36) == next, "Buy count");
        prev = next;
    }
}
finally
{
    temp.Delete(recursive: true);
}
Console.WriteLine($"FinInfoWriter.Tests {checks} checks passed.");

public class TestProxy : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
