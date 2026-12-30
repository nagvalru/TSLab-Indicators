using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

var block = new PositionProfitPerContract();
var position = DispatchProxy.Create<IPosition, Sample>();
var sample = (Sample)position;
var security = DispatchProxy.Create<ISecurity, Sample>();
sample.Security = security;
int checks = 0;
void Check(double value, double expected)
{
    checks++;
    if (!double.IsFinite(value) || Math.Abs(value - expected) > 1e-10 * Math.Max(1, Math.Abs(expected)))
        throw new Exception($"Case {checks}: expected {expected:R}, got {value:R}");
}

Check(block.Execute(null, 0), 0);
Check(block.Execute(position, -1), 0);
Check(block.Execute(position, 1), 0);
foreach (int lot in new[] { 1, 10, 100 })
{
    ((Sample)security).Lot = lot;
    foreach (var size in new[] { 0.001, 0.5, 1.0, 3.0, 10.0 })
    foreach (var direction in new[] { -1d, 1d })
    {
        sample.Initial = size;
        sample.Balance = direction * size;
        foreach (var move in new[] { -110.5, -0.003, 0.0, 0.003, 43.7 })
        {
            sample.Floating = move * sample.Balance * lot;
            Check(block.Execute(position, 2), move * direction);
            Check(block.Execute(position, 4), move * direction);
        }

        // Add twice the initial quantity, then close half of the new balance.
        sample.Changes = [Change(3, -1, 2 * direction * size), Change(-1, 4, -1.5 * direction * size)];
        sample.Balance = 1.5 * direction * size;
        sample.Floating = 12 * sample.Balance * lot;
        Check(block.Execute(position, 4), 12 * direction);
        sample.Net = -11.25 * size * 3 * lot;
        Check(block.Execute(position, 5), -11.25);
        Check(block.Execute(position, 10), -11.25);
        sample.Changes = [];
        sample.Net = 3.5 * size * lot;
        Check(block.Execute(position, 5), 3.5);
    }
}

((Sample)security).Lot = 1;
sample.Initial = 3;
sample.Changes = [Change(-1, 3, -2)];
sample.Net = -46.50115;
Check(block.Execute(position, 5), -46.50115 / 3);
sample.Balance = -3;
sample.Floating = -131.1;
Check(block.Execute(position, 2), -43.7);
sample.Active = true;
Check(block.Execute(position, 8), 0); // No final result yet.
sample.Active = false;
sample.Exit = -1;
Check(block.Execute(position, 8), 0);
sample.Exit = 5;
sample.Changes = [];
foreach (double bad in new[] { 0, double.NaN, double.PositiveInfinity })
{
    sample.Balance = sample.Initial = bad;
    Check(block.Execute(position, 3), 0);
    Check(block.Execute(position, 5), 0);
}
sample.Balance = sample.Initial = 2;
foreach (int bad in new[] { 0, -1 })
{
    ((Sample)security).Lot = bad;
    Check(block.Execute(position, 3), 0);
    Check(block.Execute(position, 5), 0);
}
((Sample)security).Lot = 10;
sample.Net = sample.Floating = double.NaN;
Check(block.Execute(position, 3), 0);
Check(block.Execute(position, 5), 0);
sample.Floating = 20;
sample.Balance = double.Epsilon;
Check(block.Execute(position, 3), 0);
Console.WriteLine($"Profit per Contract: {checks} checks passed.");

static IPositionInfo Change(int entry, int exit, double volume)
{
    var change = DispatchProxy.Create<IPositionInfo, Sample>();
    var record = (Sample)change;
    record.Entry = entry;
    record.Exit = exit;
    record.Delta = volume;
    return change;
}

public class Sample : DispatchProxy
{
    public ISecurity? Security;
    public int Entry = 2, Exit = 5, Lot;
    public bool Active;
    public double Initial, Balance, Floating, Net, Delta;
    public IPositionInfo[] Changes = [];

    protected override object? Invoke(MethodInfo? method, object?[]? args) => method!.Name switch
    {
        "get_EntryBarNum" => Entry,
        "get_ExitBarNum" => Exit,
        "get_IsActive" => Active,
        "IsActiveForBar" => (int)args![0]! is >= 2 and <= 4,
        "get_Security" => Security,
        "get_LotSize" => Convert.ChangeType(Lot, method.ReturnType),
        "get_SharesOrigin" => Initial,
        "get_SharesChange" => Delta,
        "get_ChangeInfos" => Changes,
        "GetShares" when (int)args![0]! is >= 2 and <= 4 => Balance,
        "OpenProfit" when (int)args![0]! is >= 2 and <= 4 => Floating,
        "Profit" when !Active && Exit >= Entry => Net,
        _ => throw new InvalidOperationException($"Unexpected position access: {method.Name}")
    };
}
