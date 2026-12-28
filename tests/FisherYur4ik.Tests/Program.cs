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

IList<double> Run(IDataBar[] bars, int p = 20)
{
    feed.Bars = bars;
    return new FisherYur4ik { Period = p }.Execute(source);
}

// Scan each window independently. The feedback uses the bounded value.
void Matrix(IDataBar[] bars)
{
    var mid = bars.Select(t => (t.High + t.Low) / 2).ToArray();
    var expected = new double[mid.Length];
    foreach (int n in Enumerable.Range(1,100).Concat(new[] { 101, 200, 256, 257, 400, 685, int.MaxValue }))
    {
        double state = 0, f = 0;
        for (int i = 0; i < mid.Length; ++i)
        {
            expected[i] = double.NaN;
            if (i + 1 < n) continue;
            var range = mid[(i + 1 - n)..(i + 1)];
            if (!range.All(double.IsFinite))
            {
                state = f = 0;
                continue;
            }
            double lo = range.Min(), hi = range.Max();
            double pos = hi == lo ? 0 : ((mid[i] - lo) - (hi - mid[i])) / (hi - lo);
            state = Math.Clamp(.67 * state + .33 * pos, -.999, .999);
            expected[i] = f = Math.Atanh(state) + f / 2;
        }
        Compare(Run(bars,n), expected, $"Period={n}");
    }
}

Check(new FisherYur4ik().Period == 20, "default");
Check(Run([]).Count == 0, "empty");
Compare(Run([Bar(1), Bar(2)]), [double.NaN, double.NaN], "short history");
var flat = Enumerable.Repeat(Bar(100), 200).ToArray();
var ramp = Enumerable.Range(1, 200).Select(i => Bar(i)).ToArray();
Check(Run(flat).Skip(19).All(x => x == 0), "constant");
Check(Run(ramp,1).All(x => x == 0), "one bar");
Check(Math.Abs(Run(ramp)[19] - Math.Atanh(.33)) < 1e-14, "first full window");
Check(Math.Abs(Run(ramp)[^1] - Math.Log(1999)) < 1e-12, "limit");
Compare(Run(ramp.Reverse().ToArray()), Run(ramp).Select(v => -v).ToArray(), "symmetry");
var fall = Run([..ramp, ..flat]);
Check(Math.Abs(fall[^1]) < 1e-12, "decay after a move");
Compare(Run([Bar(-double.MaxValue),Bar(double.MaxValue)],2), [double.NaN,Math.Atanh(.33)], "overflow");
var random = new Random(154);
var data = Enumerable.Range(0, 703).Select(i => Bar(i switch
{
    140 => double.NaN, 244 => double.NegativeInfinity, 245 => double.PositiveInfinity,
    < 60 => i, < 180 => 82, _ => random.Next(-30, 30) * .125
})).ToArray();
Matrix(data);
var result = Run(data);
Compare(result.Skip(246).ToArray(), Run(data[246..]), "restart");
for (int n = 0; n <= data.Length; ++n)
    Check(Run(data[..n]).SequenceEqual(result.Take(n)), "history");
foreach (int n in new[]{0,-1,int.MinValue})
{
    try { Run(flat,n); throw new Exception("invalid settings"); }
    catch (ArgumentOutOfRangeException) { ++checks; }
}

// The first small pullback after a long advance distinguishes the two variants.
var pause = Enumerable.Range(0,160).Select(i => Bar(i < 125 ? 100+i : 224-(i-124)*.01)).ToArray();
Matrix(pause);
var yur = Run(pause,10);
var m11 = new FisherM11 { Period=10, PriceSmoothing=.67, IndexSmoothing=.5 }.Execute(source);
Check(Math.Abs(yur[124]-m11[124]) < 1e-12, "same cap");
Check(Math.Abs(yur[125]-7.399215403841492) < 1e-12, "bounded feedback");
Check(Math.Abs(m11[125]-Math.Log(1999)) < 1e-12, "m11 unchanged");
if (args.Length != 0)
{
    using var json = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var actual = json.RootElement.GetProperty("Src").EnumerateArray().Select(b =>
        (IDataBar)new DataBar(DateTime.Today, b.GetProperty("open").GetDouble(), b.GetProperty("high").GetDouble(),
            b.GetProperty("low").GetDouble(), b.GetProperty("close").GetDouble(), 1, 0)).ToArray();
    Matrix(actual);
    Console.WriteLine($"Lab bars={actual.Length}, 107 periods.");
}
Console.WriteLine($"Fisher Yur4ik passed {checks} checks.");

public class TestSecurity : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
