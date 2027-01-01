using System.Globalization;
using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var root = Directory.CreateTempSubdirectory("TT-PointValue-").FullName;
var originalCulture = CultureInfo.CurrentCulture;
var path = Path.Combine(root, "sub", "доход.csv");
var start = new DateTime(2026, 12, 8, 11, 0, 0);
IDataBar[] bars = [];
IPosition[] positions = [];
int calls = 0, checks = 0, lot = 1;
string symbol = "TST";

void Check(bool ok)
{
    if (!ok) throw new Exception($"Failed check {checks + 1}");
    checks++;
}

T Mock<T>(Func<string, object?[], object?> read) where T : class
{
    var proxy = DispatchProxy.Create<T, Stub>();
    ((Stub)(object)proxy).Read = read;
    return proxy;
}

IDataBar Bar(int minute) => Mock<IDataBar>((name, _) => name switch
{
    "get_Date" => start.AddMinutes(minute),
    "get_Open" => 100d + minute,
    "get_Close" => 100.5 + minute,
    _ => throw new NotSupportedException(name)
});

IPositionInfo Resize(int bar, double delta, double price, double commission) =>
    Mock<IPositionInfo>((name, _) => name switch
    {
        "get_EntryBarNum" => (object)(delta > 0 ? bar : -1),
        "get_ExitBarNum" => (object)(delta < 0 ? bar : -1),
        "get_SharesChange" => delta,
        "get_EntryPrice" or "get_ExitPrice" => price,
        "get_EntryCommission" or "get_ExitCommission" => commission,
        _ => throw new NotSupportedException(name)
    });

IPosition Position(bool sell = false, int entry = 0, int exit = 3, double fee = 0,
    params IPositionInfo[] changes) => Mock<IPosition>((name, _) => name switch
    {
        "get_EntryBarNum" => entry,
        "get_IsShort" => sell,
        "get_SharesOrigin" => 2d,
        "get_EntryPrice" => 100d,
        "get_EntryCommission" => fee,
        "get_IsActive" => exit < 0,
        "get_ChangeInfos" => changes,
        "get_ExitBarNum" when exit >= 0 => exit,
        "get_ExitPrice" when exit >= 0 => 180d,
        "get_ExitCommission" when exit >= 0 => fee,
        _ => throw new NotSupportedException(name)
    });

var list = Mock<IPositionsList>((name, args) =>
{
    Check(name == "GetClosedOrActiveForBar" && (int)args[0]! == bars.Length - 1);
    calls++;
    return positions.ToList();
});
var source = Mock<ISecurity>((name, _) => name switch
{
    "get_Bars" => bars,
    "get_Positions" => list,
    "get_Symbol" => symbol,
    "get_LotSize" => Convert.ChangeType(lot, typeof(ISecurity).GetProperty("LotSize")!.PropertyType),
    _ => throw new NotSupportedException(name)
});
var block = new ExportEquityEx();
void Expect<T>(Action action) where T : Exception
{
    try { action(); }
    catch (T) { checks++; return; }
    throw new Exception(typeof(T).Name + " expected");
}

