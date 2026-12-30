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

IList<double> Run(IDataBar[] bars, int p = 5, int q = 35)
{
    feed.Bars = bars;
    return new ElliottWaveOscillator { Period1 = p, Period2 = q }.Execute(source);
}

// Evaluate each mean from scratch, without a rolling sum.
void Matrix(IDataBar[] bars)
{
    var lengths = Enumerable.Range(1, 20).Select(i => i * 5).Append(34).ToArray();
    var mid = bars.Select(t => ((decimal)t.High + (decimal)t.Low) / 2m).ToArray();
    var means = lengths.ToDictionary(n => n, n => Enumerable.Range(0, bars.Length)
        .Select(i => mid.Skip(Math.Max(0, i - n + 1)).Take(Math.Min(n, i + 1)).Average()).ToArray());
    foreach (int p in lengths)
    foreach (int q in lengths)
    {
        var line = Run(bars, p, q);
        Check(line.Count == bars.Length, "length");
        for (int i = 0; i < line.Count; i++)
        {
            double expected = (double)(means[p][i] - means[q][i]);
            if (Math.Sign(line[i]) != Math.Sign(expected) || Math.Abs(line[i] - expected) > 1e-10)
                throw new InvalidOperationException($"{p}/{q} bar {i}: {line[i]:R} vs {expected:R}");
            checks++;
        }
    }
}

var defaults = new ElliottWaveOscillator();
Check((defaults.Period1, defaults.Period2) == (5, 35), "defaults");
Check(Run([]).Count == 0, "empty");
var trend = Enumerable.Range(1, 50).Select(i => Bar(i)).ToArray();
var ramp = Run(trend);
Check(ramp.Take(5).All(x => x == 0) && ramp[5] == .5 && ramp[34] == 15 && ramp[49] == 15, "warmup");
Check(Run(trend, 35, 5).SequenceEqual(ramp.Select(x => -x)), "reversed");
Check(Run(trend, 10, 10).All(x => x == 0), "equal periods");
var differentCloses = trend.Select((b,i) => (IDataBar)new DataBar(b.Date, b.Close, b.Close + 1,
    b.Close - 1, b.Close + (i % 2 == 0 ? 1 : -1), 0, 0)).ToArray();
Compare(Run(differentCloses), ramp, "midpoints");
// Awesome Oscillator uses 34 bars for the second mean, one fewer than the default.
var awesome = Run(differentCloses, 5, 34);
Check(awesome[33] == 14.5 && awesome[34] == 14.5 && awesome[49] == 14.5, "AO 5/34");
Check(awesome[33] == ramp[33] && awesome[34] != ramp[34], "AO and EWO first diverge on bar 35");
var spike = Enumerable.Repeat(Bar(48424.3), 101).ToArray();
Check(Run(spike, 5, 34).All(v => v == 0), "AO flat prices");
spike[38] = Bar(Math.BitIncrement(48424.3));
var response = Run(spike, 5, 34).ToArray();
Check(response.Take(38).All(v => v == 0) && response[38..43].All(v => v > 0) &&
      response[43..72].All(v => v < 0) && response.Skip(72).All(v => v == 0), "AO impulse");
foreach (double price in new[] { 0, .1, 50384.55, -123.456, 1e-21, 1e100 })
{
    var flat = Enumerable.Repeat(Bar(price), 685).ToArray();
    Check(Run(flat).All(v => v == 0), $"constant {price}");
    flat[151] = Bar(Math.BitIncrement(price));
    var pulse = Run(flat);
    if (price != 0) Check(pulse[151] > 0 && pulse[156] < 0, $"tiny pulse {price}");
    Check(pulse.Skip(186).All(v => v == 0), $"exact return {price}");
}
var balanced = Enumerable.Range(0,685).Select(i=>Bar(50384.55 + (i%5==0 ? 1 : 0))).ToArray();
Check(Run(balanced).Skip(34).All(x=>x==0), "equal means, different windows");
var rng = new Random(151);
var data = Enumerable.Range(0,221).Select(i => Bar(rng.Next(-17000,20000)/100.0)).ToArray();
Matrix(data);
IDataBar[] gaps = [..data, Bar(double.NaN), Bar(double.PositiveInfinity), ..trend];
var result = Run(gaps);
Check(double.IsNaN(result[data.Length]) && double.IsNaN(result[data.Length+1]), "gaps");
Check(result.Skip(data.Length + 2).SequenceEqual(ramp), "reset after gaps");
for (int n = 0; n <= gaps.Length; ++n)
    Check(Run(gaps[..n]).SequenceEqual(result.Take(n)), "history");
foreach (var (a,b) in new[]{(4,5),(100,101),(101,100),(5,0)})
{
    try { Run(data,a,b); throw new Exception("invalid settings"); }
    catch (ArgumentOutOfRangeException) { ++checks; }
}
if (args.Length != 0)
{
    using var json = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var actual = json.RootElement.GetProperty("Src").EnumerateArray().Select(b =>
        (IDataBar)new DataBar(DateTime.Today, b.GetProperty("open").GetDouble(), b.GetProperty("high").GetDouble(),
            b.GetProperty("low").GetDouble(), b.GetProperty("close").GetDouble(), 1, 0)).ToArray();
    Matrix(actual);
    Console.WriteLine($"Lab bars={actual.Length}, 400 configurations.");
}
Console.WriteLine($"EWO passed {checks} checks.");

public class TestSecurity : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
