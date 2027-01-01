using TSLabIndicators;

var block = new EhlersBandpass();
int cases = 0, count = 0;
double largest = 0;
void Require(bool ok, string why) { if (!ok) throw new Exception(why); }
Require(block.Period == 20 && block.Delta == .5, "defaults");
try { block.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { }
foreach (var (p,d) in new[] { (2,.1), (0,.5), (3,.5), (10,1.3), (10,1.5), (10,Math.BitIncrement(1.25)), (10,0d), (20,-.2), (20,double.NaN), (20,double.PositiveInfinity) })
{
    block.Period = p; block.Delta = d;
    try { block.Execute(new double[192]); throw new Exception("invalid settings"); }
    catch (ArgumentOutOfRangeException) { }
}
IList<double> Check(double[] x, int period = 20, double delta = .5)
{
    block.Period = period; block.Delta = delta;
    var copy = x.ToArray();
    var y = block.Execute(x);
    Require(x.SequenceEqual(copy) && y.Count == x.Length, "length or input");
    double angle = 4 * Math.PI * delta / period;
    double a = delta == period / 8.0 ? 0 : Math.Cos(angle) / (1 + Math.Sin(angle));
    double b = Math.Cos(2 * Math.PI / period);
    double last = 0, before = 0;
    double At(int i) => double.IsNaN(x[i]) ? 0 : x[i];
    for (int i = 0; i < x.Length; ++i)
    {
        double expected = i < 2 ? 0 : 0.5 * (1-a) * (At(i)-At(i-2)) + b * (1+a) * last - a * before;
        double error = Math.Abs(y[i] - expected);
        Require(error <= 1e-10 + 1e-11 * Math.Abs(expected), $"P={period} D={delta} bar={i}, expected {expected}, got {y[i]}");
        largest = Math.Max(largest,error);
        before = last; last = expected;
    }
    cases++; count+=x.Length;
    return y;
}
var input = Enumerable.Range(0,512).Select(i=>60000 + 24*Math.Sin(i*.21) + 35*Math.Cos(.312*i) + .25*(i%9)).ToArray();
var baseline = Check(input);
foreach (var n in new[]{0,1,2,3,7,90,192,511})
    Require(Check(input[..n]).SequenceEqual(baseline.Take(n)), "history changed");
for (int p = 10; p <= 50; p++)
    for (int d = 1; d <= 10; d++) Check(input,p,d / 10d);
var impulse = new double[192]; impulse[2]=1;
foreach (int p in new[]{3,4,5,8,10,20,50})
{
    foreach (var d in new[]{.1, p / 8d, Math.BitDecrement(p / 8d)})
    {
        var y=Check(impulse,p,d);
        Require(y.All(v=>Math.Abs(v)<=1), "impulse");
    }
}
Require(Check(impulse,4,.5)[2]==.5, "boundary limit");
Require(Check(Enumerable.Repeat(50.0,300).ToArray()).All(y=>y==0), "constant");
var gap = input.ToArray(); gap[17] = gap[75] = double.NaN;
Require(Check(gap).SequenceEqual(Check(gap.Select(x=>double.IsNaN(x)?0:x).ToArray())), "gaps");
Require(!Check(input,20,.501).SequenceEqual(baseline), "fraction lost");
Require(Check(input,20,.1+.1+.1).SequenceEqual(Check(input,20,.3)), "step");
block.Period=20; block.Delta=1e-12;
Require(Math.Abs(block.Execute(impulse)[2] / (Math.PI*1e-13) - 1)<1e-11,"small bandwidth");
block.Period=4; block.Delta=.5;
Require(block.Execute(new[]{-double.MaxValue,0.0,double.MaxValue})[2]==double.MaxValue,"extreme range");
block.Period=20; block.Delta=.5;
var tone=Enumerable.Range(0,100001).Select(i=>Math.Sin(Math.Tau*(i%20)/20)).ToArray();
var full=block.Execute(tone);
Require(full.Take(100000).SequenceEqual(block.Execute(tone[..100000])), "append");
Require(Enumerable.Range(5000,95001).All(i=>Math.Abs(tone[i]-full[i])<1e-12),"center frequency");
Require(block.Execute(input).SequenceEqual(baseline), "state leakage");
Console.WriteLine($"EhlersBandpass: {cases} reference series, {count} values, max absolute error {largest:R}, plus boundary and long checks");
