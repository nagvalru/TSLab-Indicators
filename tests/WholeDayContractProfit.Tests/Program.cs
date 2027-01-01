using System.Diagnostics;
using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var block = new WholeDayContractProfit();
var sec = DispatchProxy.Create<ISecurity, Fixture>();
var f = (Fixture)sec;
f.List = DispatchProxy.Create<IPositionsList, Fixture>();
var book = (Fixture)f.List;
var start = new DateTime(2026, 12, 8, 23, 58, 0);
f.Bars = new[] { 0, 1, 2, 3, 4, 1443, 4322 }
    .Select(i => (IDataBar)new DataBar { Date = start.AddMinutes(i) }).ToArray();
int checks = 0;

void Check(double value, double expected)
{
    checks++;
    if (!double.IsFinite(value) || Math.Abs(value - expected) > 2e-10 * Math.Max(1, Math.Abs(expected)))
        throw new Exception($"Case {checks}: expected {expected:R}, got {value:R}");
}
void At(int i, double expected, params IPosition[] positions)
{
    book.Items = positions;
    Fixture.Limit = i;
    Check(block.Execute(sec, i), expected);
}
IPosition Make(int entry, int exit, double volume, double net, Func<int, double> floating)
{
    var p = DispatchProxy.Create<IPosition, Fixture>();
    var m = (Fixture)p;
    m.Security = sec;
    m.Entry = entry;
    m.Exit = exit;
    m.Initial = volume;
    m.Open = floating;
    m.Balance = _ => volume;
    m.Net = net;
    return p;
}
static IPositionInfo Change(int entry, int exit, double delta)
{
    var p = DispatchProxy.Create<IPositionInfo, Fixture>();
    var m = (Fixture)p;
    m.Entry = entry;
    m.Exit = exit;
    m.Delta = delta;
    return p;
}

Check(block.Execute(null, 1), 0);
At(-1, 0);
At(7, 0);
At(3, 0);
var first = Make(0, 3, 3, 90, i => 30 * (i + 1));
// A gain of 60 at 23:59 becomes 90 at midnight, with no price change on exit.
foreach (int bar in new[] { 0, 1, 2, 3, 4, 5, 6, 3, 2, 3 })
    At(bar, bar is >= 1 and <= 4 ? 10 : 0, first);
var other = Make(2, 4, -2, -10, i => -8);
At(2, 6, first, other);
At(4, 5, first, other);
At(5, 0, first, other);
var partial = Make(0, 4, 3, 24, i => i <= 1 ? 12 : 7);
((Fixture)partial).Balance = i => i <= 1 ? 3 : 1;
((Fixture)partial).Changes = [Change(-1, 2, -2)];
At(2, 3, partial);
At(4, 4, partial);
var added = Make(0, 4, -2, -30, i => i <= 1 ? 6 : 25);
((Fixture)added).Balance = i => i <= 1 ? -2 : -5;
((Fixture)added).Changes = [Change(2, -1, -3)];
At(3, 2, added);
At(4, -9, added);
At(5, 0, partial, added);

foreach (var lot in new[] { 1, 10, 100 })
foreach (var size in new[] { 0.001, 0.5, 1, 3, 10 })
foreach (var side in new[] { 1, -1 })
foreach (var priceMove in new[] { -12.1, 0, 0.005, 172.6 })
{
    f.Lot = lot;
    double unit = side * priceMove;
    double amount = lot * size;
    var p = Make(0, 3, side * size, 3 * unit * amount - 0.02, i => (i + 1) * unit * amount);
    At(0, 0, p);
    At(1, unit, p);
    At(2, unit, p);
    At(3, unit - 0.02 / amount, p);
    At(5, 0, p);
    ((Fixture)p).Net += 30;
    At(2, unit, p);
    At(3, unit + 29.98 / amount, p);
    At(6, 0, p);
}

f.Lot = 1;
var live = Make(0, -1, 1, 0, i => i);
At(6, 1, live);
At(2, 1, live);
((Fixture)live).Open = i => i == 2 ? 80 : i;
At(2, 79, live);
((Fixture)live).Open = i => i;
At(2, 1, live);

// Compare the binary search with a forward, date-by-date reference.
const int n = 100_000;
f.Bars = Enumerable.Range(0, n)
    .Select(i => (IDataBar)new DataBar { Date = start.AddSeconds(i * 3L) }).ToArray();
book.Items = [live];
var timer = Stopwatch.StartNew();
int reference = 0;
for (int i = 0; i < n; i++)
{
    if (i > 0 && f.Bars[i].Date.Date != f.Bars[i - 1].Date.Date)
        reference = i - 1;
    Fixture.Limit = i;
    Check(block.Execute(sec, i), i - reference);
}
timer.Stop();
Console.WriteLine($"WholeDayContractProfit: {checks} checks passed. {n} bars in {timer.ElapsedMilliseconds} ms.");

public class Fixture : DispatchProxy
{
    public ISecurity? Security;
    public IPositionsList? List;
    public IDataBar[] Bars = [];
    public IPosition[] Items = [];
    public IPositionInfo[] Changes = [];
    public int Entry, Exit, Lot = 1;
    public double Initial, Net, Delta;
    public Func<int, double> Open = _ => 0, Balance = _ => 0;
    public static int Limit, Bar;

    private IPosition[] ForBar(int i)
    {
        if (i < 0 || i > Limit)
            throw new Exception("Invalid history access.");
        Bar = i;
        return Items;
    }

    protected override object? Invoke(MethodInfo? m, object?[]? args) => m!.Name switch
    {
        "get_Bars" => Bars,
        "get_Positions" => List,
        "GetClosedOrActiveForBar" => ForBar((int)args![0]!),
        "get_Security" => Security,
        "get_LotSize" => Convert.ChangeType(Lot, m.ReturnType),
        "get_EntryBarNum" => Entry,
        "get_ExitBarNum" => Exit,
        "get_IsActive" => Exit < 0,
        "IsActiveForBar" when (int)args![0]! == Bar => Entry <= Bar && (Exit < 0 || Bar < Exit),
        "GetShares" when (int)args![0]! == Bar => Balance(Bar),
        "OpenProfit" when (int)args![0]! == Bar && Entry <= Bar && (Exit < 0 || Bar < Exit) => Open(Bar),
        "Profit" when Exit >= Entry && Exit <= Bar => Net,
        "get_SharesOrigin" when Exit >= Entry && Exit <= Bar => Initial,
        "get_ChangeInfos" when Exit >= Entry && Exit <= Bar => Changes,
        "get_SharesChange" => Delta,
        _ => throw new InvalidOperationException($"Unexpected access to {m.Name} on bar {Bar}")
    };
}