string[] Export(params double[] values)
{
    for (int i = 0; i < bars.Length; ++i)
    {
        double result = block.Execute(source, values.Length == 0 ? 1 : values[i], i);
        Check(result == (i == bars.Length - 1 && positions.Length != 0 && block.Enabled ? 1 : 0));
    }
    return File.Exists(path) ? File.ReadAllLines(path) : [];
}
try
{
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
    Check(block.Enabled && block.FilePath == @"C:\equity.csv" && block.Compression == EquityExportPeriod.Day);
    block.FilePath = path;
    Check(block.Execute(source, 1, -1) == 0 && block.Execute(source, 1, 0) == 0);
    bars = [Bar(0), Bar(15), Bar(65), Bar(75), Bar(1445)];
    block.Enabled = false;
    Check(Export().Length == 0 && calls == 0);
    block.Enabled = true;
    Check(Export().Length == 0);
    positions = [Position()];
    var rows = Export();
    Check(rows.SequenceEqual(new[]
    {
        ";TST;Equity", "2026-12-08 00:00:00;100.000000;0.000000",
        "2026-12-09 00:00:00;175.500000;160.000000"
    }));
    block.Compression = EquityExportPeriod.Hour;
    rows = Export();
    Check(rows.Length == 4 && rows[2] == "2026-12-08 12:00:00;115.500000;31.000000");
    Check(rows[3] == "2026-12-09 11:00:00;175.500000;160.000000");
    var revised = Export(1, 1, 1, 2, 1);
    Check(revised[2] == rows[2] && revised[3].EndsWith(";520.000000"));
    positions = [Position(sell: true)];
    revised = Export(1, 1, 1, 2, 1);
    Check(revised[2].EndsWith(";-31.000000") && revised[3].EndsWith(";-520.000000"));
    positions = [Position(exit: -1)];
    revised = Export(1, 1, 1, 2, 1);
    Check(revised[2] == rows[2] && revised[3].EndsWith(";502.000000"));
    block.Compression = EquityExportPeriod.None;
    rows = Export(1, 1, 1, 2, 1);
    Check(rows.Length == 6 && rows[3] == "2026-12-08 12:05:00;115.500000;31.000000");
    bars = [..bars, Bar(1500)];
    Check(block.Execute(source, 2, 5) == 1 && File.ReadAllLines(path).Length == 7);
    var snapshot = File.ReadAllBytes(path);
    foreach (var bad in new[] { -1d, 0, double.NaN, double.PositiveInfinity, double.NegativeInfinity })
    {
        Expect<ArgumentOutOfRangeException>(() => block.Execute(source, bad, 5));
        Check(File.ReadAllBytes(path).SequenceEqual(snapshot));
    }
    Check(block.Execute(source, 2, 5) == 1);
    positions = [Position(false, 0, 3, 1, Resize(1, 2, 110, 0.5), Resize(2, -1, 150, 0.75))];
    lot = 10;
    rows = Export(1, 2, 3, 4, 5, 6);
    // Initial purchase, two more contracts at 110, one sold at 150, three sold at 180.
    Check(rows[2].EndsWith(";9.000000"));
    Check(rows[3].EndsWith(";2838.000000"));
    Check(rows[4].EndsWith(";12990.750000"));
    Check(rows[5].EndsWith(";19691.750000") && rows[6].EndsWith(";19691.750000"));
    positions = [Position(fee: 1), Position(sell: true, fee: 1)];
    rows = Export(1, 2, 3, 4, 5, 6);
    Check(rows[2].EndsWith(";-2.000000") && rows[5].EndsWith(";-10.000000"));
    block.Compression = (EquityExportPeriod)33;
    Expect<ArgumentOutOfRangeException>(() => Export());
    Check(File.ReadAllLines(path).SequenceEqual(rows));
    block.Compression = EquityExportPeriod.Hour;
    bars = [Bar(0)];
    Check(Export().Length == 2);
    bars = [Bar(0), Bar(1440)];
    Check(Export().Length == 3);
    File.WriteAllText(path, "unrelated");
    Expect<IOException>(() => Export());
    Check(File.ReadAllText(path) == "unrelated");
    block.FilePath = "relative.csv";
    Expect<ArgumentException>(() => Export());
    path = Path.Combine(root, "large.csv");
    block.FilePath = path;
    lot = 1;
    bars = Enumerable.Range(0, 25000).Select(i => Bar(60 * i)).ToArray();
    positions = Enumerable.Range(0, bars.Length).Select(i => Position(false, i, i + 1)).ToArray();
    int prior = calls;
    rows = Export();
    Check(rows.Length == bars.Length + 1 && calls == prior + 1);
    for (int i = 0; i < bars.Length - 1; ++i)
        Check(rows[i + 2].EndsWith(";" + (160 * i + 2 * 60 * i + 1) + ".000000"));
    Console.WriteLine($"ExportEquityEx: {checks} checks passed, {bars.Length} bars and {positions.Length} positions.");
}
finally
{
    CultureInfo.CurrentCulture = originalCulture;
    Directory.Delete(root, true);
}

public class Stub : DispatchProxy
{
    public Func<string, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!.Name, args ?? []);
}
