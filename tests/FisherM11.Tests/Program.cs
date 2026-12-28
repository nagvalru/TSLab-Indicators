using System.Reflection;
using System.Text.Json;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var source = DispatchProxy.Create<ISecurity, TestSecurity>();
var feed = (TestSecurity)(object)source;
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
    {
        double a = got[i], b = expected[i];
        if (!(double.IsNaN(a) && double.IsNaN(b)) && !(Math.Abs(a - b) <= 1e-10))
            throw new InvalidOperationException($"{label} bar {i + 1}: {a:R} vs {b:R}");
        ++checks;
    }
}

static IDataBar Bar(double close) =>
    new DataBar(DateTime.Today, close, close, close, close, 10, 0);

IList<double> Run(IDataBar[] bars, int p = 10, double a = .3, double b = .3)
{
    feed.Bars = bars;
    return new FisherM11 { Period = p, PriceSmoothing = a, IndexSmoothing = b }.Execute(source);
}

// Rebuild every window directly. Use a difference of distances and atanh.
void Matrix(IDataBar[] bars)
{
    var mid = bars.Select(t => (t.High + t.Low) / 2).ToArray();
    var z = new double[mid.Length];
    var expected = new double[mid.Length];
    double[] weights = [0, .1, .2, .3, .4, .5, .6, .7, .8, .9, .9999];
    for (int n = 1; n <= 100; ++n)
    {
        for (int i = 0; i < mid.Length; ++i)
        {
            z[i] = double.NaN;
            if (i + 1 < n) continue;
            var range = mid[(i + 1 - n)..(i + 1)];
            if (!range.All(double.IsFinite)) continue;
            double lo = range.Min(), hi = range.Max();
            z[i] = hi == lo ? 0 : ((mid[i] - lo) - (hi - mid[i])) / (hi - lo);
        }
        foreach (double a in weights)
        foreach (double b in weights)
        {
            double pos = 0, f = 0;
            for (int i = 0; i < mid.Length; ++i)
            {
                if (double.IsNaN(z[i]))
                {
                    expected[i] = double.NaN;
                    pos = f = 0;
                    continue;
                }
                pos = a * pos + (1 - a) * z[i];
                f = b * f + 2 * (1 - b) * Math.Atanh(Math.Clamp(pos, -.999, .999));
                expected[i] = f;
            }
            Compare(Run(bars,n,a,b), expected, $"n={n} a={a} b={b}");
        }
    }
}

var block = new FisherM11();
Check(block.Period == 10 && block.PriceSmoothing == .3 && block.IndexSmoothing == .3, "defaults");
Check(Run([]).Count == 0, "empty");
Compare(Run([Bar(1), Bar(2)]), [double.NaN, double.NaN], "short history");
var flat = Enumerable.Repeat(Bar(100), 200).ToArray();
var ramp = Enumerable.Range(1, 200).Select(i => Bar(i)).ToArray();
Check(Run(flat).Skip(9).All(x => x == 0), "constant");
Check(Run(ramp,1).All(x => x == 0), "one bar");
Check(Math.Abs(Run(ramp)[9] - .7 * Math.Log(1.7 / .3)) < 1e-14, "first full window");
Check(Math.Abs(Run(ramp)[^1] - Math.Log(1999)) < 1e-12, "limit");
Compare(Run(ramp.Reverse().ToArray()), Run(ramp).Select(v => -v).ToArray(), "symmetry");
var fall = Run([..ramp, ..flat]);
Check(fall[^1] < 1e-12 && fall[^1] > -1e-12, "decay after a move");
Compare(Run([Bar(-double.MaxValue),Bar(double.MaxValue)],2,0,0), [double.NaN,Math.Log(1999)], "overflow");
var random = new Random(153);
var data = Enumerable.Range(0, 509).Select(i => Bar(i switch
{
    140 => double.NaN, 244 => double.NegativeInfinity, 245 => double.PositiveInfinity,
    < 60 => i, < 180 => 82, _ => random.Next(-30, 30) * .125
})).ToArray();
Matrix(data);
var result = Run(data);
Compare(result.Skip(246).ToArray(), Run(data[246..]), "restart");
for (int n = 0; n <= data.Length; ++n)
    Check(Run(data[..n]).SequenceEqual(result.Take(n)), "history");
foreach (var (n,a,b) in new[]{(0,.3,.3),(101,.3,.3),(1,-.1,.3),(1,.3,-.1),(1,1d,.3),
    (1,.3,1d),(1,double.NaN,.3),(1,.3,double.PositiveInfinity)})
{
    try { Run(flat,n,a,b); throw new Exception("invalid settings"); }
    catch (ArgumentOutOfRangeException) { ++checks; }
}
if (args.Length != 0)
{
    using var json = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var actual = json.RootElement.GetProperty("Src").EnumerateArray().Select(b =>
        (IDataBar)new DataBar(DateTime.Today, b.GetProperty("open").GetDouble(), b.GetProperty("high").GetDouble(),
            b.GetProperty("low").GetDouble(), b.GetProperty("close").GetDouble(), 1, 0)).ToArray();
    Matrix(actual);
    Console.WriteLine($"Lab bars={actual.Length}, 12100 configurations.");
}
Console.WriteLine($"Fisher m11 passed {checks} checks.");

public class TestSecurity : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
