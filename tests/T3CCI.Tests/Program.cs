using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLabIndicators;

var model = new T3CCI();
if ((model.CCI_Period, model.T3_Period, model.T3_Hot) != (14, 3, 0.618))
    throw new Exception("Defaults");
var security = DispatchProxy.Create<ISecurity, Feed>();
var feed = (Feed)(object)security;
int checks = 0;
IList<double> Run(Bar[] rows, int n = 14, int t = 3, double hot = 0.618)
{
    feed.High = Array.ConvertAll(rows, r => r.High);
    feed.Low = Array.ConvertAll(rows, r => r.Low);
    feed.Close = Array.ConvertAll(rows, r => r.Close);
    (model.CCI_Period, model.T3_Period, model.T3_Hot) = (n, t, hot);
    var result = model.Execute(security);
    if (result.Count != rows.Length) throw new Exception("Length");
    ++checks;
    return result;
}
void Check(double value, double expected, double tolerance = 0)
{
    if (!value.Equals(expected) && (!double.IsFinite(value) || !double.IsFinite(expected)
            || Math.Abs(value - expected) > tolerance))
        throw new Exception($"Got {value:R}, expected {expected:R}");
    ++checks;
}

// Direct decimal reference: rescan typical prices, calculate the mean
// absolute deviation, then expand Tillson's polynomial over six EMAs.
void Verify(Bar[] rows, bool sweep)
{
    var p = Array.ConvertAll(rows, x => ((decimal)x.High + (decimal)x.Low + (decimal)x.Close) / 3m);
    for (int n = 3; n <= 20; ++n)
    {
        var cci = new decimal[p.Length];
        for (int i = n; i < p.Length; ++i)
        {
            decimal sum = 0;
            for (int j = i + 1 - n; j <= i; ++j) sum += p[j];
            decimal mean = sum / n, mad = 0;
            for (int j = i + 1 - n; j <= i; ++j) mad += Math.Abs(p[j] - mean);
            if (mad > 0) cci[i] = (p[i] - mean) / (0.015m * (mad / n));
        }
        for (int t = 3; t <= 20; ++t)
        {
            var e = new decimal[6];
            decimal k = 2m / (1 + (t + 1m) / 2);
            decimal[] factors = sweep ? [0m, 0.01m, 0.618m, 0.99m, 1m] : [0.618m];
            var results = Array.ConvertAll(factors, h => Run(rows, n, t, (double)h));
            for (int i = 0; i < rows.Length; ++i)
            {
                decimal x = cci[i];
                for (int j = 0; j < e.Length; ++j)
                    x = e[j] = k * x + (1 - k) * e[j];
                for (int q = 0; q < factors.Length; ++q)
                {
                    decimal v = factors[q], u = 1 + v;
                    decimal expected = u*u*u*e[2] - 3*v*u*u*e[3] + 3*v*v*u*e[4] - v*v*v*e[5];
                    Check(results[q][i], (double)expected, i < n ? 0 : 1e-10);
                }
            }
        }
    }
}

Bar Flat(double x) => new(x, x, x);
Bar[] Constant(double x) => Enumerable.Repeat(Flat(x), 320).ToArray();
for (int length = 0; length <= 14; ++length)
    foreach (var x in Run(Enumerable.Range(0, length).Select(i => Flat(i)).ToArray())) Check(x, 0);
foreach (double price in new[] { 0, 0.1, 50.3, 50102.1, -0.003, 1e-16, 1e308 })
    for (int n = 3; n <= 20; ++n)
        foreach (var x in Run(Constant(price), n, n, 0.618)) Check(x, 0);

var equal = Enumerable.Range(0, 130).Select(i => i % 2 == 0 ?
    new Bar(50.4, 50.2, 50.3) : new Bar(50.6, 50.1, 50.2)).ToArray();
foreach (var x in Run(equal)) Check(x, 0);
var pulse = Constant(50102.1);
pulse[50] = Flat(50103.1);
var line = Run(pulse);
if (line[50] <= 0 || line[64] == 0 || Math.Abs(line[^1]) > 1e-90) throw new Exception("Decay");
Verify(pulse, true);
var varied = Enumerable.Range(0, 340).Select(i => new Bar(
    50 + (i*37%43)/10.0, 42 + (i*53%33)/10.0, 46 + (i*83%245)/100.0)).ToArray();
Verify(varied, true);
var data = Run(varied);
foreach (int k in new[] { 2, 14, 15, 20, 33, 155, 339 })
{
    var prefix = Run(varied[..k]);
    for (int i = 0; i < k; ++i) Check(prefix[i], data[i]);
}
foreach (double bad in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
    foreach (var gap in new[] { new Bar(bad, 4, 5), new Bar(6, bad, 5), new Bar(6, 4, bad) })
    {
        var interrupted = Run([.. varied, gap, .. varied]);
        Check(interrupted[varied.Length], double.NaN);
        for (int i = 0; i < data.Count; ++i) Check(interrupted[i + varied.Length + 1], data[i]);
    }
var unit = Constant(0);
unit[50] = Flat(1);
var reference = Run(unit);
foreach (double x in new[] { 1e16, 1e-16, 0.1, -4.7, 1e300, double.Epsilon })
{
    var tiny = Constant(x);
    tiny[50] = Flat(Math.BitIncrement(x));
    var output = Run(tiny);
    for (int i = 0; i < output.Count; ++i) Check(output[i], reference[i], 1e-11);
}
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    Verify(file.RootElement.GetProperty("Src").EnumerateArray().Select(b => new Bar(
        b.GetProperty("high").GetDouble(), b.GetProperty("low").GetDouble(),
        b.GetProperty("close").GetDouble())).ToArray(), true);
}
Console.WriteLine($"T3CCI: {checks} checks passed.");

readonly record struct Bar(double High, double Low, double Close);
public class Feed : DispatchProxy
{
    public double[] High = [], Low = [], Close = [];
    protected override object Invoke(MethodInfo? m, object?[]? args) => m?.Name switch
    {
        "get_HighPrices" => High,
        "get_LowPrices" => Low, "get_ClosePrices" => Close,
        _ => throw new NotSupportedException(m?.Name)
    };
}
