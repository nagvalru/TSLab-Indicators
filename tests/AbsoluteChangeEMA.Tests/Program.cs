using System.Text.Json;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new InvalidOperationException(detail);
    checks++;
}

void Equal(double expected, double observed, int period, int bar)
{
    if (!expected.Equals(observed) && (!double.IsFinite(observed) ||
        !double.IsFinite(expected) || observed < 0 ||
        Math.Abs(expected - observed) > 5e-14 * Math.Max(1, Math.Abs(expected))))
        throw new InvalidOperationException($"Period {period}, bar {bar}: expected {expected:R}, got {observed:R}");
    checks++;
}

// Independent weights in decimal on exactly representable test prices.
void Verify(decimal?[] x, int n)
{
    var input = x.Select(v => v.HasValue ? (double)v.Value : double.NaN).ToArray();
    var block = new AbsoluteChangeEMA { Period = n };
    var result = block.Execute(Array.AsReadOnly(input));
    Check(result.Count == x.Length, "length");
    decimal y = 0;
    for (int i = 0; i < x.Length; i++)
    {
        if (x[i] is not decimal price)
        {
            Equal(double.NaN, result[i], n, i);
            continue;
        }
        y = i == 0 || x[i-1] is not decimal previous
            ? 0 : ((n-1) * y + 2 * Math.Abs(price - previous)) / (n+1);
        Equal((double)y, result[i], n, i);
    }
    foreach (var len in new[] { 0, 1, 2, n-1, n, n+1, 101, 193, input.Length-1 })
    {
        if (len < 0 || len > input.Length) continue;
        var prefix = block.Execute(input[..len]);
        Check(prefix.SequenceEqual(result.Take(len)), "later bars changed history");
    }
}

var handler = new AbsoluteChangeEMA();
Check(handler.Period == 14, "default");
try { handler.Execute(null!); throw new Exception("null input"); }
catch (ArgumentNullException) { checks++; }
foreach (int p in new[] { int.MinValue, 0, 1, 4, 101, int.MaxValue })
{
    try { new AbsoluteChangeEMA { Period = p }.Execute(new[] { 1d }); throw new Exception("period"); }
    catch (ArgumentOutOfRangeException) { checks++; }
}
Check(handler.Execute(new[] { 7d, 10, 7 })[1] == 3 * (2d / 15), "first change");
var rng = new Random(194);
var walk = Enumerable.Range(0, 4096).Select(i => i % 367 == 3 ? (decimal?)null : rng.Next(-500000, 500001) / 8m).ToArray();
var pulse = Enumerable.Range(0, 600).Select(i => (decimal?)(i == 50 ? 1.125m : 0.125m)).ToArray();
var linear = Enumerable.Range(0, 500).Select(i => (double)i * 4).ToArray();
var alternating = linear.Select((_, i) => (double)(i % 2) * 4).ToArray();
var gap = new[] { double.NaN, 1d, 2, double.NaN, 90, 92, double.PositiveInfinity, double.NegativeInfinity, -8, -9 };
for (int n = 5; n <= 100; ++n)
{
    Verify([], n);
    Verify(walk, n);
    Verify(pulse, n);
    handler.Period = n;
    Check(handler.Execute(Enumerable.Repeat(50102.1, 320).ToArray()).All(y => y == 0), "flat");
    Check(handler.Execute(linear).SequenceEqual(handler.Execute(alternating)), "direction");
    var y = handler.Execute(gap);
    double k = 2d / (n + 1);
    Check(y.SequenceEqual(new[] { double.NaN, 0, k, double.NaN, 0, k*2, double.NaN, double.NaN, 0, k }), "gap");
    var a = new[] { 1d, Math.BitIncrement(1d), 1d };
    Check(handler.Execute(a)[1] > 0, "one ULP");
    a[1] = 1;
    Check(handler.Execute(a).All(v => v == 0), "stale result");
    double top = double.MaxValue;
    var huge = Enumerable.Range(0, 1024).Select(i => i >= 256 || i % 2 != 0 ? top : -top).ToArray();
    var actual = handler.Execute(huge);
    var normalized = handler.Execute(huge.Select(v => v/top).ToArray());
    for (int i = 0; i < huge.Length; i++) Equal(normalized[i] * top, actual[i], n, i);
    Check(double.IsPositiveInfinity(actual[254]) && double.IsFinite(actual[^1]), "overflow recovery");
}

if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var closes = file.RootElement.GetProperty("Src").EnumerateArray().Select(b => b.GetProperty("close").GetDouble()).ToArray();
    var steps = closes.Skip(1).Zip(closes, (b,a) => Math.Abs(b-a)).Prepend(0d).ToArray();
    for (int n = 5; n <= 100; ++n)
    {
        handler.Period = n;
        var a = handler.Execute(closes);
        var standard = TSLab.Script.Helpers.Series.EMA((IReadOnlyList<double>)steps, n);
        for (int i = 0; i < a.Count; i++) Equal(standard[i], a[i], n, i);
    }
}
Console.WriteLine($"AbsoluteChangeEMA: {checks} checks passed.");
