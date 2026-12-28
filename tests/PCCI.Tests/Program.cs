using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLabIndicators;

int checks = 0;
var model = new PCCI();
var security = DispatchProxy.Create<ISecurity, Feed>();
var feed = (Feed)(object)security;
IList<double> Run(Bar[] rows)
{
    feed.High = Array.ConvertAll(rows, r => r.High);
    feed.Low = Array.ConvertAll(rows, r => r.Low);
    feed.Close = Array.ConvertAll(rows, r => r.Close);
    var result = model.Execute(security);
    if (result.Count != rows.Length) throw new Exception("Length");
    ++checks;
    return result;
}
void Check(double x, double expected, double tolerance = 0)
{
    if (double.IsNaN(expected) ? !double.IsNaN(x) : !double.IsFinite(x) || Math.Abs(x - expected) > tolerance)
        throw new Exception($"Expected {expected:R}, got {x:R} (+/- {tolerance:R})");
    ++checks;
}
// Independent decimal convolution, directly on prices with no centering.
decimal[] coeff =
[
    .36423990m, .33441085m, .25372851m, .14548806m, .03934469m, -.03871426m,
    -.07451349m, -.06903411m, -.03611022m, .00422528m, .03382809m, .04267885m,
    .03120441m, .00816037m, -.01442877m, -.02678947m, -.02525534m, -.01272910m,
    .00350063m, .01565175m, .01895659m, .01328613m, .00252297m, -.00775517m,
    -.01301467m, -.01164808m, -.00527241m, .00248750m, .00793380m, .00897632m,
    .00583939m, .00059669m, -.00405186m, -.00610944m, -.00509042m, -.00198138m,
    .00144873m, .00373774m, .01047723m, -.00022625m
];
decimal scale = coeff.Sum();
if (scale != 1.00000004m) throw new Exception("Normalization");
void Verify(Bar[] series)
{
    var all = Run(series);
    for (int i = 0; i < series.Length; ++i)
    {
        decimal value = 0;
        if (i >= 39)
        {
            decimal baseline = 0;
            for (int j = 0; j < 40; ++j) baseline += (decimal)series[i-j].Close * coeff[j];
            value = ((decimal)series[i].High + (decimal)series[i].Low) / 2 - baseline / scale;
        }
        Check(all[i], (double)value, 2e-10);
        var prefix = Run(series[..(i+1)]);
        Check(prefix[i], all[i]);
        if (i > 0) Check(prefix[i-1], all[i-1]);
    }
}
Bar Flat(double v) => new(v, v, v);
Bar[] Constant(double v) => Enumerable.Repeat(Flat(v), 100).ToArray();
Run([]);
foreach (double x in new[] { -30, 0, 0.00001, 50000, 1e307, double.MaxValue })
    foreach (var value in Run(Constant(x))) Check(value, 0);

var pulse = Constant(100);
pulse[39] = Flat(101);
Verify(pulse);
var result = Run(pulse);
for (int i = 0; i < 40; ++i)
    Check(result[i+39], (i == 0 ? 1 : 0) - (double)(coeff[i] / scale), 3e-16);
Check(result[79], 0);
pulse[39] = new(104, 98, 100);
Check(Run(pulse)[39], 1);
Check(Run(pulse)[40], 0);
pulse[39] = new(102, 96, 100);
Check(Run(pulse)[39], -1);
var step = Enumerable.Range(0, 200).Select(i => Flat(i < 100 ? 100 : 210)).ToArray();
Verify(step);
Check(Run(step)[139], 0);
var random = new Random(172);
var rows = Enumerable.Range(0, 400).Select(i =>
{
    var x = random.Next(10000, 12000) / 10.0;
    return new Bar(x + 2, x - 1, x);
}).ToArray();
Verify(rows);
var shifted = rows.Select(b => new Bar(b.High + 50000, b.Low + 50000, b.Close + 50000)).ToArray();
var delta = Run(shifted);
var plain = Run(rows);
for (int i = 0; i < rows.Length; i++) Check(delta[i], plain[i], 2e-11);

foreach (double bad in new[] { double.NaN, double.NegativeInfinity, double.PositiveInfinity })
{
    var gaps = Constant(4);
    gaps[45] = new(5, 3, bad);
    var broken = Run(gaps);
    for (int i = 0; i < gaps.Length; i++) Check(broken[i], i is >= 45 and <= 84 ? double.NaN : 0);
    foreach (var b in new[] { new Bar(bad, 3, 4), new Bar(5, bad, 4), new Bar(3, 5, 4) })
    {
        gaps[45] = b;
        var output = Run(gaps);
        Check(output[45], double.NaN);
        Check(output[46], 0);
    }
}
var large = Constant(0);
large[39] = Flat(1e306);
Check(Run(large)[39] / 1e306, 1 - (double)(coeff[0] / scale), 2e-15);
var highLevel = Constant(1e16);
highLevel[39] = Flat(1e16 + 2);
Check(Run(highLevel)[39], 2 * (1 - (double)(coeff[0] / scale)), 5e-16);
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    Verify(file.RootElement.GetProperty("Src").EnumerateArray().Select(b => new Bar(
        b.GetProperty("high").GetDouble(), b.GetProperty("low").GetDouble(),
        b.GetProperty("close").GetDouble())).ToArray());
}
Console.WriteLine($"PCCI: {checks} checks passed.");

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
