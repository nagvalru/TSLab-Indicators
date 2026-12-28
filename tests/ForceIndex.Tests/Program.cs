using System.Text.Json;
using TSLab.Script.Helpers;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new InvalidOperationException(detail);
    ++checks;
}
void Compare(IList<double> got, IList<double> expected, string label)
{
    Check(got.Count == expected.Count, label);
    for (int i = 0; i < got.Count; ++i)
        Check(got[i].Equals(expected[i]), $"{label} bar {i + 1}: {got[i]:R} vs {expected[i]:R}");
}
void Throws<T>(Action action) where T : Exception
{
    try { action(); throw new InvalidOperationException("Expected " + typeof(T).Name); }
    catch (T) { ++checks; }
}

var handler = new ForceIndex();
Check(handler.Period == 20, "default");
Throws<ArgumentNullException>(() => handler.Execute(null!, []));
Throws<ArgumentNullException>(() => handler.Execute([], null!));
Throws<ArgumentException>(() => handler.Execute([1, 2], [1]));
Throws<ArgumentException>(() => handler.Execute([1], [1, 2]));
foreach (int n in new[] { int.MinValue, -1, 0 })
    Throws<ArgumentOutOfRangeException>(() => new ForceIndex { Period = n }.Execute([1], [1]));

handler.Period = 3;
Compare(handler.Execute([], []), [], "empty");
Compare(handler.Execute([10], [50]), [0], "single");
Compare(handler.Execute([10, 10, 10], [1, 2, 20]), [0, 0, 0], "constant");
Compare(handler.Execute([100, 110, 110, 110], [1, 1, 0, 20]), [0, 5, 0, 25], "volume spike");
Compare(handler.Execute([100, 110, 110, 110], [1, 1, 1, 1]), [0, 5, 2.5, 1.25], "decay");
Compare(handler.Execute([10, 12, 8], [3, 10, 2]), [0, 10, -3], "EMA before volume");
foreach (double gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    Compare(handler.Execute([100, 110, gap, 100, 120, 125], [1, 2, 3, 4, 5, 6]),
        [0, 10, double.NaN, 0, 50, 45], "restart price");
    Compare(handler.Execute([100, 110, 111, 100, 120, 125], [1, 2, gap, 4, 5, 6]),
        [0, 10, double.NaN, -16, 40, 39], "continue after volume gap");
}
Compare(handler.Execute([3, 4, 5], [-2, 0, 2]), [double.NaN, 0, 1.5], "bad volume");
handler.Period = int.MaxValue;
Compare(handler.Execute([0, 1], [1, 1]), [0, 1.0 / (1L << 30)], "largest period");
handler.Period = 1;
Compare(handler.Execute([1e25, 1, 3], [0, 0, 5]), [0, 0, 10], "identity EMA");
Compare(handler.Execute([-double.MaxValue, double.MaxValue], [1, .5]), [0, double.MaxValue], "extremes");

void Matrix(double[] prices, double[] volumes)
{
    // Use the built-in TSLab EMA and multiply the difference separately.
    foreach (int n in Enumerable.Range(1, 100).Concat(new[] { 101, 200, 400, 685, 686 }))
    {
        handler.Period = n;
        var avg = Series.EMA((IReadOnlyList<double>)prices, n);
        var expected = new double[prices.Length];
        for (int i = 1; i < expected.Length; i++)
            expected[i] = (avg[i] - avg[i - 1]) * volumes[i];
        Compare(handler.Execute(prices, volumes), expected, $"EMA and volume, N={n}");
    }
}
var rng = new Random(157);
var price = Enumerable.Range(0, 685).Select(i => 1000 + rng.Next(-100, 101) / 8d).ToArray();
var volume = Enumerable.Range(0, 685).Select(i => i % 20 == 0 ? 0 : rng.Next(1, 5000) / 2d).ToArray();
Matrix(price, volume);
handler.Period = 20;
var all = handler.Execute(price, volume);
for (int length = 0; length <= price.Length; ++length)
    Check(handler.Execute(price[..length], volume[..length]).SequenceEqual(all.Take(length)), "closed bars");
var doubled = volume.Select(v => 2 * v).ToArray();
Compare(handler.Execute(price, doubled), all.Select(v => 2 * v).ToArray(), "volume scale");
price[13] += 100;
var changed = handler.Execute(price, volume);
Check(changed[13] != all[13], "changed input, same array");
price[13] -= 100;
Compare(handler.Execute(price, volume), all, "separate calls");
if (args.Length != 0)
{
    using var json = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    double[] SeriesFromLab(string name) =>
        json.RootElement.GetProperty(name).EnumerateArray().Select(e => e.GetDouble()).ToArray();
    var c = SeriesFromLab("Closing");
    var v = SeriesFromLab("Qty");
    Matrix(c, v);
    foreach (int n in new[] { 1, 2, 13, 20, 50, 100, 200 })
    {
        handler.Period = n;
        Compare(handler.Execute(c, v), SeriesFromLab("Force" + n), "Lab " + n);
    }
    Console.WriteLine($"Lab bars={c.Length}, 105 periods, 7 Lab constructions.");
}
Console.WriteLine($"Force Index passed {checks} checks.");
