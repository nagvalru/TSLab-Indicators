using System.Globalization;
using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var root = Directory.CreateTempSubdirectory("TT-Hourly-").FullName;
var originalCulture = CultureInfo.CurrentCulture;
var path = Path.Combine(root, "sub", "доход.csv");
var start = new DateTime(2026, 12, 8, 11, 0, 0);
IDataBar[] bars = [];
IPosition[] positions = [];
int calls = 0, checks = 0, precision = 2;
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

IPosition Position(int entry, int exit, Func<int, double> current, double profit)
    => Mock<IPosition>((name, args) => name switch
    {
        "get_EntryBarNum" => entry,
        "IsActiveForBar" => (int)args[0]! >= entry && (int)args[0]! < exit,
        "CurrentProfit" => current((int)args[0]!),
        "Profit" => profit,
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
    "get_Decimals" => precision,
    _ => throw new NotSupportedException(name)
});
var block = new ExportEquity();
void Expect<T>() where T : Exception
{
    try { block.Execute(source, bars.Length - 1); }
    catch (T) { checks++; return; }
    throw new Exception(typeof(T).Name + " expected");
}
string[] Export()
{
    Check(block.Execute(source, bars.Length - 1) == 1);
    return File.ReadAllLines(path);
}
try
{
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
    Check(block.Enabled && block.FilePath == @"C:\equity.csv");
    block.FilePath = path;
    Check(block.Execute(source, -1) == 0 && block.Execute(source, 0) == 0);
    bars = [Bar(0), Bar(15), Bar(1440), Bar(1500)];
    block.Enabled = false;
    Check(block.Execute(source, 3) == 0 && !File.Exists(path));
    block.Enabled = true;
    Check(block.Execute(source, 0) == 0 && block.Execute(source, 4) == 0 && calls == 0);
    Check(block.Execute(source, 3) == 0 && !File.Exists(path));
    positions = [Position(0, 3, _ => 1.23, -35)];
    Check(Export().SequenceEqual(new[]
    {
        ";TST;Equity", "2026-12-08 11:00:00;100.000000;0.000000",
        "2026-12-09 11:00:00;115.500000;1.230000", "2026-12-09 12:00:00;1540.500000;1.230000"
    }));
    Check(!File.ReadAllBytes(path).AsSpan().StartsWith(new byte[] { 239, 187, 191 }));
    var saved = File.ReadAllBytes(path);
    positions = [];
    Check(block.Execute(source, 3) == 0 && saved.SequenceEqual(File.ReadAllBytes(path)));
    positions = [Position(0, 4, _ => throw new ArithmeticException(), 10)];
    Expect<ArithmeticException>();
    Check(saved.SequenceEqual(File.ReadAllBytes(path)) && Directory.GetFiles(Path.GetDirectoryName(path)!).Length == 1);
    positions = [Position(2, 4, i => 1.125 + i, 7), Position(0, 2, i => -2.279 + i, -3)];
    bars = [Bar(0), Bar(12), Bar(60), Bar(780), Bar(840), Bar(1041)];
    var rows = Export();
    Check(rows.Length == 6 && rows[2].EndsWith(";-1.280000"));
    Check(rows[3] == "2026-12-09 00:00:00;160.500000;0.120000");
    Check(rows[4].EndsWith(";1.120000") && rows[5].EndsWith(";4.000000"));
    precision = 0;
    Check(Export()[3].EndsWith(";0.000000"));
    bars = [Bar(0)];
    Check(Export().Length == 2);
    bars = [Bar(0), Bar(8), Bar(59)];
    Check(Export().Length == 2);
    File.WriteAllText(path, "unrelated");
    Expect<IOException>();
    Check(File.ReadAllText(path) == "unrelated");
    block.FilePath = "relative.csv";
    Expect<ArgumentException>();
    block.FilePath = Path.Combine(path, "invalid.csv");
    Expect<IOException>();
    path = Path.Combine(root, "history.csv");
    block.FilePath = path;
    symbol = "A;\"1\"";
    Check(Export()[0] == ";\"A;\"\"1\"\"\";Equity");
    symbol = "ABC";
    Expect<IOException>();
    symbol = "A\nB";
    Expect<ArgumentException>();
    symbol = "ABC";
    path = Path.Combine(root, "all.csv");
    block.FilePath = path;
    bars = Enumerable.Range(0, 25000).Select(i => Bar(60 * i)).ToArray();
    int totals = 0;
    positions = Enumerable.Range(0, bars.Length).Select(i =>
        Position(i, i + 1, _ => { totals++; return -2; }, 3)).Reverse().ToArray();
    int prior = calls;
    for (int i = 0; i < bars.Length - 1; i++)
        Check(block.Execute(source, i) == 0);
    rows = Export();
    Check(rows.Length == bars.Length + 1 && calls == prior + 1 && totals == bars.Length - 1);
    for (int i = 0; i < bars.Length - 1; ++i)
        Check(rows[i + 2].EndsWith(";" + (3 * i - 2) + ".000000"));
    Console.WriteLine($"ExportEquity: {checks} checks passed, {bars.Length} bars and {positions.Length} positions.");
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
