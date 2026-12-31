using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

int checks = 0;
void Require(bool ok, string id)
{
    if (!ok) throw new InvalidOperationException(id);
    ++checks;
}

var block = new CandleBodyComparison();
var start = new DateTime(2026, 12, 31);
IDataBar Bar(int i, double o, double c) => new DataBar(start.AddMinutes(i), o,
    Math.Max(o, c) + i + 1, Math.Min(o, c) - 2, c, 5 + i, 100 + i);
void Check(double coefficient, IDataBar[] bars, params double[] expected)
{
    block.Coef = coefficient;
    var input = Feed.New(bars);
    var actual = block.Execute(input);
    Require(actual.Count == bars.Length && actual.SequenceEqual(expected), $"Case {coefficient}: {string.Join(",", actual)}");
}
Require(block.Coef == 2, "Default");
Check(2, []);
Check(2, [Bar(0, -10, -5)], 0);
Check(2, [Bar(0, 100, 100.1), Bar(1, 100, 100.2)], 0, 0);
Check(2, [Bar(0, 100, 100.1), Bar(1, 100, Math.BitIncrement(100.2))], 0, 1);
Check(2, [Bar(0, 100, 100.1), Bar(1, 100, Math.BitDecrement(100.2))], 0, 0);
Check(2, [Bar(0, 12, 11), Bar(1, 9, 9.5), Bar(2, 13, 14), Bar(3, 10, 7)], 0, 0, 0, 1);
Check(2, [Bar(0, 0, 0), Bar(1, 3, 3), Bar(2, 0, double.Epsilon), Bar(3, 0, 3 * double.Epsilon)], 0, 0, 1, 1);
Check(2, [Bar(0, -1e-100, 0), Bar(1, 0, 2e-100), Bar(2, 0, -1e100)], 0, 0, 1);
Check(2, [Bar(0, 0, 1e308), Bar(1, double.MaxValue, -double.MaxValue)], 0, 1);
Check(2, [Bar(0, 1, 2), Bar(1, double.NaN, 0), Bar(2, 1, 6), Bar(3, 6, 18)], 0, 0, 0, 1);
Check(1.75, [Bar(0, -1, 0), Bar(1, 0, 1.751)], 0, 1);
Check(1.7501, [Bar(0, 0, 1), Bar(1, 0, 1.7501)], 0, 0);
Check(2.000000000001, [Bar(0, 0, 1), Bar(1, 0, 2.0000000000005)], 0, 0);
var random = new Random(340);
var grid = Enumerable.Range(0, 2000).Select(i =>
{
    int o = random.Next(-100000, 100000);
    int body = random.Next(-30, 31);
    return (Open: o, Body: body);
}).ToArray();
var sample = grid.Select((v,i) => Bar(i, v.Open / 100.0, (v.Open + v.Body) / 100.0)).ToArray();
var snapshot = sample.Select(x => (x.Open, x.Close)).ToArray();
for (int direction = -1; direction <= 1; direction += 2)
{
    double stepped = direction == 1 ? 1.5 : 3;
    for (int j = 0; j <= 15; ++j)
    {
        int tenths = direction == 1 ? 15+j : 30-j;
        double exact = tenths / 10.0;
        foreach (double value in new[] { stepped, exact })
        {
            foreach (double sign in new[] { 1.0, -1.0 })
            foreach (double price in new[] { Math.BitDecrement(exact), exact, Math.BitIncrement(exact) })
                Check(value, [Bar(0, 0, -sign), Bar(1, 0, sign * price)], 0, price > exact ? 1 : 0);
            block.Coef = value;
            var output = block.Execute(Feed.New(sample));
            Require(output.Count == grid.Length && output[0] == 0, "Output shape");
            for (int i = 1; i < grid.Length; ++i)
            {
                bool larger = 10 * Math.Abs(grid[i].Body) > tenths * Math.Abs(grid[i - 1].Body);
                Require(output[i] == (larger ? 1 : 0), $"Cent grid {i} / {tenths}");
            }
            foreach (int n in new[] { 1, 2, 19, 543 })
                Require(block.Execute(Feed.New(sample[..n])).SequenceEqual(output.Take(n)), "Stable prefix");
        }
        stepped += direction * 0.1;
    }
}
Require(snapshot.SequenceEqual(sample.Select(x => (x.Open, x.Close))), "Source unchanged");
foreach (double k in new[] { 1.4999, 3.0001, double.NaN, double.PositiveInfinity })
{
    block.Coef = k;
    try { block.Execute(Feed.New(sample)); throw new InvalidOperationException("Bad settings accepted"); }
    catch (ArgumentOutOfRangeException) { ++checks; }
}
Console.WriteLine($"CandleBodyComparison: {checks} checks passed.");

public class Feed : DispatchProxy
{
    private IDataBar[] bars = [];
    public static ISecurity New(IDataBar[] data)
    {
        var instance = Create<ISecurity, Feed>();
        ((Feed)(object)instance).bars = data;
        return instance;
    }

    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? bars : throw new NotSupportedException(m?.Name);
}
