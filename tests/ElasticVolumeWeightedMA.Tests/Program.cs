using TSLabIndicators;

static void Require(bool ok, string error)
{
    if (!ok) throw new Exception(error);
}

static void Match(IList<double> got, IList<double> expected)
{
    Require(got.Count == expected.Count, "Length");
    for (int i = 0; i < got.Count; i++)
        Require(got[i].Equals(expected[i]) || Math.Abs(got[i] - expected[i]) <= 1e-10 * Math.Max(1, Math.Abs(expected[i])),
            $"Bar {i}: {got[i]:R} vs {expected[i]:R}");
}

// Independent direct window sums and a weighted combination of the two prices.
static double[] Reference(double[] x, double[] v, int period)
{
    var y = new double[x.Length];
    int start = 0;
    for (int i = 0; i < x.Length; i++)
    {
        if (!double.IsFinite(x[i]) || !double.IsFinite(v[i]) || v[i] < 0)
        {
            y[i] = double.NaN;
            start = i + 1;
            continue;
        }
        if (i == start) { y[i] = x[i]; continue; }
        double sum = 0;
        for (int j = Math.Max(start, i - period + 1); j <= i; j++) sum += v[j];
        y[i] = sum > 0 ? (y[i - 1] * (sum - v[i]) + x[i] * v[i]) / sum : y[i - 1];
    }
    return y;
}

var block = new ElasticVolumeWeightedMA();
Require(block.VolumePeriod == 30, "Default period");
Match(block.Execute([], []), []);
Match(block.Execute([5], [0]), [5]);
Match(block.Execute([10, 14, 20, 2], [3, 1, 0, 4]), [10, 11, 11, 6.5]);
Match(block.Execute([7, 9, 3, 21], [0, 0, 0, 1]), [7, 7, 7, 21]);
Match(block.Execute([5, double.NaN, 8, 4, 2], [1, 1, 0, 0, 1]), [5, double.NaN, 8, 8, 2]);
Match(block.Execute([1, 2, 3, 4, 5], [1, -1, 1, double.PositiveInfinity, 2]), [1, double.NaN, 3, double.NaN, 5]);
Match(block.Execute([1, 3, 5], [double.MaxValue, double.MaxValue, double.MaxValue]), [1, 2, 3]);
Match(block.Execute([double.MaxValue, -double.MaxValue], [1, 1]), [double.MaxValue, 0]);
try { block.Execute([1], []); throw new Exception("Length mismatch"); }
catch (ArgumentException) { }
try { block.Execute(null!, []); throw new Exception("Missing series"); }
catch (ArgumentNullException) { }

var flat = Enumerable.Repeat(50d, 250).ToArray();
var units = Enumerable.Repeat(1d, flat.Length).ToArray();
var zeros = new double[flat.Length];
Match(block.Execute(flat, units), flat);
Match(block.Execute(flat, zeros), flat);
var pulse = flat.ToArray();
pulse[130] = 105;
var larger = units.ToArray();
larger[130] = 100;
var first = block.Execute(pulse, units);
var second = block.Execute(pulse, larger);
Require(Math.Abs(first[130] - (50 + 55d / 30)) < 1e-10, "Unit volume");
Require(Math.Abs(second[130] - (50 + 5500d / 129)) < 1e-10, "Independent volume");
Match(block.Execute(pulse, units), first);
Require(second[160] > 50 && second[160] < second[159], "Price persists after volume expiry");
var sparse = new double[250];
sparse[0] = 1;
sparse[130] = 1;
Require(block.Execute(pulse, sparse)[130] == 105, "Restart after no trades");
var huge = units.ToArray();
huge[100] = 1e28;
Match(block.Execute(pulse, huge), Reference(pulse, huge, 30));

int checkedPoints = 0;
var rng = new Random(63065);
foreach (int p in Enumerable.Range(0, 19).Select(i => 10 + 5 * i).Append(17))
{
    block.VolumePeriod = p;
    var x = Enumerable.Range(0, 1900).Select(i => 200 + rng.NextDouble() * 15).ToArray();
    var v = Enumerable.Range(0, x.Length).Select(i => i % 11 == 0 || i is >= 250 and <= 360 ? 0d : rng.NextDouble() * 35).ToArray();
    x[175] = double.NaN;
    x[535] = double.PositiveInfinity;
    v[576] = -1;
    v[1723] = double.NaN;
    var y = block.Execute(x, v);
    Match(y, Reference(x, v, p));
    Match(block.Execute(x, v.Select(t => t * 1e3).ToArray()), y);
    checkedPoints += y.Count * 2;
    foreach (int n in new[] { 1, p - 1, p, p + 1, 175, 176, 177, 395, 580, x.Length - 1 })
    {
        Match(block.Execute(x[..n], v[..n]), y.Take(n).ToArray());
        checkedPoints += n;
    }
}
foreach (int p in new[] { -1, 1000 })
{
    block.VolumePeriod = p;
    Match(block.Execute(pulse, units), Reference(pulse, units, Math.Clamp(p, 10, 100)));
}
Console.WriteLine($"EVWMA OK. {checkedPoints} reference, scale and prefix values, 20 periods plus edge cases.");
