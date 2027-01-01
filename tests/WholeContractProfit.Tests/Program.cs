using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

var block = new WholeContractProfit();
var sec = DispatchProxy.Create<ISecurity, Fixture>();
var data = (Fixture)sec;
data.List = DispatchProxy.Create<IPositionsList, Fixture>();
var positions = (Fixture)data.List;
int checks = 0;
void Check(double value, double expected)
{
    checks++;
    if (!double.IsFinite(value) || Math.Abs(value - expected) > 2e-12 * Math.Max(1, Math.Abs(expected)))
        throw new Exception($"Case {checks}: expected {expected:R}, got {value:R}");
}
void At(int bar, double expected, params IPosition[] list)
{
    positions.Items = list;
    Fixture.Bar = bar;
    Check(block.Execute(sec, bar), expected);
}
IPosition Make(double initial, double remaining, double open, double net, int exit = 5)
{
    var p = DispatchProxy.Create<IPosition, Fixture>();
    var m = (Fixture)p;
    m.Security = sec;
    m.Initial = initial;
    m.Balance = remaining;
    m.Open = open;
    m.Net = net;
    m.Exit = exit;
    return p;
}
static IPositionInfo Change(int entry, int exit, double volume)
{
    var p = DispatchProxy.Create<IPositionInfo, Fixture>();
    var m = (Fixture)p;
    m.Entry = entry;
    m.Exit = exit;
    m.Delta = volume;
    return p;
}

Check(block.Execute(null, 3), 0);
At(-1, 0);
At(0, 0);
var trade = Make(3, 3, 131.1, 131.1);
At(1, 0, trade);
At(4, 43.7, trade);
At(5, 43.7, trade);
At(5, 43.7, trade);
At(2, 43.7, trade);
var scaled = Make(3, 1, 87.1, -46.50115);
((Fixture)scaled).Changes = [Change(-1, 3, -2)];
At(4, 87.1, scaled);
At(5, -46.50115 / 3, scaled);
var extra = Make(-2, -4, 28, -33, 7);
((Fixture)extra).Changes = [Change(3, -1, -3), Change(-1, 4, 1)];
((Fixture)extra).Virtual = true;
At(4, 87.1 + 7, scaled, extra);
At(5, -46.50115 / 3 + 7, scaled, extra);
At(7, -46.50115 / 3 - 33.0 / 5, extra, scaled);
At(4, 7, extra);
((Fixture)extra).Net = 789;
At(4, 7, extra);
((Fixture)extra).Open = 8;
At(4, 2, extra);
At(7, 789.0 / 5, extra);

foreach (int lot in new[] { 1, 10, 100 })
foreach (double size in new[] { .001, .5, 1, 3, 100 })
foreach (double direction in new[] { -1d, 1d })
foreach (double gain in new[] { -91.5, -.005, 0, .005, 183.2 })
{
    data.Lot = lot;
    double amount = size * direction;
    double priceChange = gain * direction;
    var p = Make(amount, 2 * amount, gain * 2 * size * lot, gain * 3 * size * lot - 1.5);
    ((Fixture)p).Changes = [Change(3, -1, amount * 2), Change(-1, 4, -amount)];
    var p2 = Make(2 * size, size, priceChange * size * lot, priceChange * 2 * size * lot, 8);
    ((Fixture)p2).Changes = [Change(-1, 4, -size)];
    double after = gain - 1.5 / (3 * size * lot);
    At(1, 0, p, p2);
    At(4, gain, p);
    At(4, gain + priceChange, p, p2);
    At(5, after + priceChange, p, p2);
    At(8, after + priceChange, p, p2);
    At(8, after + priceChange, p2, p);
    At(4, gain + priceChange, p, p2);
}

data.Lot = 1;
At(4, 1, Make(1, 1, 1e17, 0), Make(1, 1, 1, 0), Make(1, 1, -1e17, 0));
var active = Make(3, 2, 12, 0, -1);
At(90, 6, active);
foreach (double bad in new[] { 0, double.NaN, double.PositiveInfinity })
{
    var p = Make(bad, bad, 20, 45);
    At(4, 43.7, trade, p);
    At(5, 43.7, trade, p);
}
At(4, 43.7, trade, Make(2, 2, double.NaN, 0));
At(5, 43.7, trade, Make(2, 2, 0, double.NegativeInfinity));
data.Lot = 0;
At(4, 0, trade);
At(5, 0, trade);
Console.WriteLine($"WholeContractProfit: {checks} checks passed.");

public class Fixture : DispatchProxy
{
    public ISecurity? Security;
    public IPositionsList? List;
    public IPosition[] Items = [];
    public IPositionInfo[] Changes = [];
    public int Entry = 2, Exit = 5, Lot = 1;
    public bool Virtual;
    public double Initial, Balance, Open, Net, Delta;
    public static int Bar;

    protected override object? Invoke(MethodInfo? m, object?[]? args) => m!.Name switch
    {
        "get_Positions" => List,
        "GetClosedOrActiveForBar" when (int)args![0]! == Bar => Items,
        "get_IsVirtual" => Virtual,
        "get_Security" => Security,
        "get_LotSize" => Convert.ChangeType(Lot, m.ReturnType),
        "get_EntryBarNum" => Entry,
        "get_ExitBarNum" => Exit,
        "get_IsActive" => Exit < 0,
        "IsActiveForBar" when (int)args![0]! == Bar => Entry <= Bar && (Exit < 0 || Bar < Exit),
        "GetShares" when (int)args![0]! == Bar => Balance,
        "OpenProfit" when (int)args![0]! == Bar && Entry <= Bar && (Exit < 0 || Bar < Exit) => Open,
        "Profit" when Exit >= Entry && Exit <= Bar => Net,
        "get_SharesOrigin" when Exit >= Entry && Exit <= Bar => Initial,
        "get_ChangeInfos" when Exit >= Entry && Exit <= Bar => Changes,
        "get_SharesChange" => Delta,
        _ => throw new InvalidOperationException($"Unexpected access to {m.Name} on bar {Bar}")
    };
}
