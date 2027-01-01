using System.Globalization;
using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var root = Directory.CreateTempSubdirectory("TT-Closed-").FullName;
var originalCulture = CultureInfo.CurrentCulture;
var path = Path.Combine(root, "sub", "позиции.csv");
var start = new DateTime(2026, 12, 8, 11, 0, 0);
IDataBar[] bars = [];
IPosition[] positions = [];
int calls = 0, checks = 0;
bool fail = false;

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

IPosition Position(int first, int last, bool isLong, string? entry, string? exit)
    => Mock<IPosition>((name, _) => name switch
    {
        "get_EntryBar" => bars[first],
        "get_ExitBar" => bars[last],
        "get_ExitBarNum" => last,
        "get_EntryPrice" => 100.12345675,
        "get_ExitPrice" => 180d,
        "get_EntrySignalName" => entry,
        "get_ExitSignalName" => exit,
        "get_IsLong" => isLong,
        "get_Shares" => isLong ? 2d : -0.5,
        "Profit" => fail ? throw new InvalidOperationException() : isLong ? 159.72 : -40.05,
        "get_BarsHeld" => last - first,
        "MAE" => -17.5d,
        "MFE" => 169.25d,
        _ => throw new NotSupportedException(name)
    });

var list = Mock<IPositionsList>((name, args) =>
{
    Check((int)args[0]! == bars.Length - 1);
    calls++;
    return name switch
    {
        "GetClosedOrActiveForBar" => positions.ToList(),
        "GetClosedForBar" => positions.Where(p => p.ExitBarNum <= bars.Length).ToList(),
        _ => throw new NotSupportedException(name)
    };
});
var source = Mock<ISecurity>((name, _) => name switch
{
    "get_Bars" => bars,
    "get_Positions" => list,
    _ => throw new NotSupportedException(name)
});
var block = new ExportTrades();
void Expect<T>() where T : Exception
{
    try { block.Execute(source, bars.Length - 1); }
    catch (T) { checks++; return; }
    throw new Exception(typeof(T).Name + " expected");
}
string Export()
{
    Check(block.Execute(source, bars.Length - 1) == 1);
    return File.ReadAllText(path);
}
const string header = "EntryDate;EntryPrice;EntrySignal;ExitDate;ExitPrice;ExitSignal;Direction;Shares;Profit;BarsHeld;MAE;MFE";
string nl = Environment.NewLine;
try
{
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("ru-RU");
    Check(block.Enabled && block.FilePath == @"C:\trades.csv");
    block.FilePath = path;
    Check(block.Execute(source, -1) == 0 && block.Execute(source, 0) == 0);
    bars = new[] { 0, 15, 65, 75, 1445 }.Select(Bar).ToArray();
    Check(block.Execute(source, 4) == 0 && !File.Exists(path));
    var closed = Position(0, 3, true, "Купить", "Выход");
    var pending = Position(2, 5, false, "Later", null);
    var active = Position(3, 10, true, "Open", null);
    positions = [closed];
    block.Enabled = false;
    Check(block.Execute(source, 4) == 0 && !File.Exists(path));
    block.Enabled = true;
    int before = calls;
    Check(block.Execute(source, 3) == 0 && calls == before);
    var longRow = "2026-12-08 11:00:00;100.123457;Купить;2026-12-08 12:15:00;180.000000;Выход;Long;2;159.720000;3;-17.500000;169.250000";
    Check(Export() == header + nl + longRow + nl);
    positions = [pending, active];
    Check(Export() == header + nl);
    positions = [Position(1, 4, false, "Вход;\"1\"\nA", "A\r\n\"B\";C"), closed, active, pending];
    var shortRow = "2026-12-08 11:15:00;100.123457;\"Вход;\"\"1\"\"\nA\";2026-12-09 11:05:00;180.000000;\"A\r\n\"\"B\"\";C\";Short;-0.5;-40.050000;3;-17.500000;169.250000";
    Check(Export() == header + nl + shortRow + nl + longRow + nl);
    foreach (var signal in new[] { null, "", "a;b", "\"", "a\rb", "a\nb", "Купить" })
    {
        positions = [Position(0, 3, true, signal, signal)];
        var field = signal is "Купить" or null or "" ? signal ?? "" : "\"" + signal.Replace("\"", "\"\"") + "\"";
        Check(Export() == header + nl + longRow.Replace("Купить", field).Replace("Выход", field) + nl);
    }
    var prior = File.ReadAllText(path);
    positions = [];
    Check(block.Execute(source, 4) == 0 && File.ReadAllText(path) == prior);
    positions = [closed];
    fail = true;
    Expect<InvalidOperationException>();
    fail = false;
    using (File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        Expect<IOException>();
    Check(File.ReadAllText(path) == prior && Directory.GetFiles(Path.GetDirectoryName(path)!).Length == 1);
    File.WriteAllText(path, "unrelated");
    Expect<IOException>();
    Check(File.ReadAllText(path) == "unrelated");
    block.FilePath = "relative.csv";
    Expect<ArgumentException>();
    block.FilePath = Path.Combine(path, "invalid.csv");
    Expect<IOException>();
    path = Path.Combine(root, "large.csv");
    block.FilePath = path;
    bars = Enumerable.Range(0, 25001).Select(Bar).ToArray();
    positions = Enumerable.Range(0, 25000).Select(i => Position(i, i + 1, true, "Buy", "Sell")).ToArray();
    before = calls;
    for (int i = 0; i < bars.Length - 1; i++)
        Check(block.Execute(source, i) == 0);
    Check(Export().Split(nl, StringSplitOptions.RemoveEmptyEntries).Length == 25001 && calls == before + 2);
    Console.WriteLine($"ExportTrades: {checks} checks passed, {bars.Length} bars and {positions.Length} positions.");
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
