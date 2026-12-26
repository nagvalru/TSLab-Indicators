using TSLabIndicators;

static void Require(bool ok, string error)
{
    if (!ok) throw new InvalidOperationException(error);
}
static void Near(double a, double b, double eps = 2e-10)
    => Require(Math.Abs(a-b) <= eps, $"Expected {b:R}, got {a:R}");

// Independent impulse response: y[t] = sum_j C(n+j-1,j) a^n (1-a)^j x[t-j].
// The first n observations never enter the original recurrence.
static double Reference(double[] x, int length, int n, int t)
{
    if (t < n) return 0;
    double beta = (1 - Math.Cos(2*Math.PI/length)) / (Math.Pow(2, 1d/n) - 1);
    double a = Math.Sqrt(beta*beta + 2*beta) - beta;
    double w = Math.Pow(a, n), sum = 0;
    for (int j = 0; j <= t - n; ++j)
    {
        sum += w * x[t-j];
        w *= (n+j) * (1-a) / (j+1);
    }
    return sum;
}

var filter = new GaussianFilter();
Require(filter.Length == 20 && filter.Order == 2, "defaults");
var flat = Enumerable.Repeat(50000d, 1501).ToArray();
var result = filter.Execute(flat);
Require(result.Take(2).All(x => x == 0), "warm-up");
Near(result[2], 7300.85096441, 1e-8);
Near(result[20], 49956.03349206, 1e-8);
Near(result[^1], 50000, 1e-9);
var random = new Random(7204);
var samples = Enumerable.Range(0, 407).Select(i => 8 * Math.Sin(i*.21) + random.NextDouble()).ToArray();
var copy = samples.ToArray();
var impulse = new double[407];
impulse[12] = 1;
var step = samples.Select((_,i) => i >= 140 ? 50d : 10d).ToArray();
foreach (var n in Enumerable.Range(1,12))
foreach (var length in new[]{2,3,7,20,50,100,200})
{
    filter.Length = length; filter.Order = n;
    foreach (var src in new[]{samples,impulse,step})
    {
        var y = filter.Execute(src);
        for(int i=0;i<y.Count;i++) Near(y[i], Reference(src,length,n,i), 2e-9);
        Require(y.SequenceEqual(filter.Execute(src)), "repeat");
    }
    for (int k = 0; k <= n+2; k++)
    {
        var y = filter.Execute(samples[..k]);
        Require(y.Count == k && y.Take(n).All(v => v == 0), "short history");
    }
}
Require(copy.SequenceEqual(samples), "source modified");
filter.Length = 50;
filter.Order = 4;
var full = filter.Execute(samples);
for(int k=0;k<=samples.Length;k++)
    Require(filter.Execute(samples[..k]).SequenceEqual(full.Take(k)), "prefix");
var change = samples.ToArray();
change[284] += 50;
var revised = filter.Execute(change);
Require(revised.Take(284).SequenceEqual(full.Take(284)) && revised[284] > full[284], "corrected bar");
Require(filter.Execute(samples).SequenceEqual(full), "state leaked");
var bad = new[] {double.NaN, double.PositiveInfinity, double.NegativeInfinity};
var gap = filter.Execute(samples[..71].Concat(bad).Concat(samples[71..]).ToArray());
Require(gap.Skip(71).Take(3).All(double.IsNaN) && gap.Skip(74).SequenceEqual(full.Skip(71)), "gap");
Require(double.IsNaN(filter.Execute([double.NaN])[0]), "invalid prefix");
foreach (int order in new[]{int.MinValue,0,1,12,13,34,50,int.MaxValue})
{
    var model = new GaussianFilter {Order = Math.Clamp(order,1,12)};
    var observed = new GaussianFilter {Order = order}.Execute(flat);
    Require(observed.SequenceEqual(model.Execute(flat)), "order limit");
    Near(observed[^1],50000,1e-9);
}
foreach(int length in new[]{int.MinValue,0,1})
    Require(new GaussianFilter{Length=length}.Execute(samples)
        .SequenceEqual(new GaussianFilter{Length=2}.Execute(samples)), "length minimum");
Require(new GaussianFilter{Length=int.MaxValue}.Execute(flat)[2]>0, "long length underflow");
var large = new GaussianFilter{Length=2,Order=1}.Execute([0, double.MaxValue,-double.MaxValue,double.MaxValue]);
Require(large.All(double.IsFinite) && large[2]<0 && large[3]>0, "opposite extremes");
Console.WriteLine("GaussianFilter OK: 84 length/order pairs, 3 signals each, 408 prefixes, corrected input, gaps and overflow limits.");
