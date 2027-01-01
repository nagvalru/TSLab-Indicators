using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

var block = new EhlersFRAMA();
var instrument = DispatchProxy.Create<ISecurity, TestSecurity>();
var feed = (TestSecurity)(object)instrument;
int checks = 0;
double maxError = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new InvalidOperationException(detail);
    ++checks;
}
Check(block.Period == 16, "Default");
foreach (int p in new[] { -1, 0, 1 })
{
    block.Period = p;
    try { block.Execute(new double[1]); throw new Exception("Invalid length"); }
    catch (ArgumentOutOfRangeException) { }
}
static IDataBar Bar(double p, double up = 0, double down = 0) =>
    new DataBar(DateTime.Today, p, p + up, p - down, p, 1, 0);
static double[] Reference(IDataBar[] bars, int period)
{
    long n = period + (long)(period % 2);
    var result = bars.Select(b => b.Close).ToArray();
    decimal Range(int start, int end)
    {
        var section = bars[start..end];
        return (decimal)section.Max(b => b.High) - (decimal)section.Min(b => b.Low);
    }
    for (long j = n; j < bars.Length; ++j)
    {
        int i = (int)j, h = (int)(n / 2);
        double r1 = (double)(Range(i + 1 - h, i + 1) / h);
        double r2 = (double)(Range(i + 1 - 2*h, i + 1 - h) / h);
        double r3 = (double)(Range(i + 1 - 2*h, i + 1) / n);
        double d = r1 > 0 && r2 > 0 && r3 > 0 ? (Math.Log(r1 + r2) - Math.Log(r3)) / Math.Log(2) : 1;
        double a = Math.Clamp(Math.Exp(-4.6 * (d - 1)), .01, 1);
        result[i] = a * bars[i].Close + (1 - a) * result[i-1];
    }
    return result;
}
var rng = new Random(450);
var x = Enumerable.Range(0, 520).Select(i => i % 53 < 20 ? 12.5 : Math.Round(rng.NextDouble() * 200 - 100, 2)).ToArray();
var numeric = x.Select(p => Bar(p)).ToArray();
var prices = x.Select((p, i) => Bar(p, i % 7, i % 3)).ToArray();
foreach (int period in new[] { 2, 3, 4, 5, 15, 16, 17, 18, 199, 200, 257, 520, 521, int.MaxValue })
{
    block.Period = period;
    foreach (bool useBars in new[] { false, true })
    {
        var data = useBars ? prices : numeric;
        IList<double> Calculate(int n)
        {
            feed.Bars = data[..n];
            return useBars ? block.Execute(instrument) : block.Execute(x[..n]);
        }
        var actual = Calculate(data.Length);
        var expected = Reference(data, period);
        for (int i = 0; i < actual.Count; i++)
        {
            double e = Math.Abs(actual[i] - expected[i]);
            maxError = Math.Max(maxError, e);
            Check(e < 1e-10, $"p={period}, bar {i}, error {e:R}");
            if (i > 0)
                Check(actual[i] >= Math.Min(actual[i-1], x[i]) && actual[i] <= Math.Max(actual[i-1], x[i]), "Overshoot");
        }
        foreach (var size in new[] { 0, 1, 2, 3, 15, 16, 17, 199, 200, 201, 519 })
            Check(Calculate(size).SequenceEqual(actual.Take(size)), "Prefix");
    }
}
block.Period = 4;
foreach (double[] series in new double[][] { [1,1,1,10,10,10], [1,2,3,4,5,6], [50,50,50,50,50,50] })
{
    feed.Bars = series.Select(p => Bar(p)).ToArray();
    Check(block.Execute(instrument).SequenceEqual(series), "Gap or trend");
    Check(block.Execute(series).SequenceEqual(series), "Series");
}
feed.Bars = Enumerable.Repeat(Bar(50,1,1),50).ToArray();
Check(block.Execute(instrument).All(p => p == 50), "Initial price");
Check(block.Execute([1, double.NaN, 2, 3, 5, double.NaN]).SequenceEqual(block.Execute([1,0,2,3,5,0])), "Missing");
double[] path = [1,-1,1,-1,1,-1,-1,1,0,-1,0,1,1,0];
var baseLine = block.Execute(path);
foreach (double scale in new[] { double.MaxValue, 1e308, 1e-250 })
{
    var y = block.Execute(path.Select(v => v*scale).ToArray());
    Check(y.Zip(baseLine).All(t => Math.Abs(t.First/scale - t.Second) < 1e-13), "Large range");
}
Check(block.Execute(Enumerable.Repeat(double.MaxValue, 1000).ToArray()).All(y => y == double.MaxValue), "Constant");
Console.WriteLine($"FRAMA passed {checks} checks. Maximum absolute error {maxError:G6}.");

public class TestSecurity : DispatchProxy
{
    public IDataBar[] Bars { get; set; } = [];
    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? Bars : throw new NotSupportedException(m?.Name);
}
