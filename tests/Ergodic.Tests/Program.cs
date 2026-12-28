using System.Text.Json;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new InvalidOperationException(detail);
    ++checks;
}

// Reference implementation uses distinct arrays and a weighted sum rather
// than the incremental EMA. A unit period is an identity on every stage.
static double[] Mean(double[] source, int period)
{
    if (period == 1) return source;
    double[] y = new double[source.Length];
    for (int i = 1; i < y.Length; i++)
        y[i] = ((period - 1) * y[i - 1] + 2 * source[i]) / (period + 1);
    return y;
}
static double[] Reference(double[] x, int q, int r, int s)
{
    double[] d = new double[x.Length];
    for (int i = 1; i < x.Length; ++i) d[i] = x[i] - x[i-1];
    double[] Filter(double[] v) => Mean(Mean(Mean(v, q), r), s);
    double[] num = Filter(d), den = Filter(d.Select(Math.Abs).ToArray());
    return num.Zip(den, (v, m) => m == 0 ? 0 : 500 * v / m).ToArray();
}
void Matrix(double[] data)
{
    for (int q=1; q<=10; ++q)
    for (int r=1; r<=10; ++r)
    for (int s=1; s<=10; ++s)
    {
        var block = new Ergodic { pq=q, pr=r, ps=s };
        var line = block.Execute(data);
        var expected = Reference(data,q,r,s);
        for (int t=1; t<=10; ++t)
        {
            block.trigger=t;
            block.output=1;
            var signal = block.Execute(data);
            block.output=2;
            var crossing = block.Execute(data);
            var baseline = Mean(expected,t);
            for (int i=0; i<data.Length; ++i)
            {
                if (!(Math.Abs(line[i]-expected[i]) < 1e-9 && Math.Abs(signal[i]-baseline[i]) < 1e-9 &&
                      Math.Abs(line[i]) <= 500 && Math.Abs(signal[i]) <= 500))
                    throw new Exception($"value {q}/{r}/{s}/{t} bar {i}");
                if (t==1 && (signal[i]!=line[i] || crossing[i]!=0)) throw new Exception("EMA(1)");
                int direction = i>0 && line[i-1]<signal[i-1] && line[i]>signal[i] ? 1 :
                    i>0 && line[i-1]>signal[i-1] && line[i]<signal[i] ? -1 : 0;
                if (crossing[i]!=direction) throw new Exception($"strict cross {q}/{r}/{s}/{t} at {i}");
                if (i>0 && Math.Abs(expected[i-1]-baseline[i-1]) > 1e-9 && Math.Abs(expected[i]-baseline[i]) > 1e-9)
                {
                    var before = Math.Sign(expected[i-1]-baseline[i-1]);
                    var after = Math.Sign(expected[i]-baseline[i]);
                    if (crossing[i]!=(before==after?0:after)) throw new Exception("independent crossover");
                }
                checks+=3;
            }
        }
    }
}

var defaults = new Ergodic();
Check((defaults.output,defaults.pq,defaults.pr,defaults.ps,defaults.trigger)==(0,2,10,5,3), "defaults");
Check(defaults.Execute([]).Count==0, "empty");
Check(defaults.Execute([15]).SequenceEqual([0.0]), "seed");
Check(defaults.Execute([0, double.MaxValue, -double.MaxValue, double.MaxValue]).All(double.IsFinite), "opposite extremes");
Check(defaults.Execute([0, double.Epsilon])[1]==500, "subnormal");
var jump = new Ergodic {pq=1,pr=1,ps=1};
Check(jump.Execute([1e16,0,1,2,3,4,5]).SequenceEqual([0.0,-500,500,500,500,500,500]), "unit period after jump");
Check(jump.Execute([double.MaxValue,0,double.Epsilon]).SequenceEqual([0.0,-500,500]), "unit period across scales");
jump.output=2;
Check(jump.Execute([0,1,0,1,0]).SequenceEqual([0.0,0,-1,1,-1]), "initial equality and reversals");
double[] plateau = [0, ..Enumerable.Repeat(1.0, 10000), 0];
var tail = defaults.Execute(plateau);
Check(tail.Skip(1).Take(10000).All(v=>v==500) && tail[^1]==-500, "flat after rise and recovery");
var rng = new Random(150);
var data = Enumerable.Range(0,277).Select(_ => rng.Next(-700,900)/4.0).ToArray();
Matrix(data);
foreach (int m in new[] {0,1,2})
{
    var block = new Ergodic {output=m};
    Check(block.Execute(new double[100]).All(x=>x==0), "flat");
    double[] gaps = [10, 11, 12, double.NaN, double.PositiveInfinity, ..data];
    var full = block.Execute(gaps);
    Check(double.IsNaN(full[3]) && double.IsNaN(full[4]) && full.Skip(5).SequenceEqual(block.Execute(data)), "gap");
    for (int n=0; n<=gaps.Length; ++n)
        Check(block.Execute(gaps[..n]).SequenceEqual(full.Take(n)), "prefix");
    var revised = (double[])gaps.Clone();
    revised[100] = 123456;
    Check(block.Execute(revised).Take(100).SequenceEqual(full.Take(100)), "input revision");
}
foreach (var bad in new Ergodic[] {new(){pq=0},new(){pr=11},new(){ps=-1},new(){trigger=11},new(){output=-1},new(){output=3}})
{
    try { bad.Execute(data); throw new Exception("invalid settings"); }
    catch (ArgumentOutOfRangeException) { ++checks; }
}
if (args.Length != 0)
{
    using var json = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var sample = json.RootElement.GetProperty("Src").EnumerateArray().Select(b=>b.GetProperty("close").GetDouble()).ToArray();
    Matrix(sample);
    Console.WriteLine($"Lab bars={sample.Length}, 10000 combinations, 3 outputs.");
}
Console.WriteLine($"Ergodic passed {checks} checks.");
