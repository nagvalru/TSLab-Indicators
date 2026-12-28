using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLab.DataSource;
using TSLabIndicators;

int checks = 0;
var block = new SSL();
static ISecurity Source(IDataBar[] bars)
{
    var instrument = DispatchProxy.Create<ISecurity, BarSource>();
    ((BarSource)(object)instrument).Bars = bars;
    return instrument;
}

static IDataBar Bar(double o, double h, double l, double c) =>
    new DataBar(new DateTime(2026, 12, 10), o, h, l, c, 1, 0);

IList<double> Run(IDataBar[] bars, int period = 10)
{
    block.Lb = period;
    var values = block.Execute(Source(bars));
    if (values.Count != bars.Length) throw new Exception("length");
    return values;
}

void Check(double value, double expected, string id)
{
    if (!value.Equals(expected) && (!double.IsFinite(value) || !double.IsFinite(expected) || Math.Abs(value - expected) > 1e-9)) throw new Exception($"{id}: got {value:R}, expected {expected:R}");
    checks++;
}


// Independent benchmark: sum complete chronological slices as decimals and
// check both boundaries every time, including during the partial first window.
void Verify(IDataBar[] bars, int period)
{
    var output = Run(bars, period);
    bool up = true;
    if (bars.Length > 0) Check(output[0], double.NaN, "first");
    for (int i = 1; i < bars.Length; i++)
    {
        int count = Math.Min(period, i);
        decimal high = 0, low = 0;
        for (int j = i - count; j < i; ++j)
        {
            high += (decimal)bars[j].High;
            low += (decimal)bars[j].Low;
        }
        decimal x = count * (decimal)bars[i].Close;
        if (x > high) up = true;
        if (x < low) up = false;
        Check(output[i], (double)((up ? low : high) / count), $"Lb={period} i={i}");
    }
}

Check(block.Lb, 10, "default");
try { block.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { }
Verify([], 10);
var points = new[] { Bar(100, 101, 99, 100), Bar(97, 98, 96, 97), Bar(103, 104, 102, 103), Bar(100, 105, 95, 100) };
var one = Run(points, 1);
Check(one[0], double.NaN, "no earlier bars");
Check(one[1], 101, "gap down");
Check(one[2], 96, "gap up");
Check(one[3], 104, "close below previous low");
var neutral = Enumerable.Repeat(Bar(100, 101, 99, 100), 200).ToArray();
Verify(neutral, 100);
Check(Run([.. neutral[..10], Bar(100, 101, 65, 98)])[10], 101, "new low must not move prior band");
Check(Run([.. neutral[..10], Bar(100, 101, 65, 99)])[10], 99, "equal low");
var inside = Run([.. neutral[..10], Bar(100, 105, 65, 98), Bar(100, 102, 98, 100)]);
Check(inside[11], 101.4, "keep side, update average");

// Decimal equality, genuine breaks one double apart, and a later tie
// retaining the other side of the channel.
var t1 = Bar(10.2, 10.3, 10.1, 10.2);
var t2 = Bar(10.3, 10.5, 10.3, 10.3);
Check(Run([t1, t2, Bar(10.2, 10.5, 10, 10.2)])[2], 10.2, "decimal tie");
Check(Run([t1, t2, Bar(10.2, 10.5, 10, Math.BitDecrement(10.2))])[2], 10.4, "below");
var previous = new[] { Bar(12, 12, 12, 12), t1, t2 };
Check(Run([.. previous, Bar(10.4, 11, 10, 10.4)], 2)[3], 10.4, "upper tie");
Check(Run([.. previous, Bar(10.4, 11, 10, Math.BitIncrement(10.4))], 2)[3], 10.2, "above");
var max = Bar(0, double.MaxValue, -double.MaxValue, 0);
Check(Run(Enumerable.Repeat(max, 121).ToArray(), 100)[120], -double.MaxValue, "large range");
var random = new Random(190);
var sample = Enumerable.Range(0, 512).Select(i =>
{
    int ticks = random.Next(9980, 10020);
    return Bar(ticks / 10d, (ticks + random.Next(7)) / 10d, (ticks - random.Next(7)) / 10d, ticks / 10d);
}).ToArray();
var copy = sample.ToArray();
for (int p = 1; p <= 100; ++p) Verify(sample, p);
var all = Run(sample);
for (int len = 0; len < 120; ++len)
    if (!Run(sample[..len]).SequenceEqual(all.Take(len))) throw new Exception("prefix");
if (!Run(sample, 0).SequenceEqual(Run(sample, 1)) || !Run(sample, 101).SequenceEqual(Run(sample, 100)))
    throw new Exception("limits");
foreach (var bad in new[] { Bar(0, double.NaN, 0, 0), Bar(0, 1, double.NegativeInfinity, 0), Bar(0, 1, 0, double.NaN) })
{
    var v = Run([.. points, bad, .. sample]);
    Check(v[points.Length], double.NaN, "gap");
    if (!v.Skip(points.Length + 1).SequenceEqual(all)) throw new Exception("restart");
}
if (!copy.SequenceEqual(sample)) throw new Exception("input changed");
if (args.Length != 0)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var bars = data.RootElement.GetProperty("Src").EnumerateArray().Select(b => Bar(
        b.GetProperty("open").GetDouble(), b.GetProperty("high").GetDouble(),
        b.GetProperty("low").GetDouble(), b.GetProperty("close").GetDouble())).ToArray();
    for (int p = 1; p <= 100; ++p) Verify(bars, p);
}
Console.WriteLine($"SSL: {checks} checks passed.");

public class BarSource : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object Invoke(MethodInfo? method, object?[]? args) =>
        method?.Name == "get_Bars" ? Bars : throw new NotSupportedException(method?.Name);
}
