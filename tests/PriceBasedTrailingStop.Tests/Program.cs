using System.Reflection;
using TSLab.Script;
using TSLabIndicators;

var position = DispatchProxy.Create<IPosition, Probe>();
var p = (Probe)(object)position;
var symbol = DispatchProxy.Create<ISecurity, Probe>();
var data = (Probe)(object)symbol;
p.Symbol = symbol;
var block = new PriceBasedTrailingStop();
int checks = 0;
void Check(double value, double expected)
{
    if (value != expected) throw new Exception($"bar calculation: {value:R}, expected {expected:R}");
    checks++;
}
void Invalid(string field)
{
    try { block.Execute(position, 0); }
    catch (ArgumentOutOfRangeException error) when (error.ParamName == field) { checks++; return; }
    throw new Exception(field);
}
Check(block.TrailLoss, 50);
Check(block.UseHighOrLow, 0);
Check(block.Execute(null, 0), 0);
Check(block.Execute(position, -1), 0);
Check(block.Execute(position, 0), 0);
p.Stop = 980;
Check(block.Execute(position, 0), 980);
p.Symbol = null;
Check(block.Execute(position, 2), 980);
p.Symbol = symbol;
p.First = 2;
Check(block.Execute(position, 1), 0);
p.First = -1;
Check(block.Execute(position, 1), 0);
p.First = 0;
p.Active = false;
Check(block.Execute(position, 1), 0);
p.Active = true;
foreach (double d in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity, 0, Math.BitDecrement(10), Math.BitIncrement(600) })
{
    block.TrailLoss = d;
    Invalid(nameof(block.TrailLoss));
}
block.TrailLoss = 50;
foreach (int k in new[] { -2, 2, int.MinValue, int.MaxValue })
{
    block.UseHighOrLow = k;
    Invalid(nameof(block.UseHighOrLow));
}
block.UseHighOrLow = 0;
data.Close.Add(double.NaN);
data.Close.Add(double.PositiveInfinity);
data.Close.Add(double.NegativeInfinity);
for (int i = 0; i < 4; i++) Check(block.Execute(position,i), 980);
p.Stop = double.NaN;
Check(block.Execute(position,1), 0);
data.Close.Clear();
var rng = new Random(281);
for (int i = 0; i < 1200; i++)
{
    double close = rng.Next(-9600, 9600) / 8d;
    data.Close.Add(close);
    data.Low.Add(close - rng.Next(0, 800) / 8d);
    data.High.Add(close + rng.Next(0, 800) / 8d);
}
foreach (bool buy in new[] { false, true })
foreach (int mode in new[] { -1, 0, 1 })
foreach (double gap in Enumerable.Range(1,60).Select(x => 10d*x).Append(31.625))
{
    p.Buy = buy;
    block.TrailLoss = gap;
    block.UseHighOrLow = mode;
    var series = mode == 0 ? data.Close : mode < 0 ? data.Low : data.High;
    for (int i = 0; i < series.Count; i++)
    {
        double calc = (double)((decimal)series[i] - (buy ? 1 : -1)*(decimal)gap);
        foreach (double active in new[] { 0, calc, Math.BitIncrement(calc), Math.BitDecrement(calc), 20.25, -20.25, double.NaN })
        {
            p.Stop = active;
            bool useActive = double.IsFinite(active) && active != 0 && (buy ? active > calc : active < calc);
            Check(block.Execute(position,i), useActive ? active : calc);
        }
    }
    double best = series[0];
    p.Stop = 0;
    for (int i = 0; i < series.Count; i++)
    {
        if (buy ? series[i] > best : series[i] < best) best = series[i];
        var level = block.Execute(position,i);
        Check(level, best + (buy ? -gap : gap));
        p.Stop = level;
        if (level == 0 && i+1 < series.Count) best = series[i+1];
    }
}
Console.WriteLine($"Passed {checks} checks.");

public class Probe : DispatchProxy
{
    public ISecurity? Symbol;
    public bool Active = true, Buy;
    public int First;
    public double Stop;
    public List<double> High = new(), Low = new(), Close = new();
    protected override object? Invoke(MethodInfo? m, object?[]? args) => m!.Name switch
    {
        "get_Security" => Symbol,
        "get_IsLong" => Buy,
        "get_EntryBarNum" => First,
        "IsActiveForBar" => Active,
        "GetStop" => Stop,
        "get_ClosePrices" => Close,
        "get_HighPrices" => High,
        "get_LowPrices" => Low,
        _ => throw new NotSupportedException(m.Name)
    };
}
