using System.Text.Json;
using TSLabIndicators;

int checks = 0, real = 0, grids = 0;
var defaults = new MacdRsiAdaptive();
if ((defaults.RSIperiod1, defaults.Speed1, defaults.RSIperiod2, defaults.Speed2,
    defaults.SignalPeriod, defaults.SignalMethod, defaults.Output) != (14, 1.2, 34, 0.8, 9, 0, 0))
    throw new Exception("defaults");

void Check(double value, double expected, string label, double error = 0)
{
    checks++;
    if (expected.Equals(value) || double.IsFinite(value) && Math.Abs(value - expected) <= error) return;
    throw new Exception($"{label}: got {value:R}, expected {expected:R}");
}

double[] Run(double[] src, int p = 14, int q = 34, double a = 1.2, double b = .8,
    int n = 9, int method = 0, int output = 0) =>
    new MacdRsiAdaptive { RSIperiod1 = p, RSIperiod2 = q, Speed1 = a, Speed2 = b,
        SignalPeriod = n, SignalMethod = method, Output = output }.Execute(src).ToArray();

// Reference uses decimal RSI and price averages directly, then sums each
// available window independently. The handler uses lags and rolling sums.
decimal[] Average(double[] data, int period, decimal speed)
{
    decimal up = 0, down = 0, last = 0, mean = 0;
    var result = new decimal[data.Length];
    int age = 0;
    for (int i = 0; i < data.Length; i++)
    {
        if (!double.IsFinite(data[i]))
        {
            age = 0;
            up = down = 0;
            continue;
        }
        decimal x = (decimal)data[i], change = age == 0 ? 0 : x - last;
        up += 2 * (Math.Max(change, 0) - up) / (period + 1m);
        down += 2 * (Math.Max(-change, 0) - down) / (period + 1m);
        decimal rsi = up == down ? 50 : 100 * up / (up + down);
        decimal k = Math.Min(1, speed * Math.Abs(rsi / 100 - .5m));
        result[i] = mean = age++ < period ? x : mean + k * (x - mean);
        last = x;
    }
    return result;
}

void Compare(double[] data, int p = 14, int q = 34, double a = 1.2, double b = .8, int n = 9)
{
    grids++;
    var first = Average(data, p, (decimal)a);
    var second = Average(data, q, (decimal)b);
    var main = Run(data, p,q,a,b,n);
    var m1 = Run(data, p,q,a,b,n,1);
    var current = Run(data, p,q,a,b,n,0,1);
    var delayed = Run(data, p,q,a,b,n,1,1);
    var expected = new double[data.Length];
    int start = 0;
    for (int i = 0; i < data.Length; i++)
    {
        if (!double.IsFinite(data[i]))
        {
            foreach (var values in new[] {main,m1,current,delayed}) Check(values[i], double.NaN, "gap");
            start = i + 1;
            continue;
        }
        decimal total = 0;
        int left = Math.Max(start, i - n + 1);
        for (int j = left; j <= i; j++) total += first[j] - second[j];
        expected[i] = (double)(total / (i + 1 - left));
        Check(main[i], (double)(first[i]-second[i]), "main", 2e-8);
        Check(m1[i], main[i], "signal independence");
        Check(current[i], expected[i], "signal", 2e-8);
        Check(delayed[i], i-start < n ? 0 : expected[i-n], "delay", 2e-8);
    }
}

foreach (var bad in new MacdRsiAdaptive[] {
    new() { RSIperiod1=0 }, new() { RSIperiod2=-1 }, new() { Speed1=double.NaN },
    new() { Speed2=double.PositiveInfinity }, new() { Speed1=0 }, new() { Speed2=5.1 },
    new() { SignalPeriod=0 }, new() { SignalMethod=2 }, new() { Output=-1 }, new() { Output=2 } })
{
    try { bad.Execute([1,2,3]); throw new Exception("invalid settings"); }
    catch (ArgumentOutOfRangeException) { }
}
try { defaults.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { }
var rnd = new Random(214);
double[] input = Enumerable.Range(0,170).Select(i => 50000 + rnd.Next(-500,501) * .125).ToArray();
for (int len = 0; len < 46; len++)
{
    var part = input[..len];
    Compare(part,1,5);
    for (int mode = 0; mode <= 1; mode++)
        for (int output = 0; output <= 1; output++)
        {
            var values = Run(part,1,5,method:mode,output:output);
            var longer = Run(input,1,5,method:mode,output:output);
            if (!values.SequenceEqual(longer[..len])) throw new Exception("future input");
        }
}
foreach (int p in new[] {1,2,3,14,30})
    foreach (int q in new[] {1,5,14,30,34})
        foreach (double a in new[] {.1,1.2,2,5})
            foreach (double b in new[] {.1,.8,2,5})
                foreach (int n in new[] {1,3,9,15,200})
                    Compare(input,p,q,a,b,n);
foreach (int n in new[] { 1,3,9,15 })
{
    Compare([1,2,double.NaN,4,0,0,4,2,double.NegativeInfinity,0,1,1,2,2,3,3,5],1,3,1.2,.8,n);
    Compare(Enumerable.Repeat(50_000.0,500).ToArray(),14,34,1.2,.8,n);
}
Check(Run([0,0,4,2],3,5)[3], 2, "neutral RSI");
Check(Run([50000,50001,50002],1,5,output:1,method:1)[0], 0, "delayed prefix");
var slope = Enumerable.Range(0,512).Select(i => 50000.0+i).ToArray();
Compare(slope,14,34,5);
Check(Run(slope,14,34,5).Max(),1.5,"upper weight bound",1e-14);
foreach (var v in Run(input,14,14,1.2,1.2)) Check(v,0,"equal settings");
var scaled = input.Select(x => x + 1e12).ToArray();
if (!Run(input).SequenceEqual(Run(scaled))) throw new Exception("offset");
// The spread can approach twice the input magnitude during warm-up.
const double scale = double.MaxValue / 2;
var extreme = Enumerable.Range(0,220).Select(i => i%2 == 0 ? 1.0 : -1.0).ToArray();
foreach (var output in new[] { 0,1 })
{
    var huge = Run(extreme.Select(x=>x*scale).ToArray(), output:output);
    var plain = Run(extreme,output:output);
    for(int i=0;i<plain.Length;i++) Check(huge[i]/scale,plain[i],"large finite",1e-13);
}
foreach (string path in args)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(path));
    double[] prices = file.RootElement.GetProperty("Src").EnumerateArray().Select(bar => bar.GetProperty("close").GetDouble()).ToArray();
    foreach (var (p,q,a,b,n) in new[] {(14,34,1.2,.8,9),(1,30,5,.1,3),(30,1,.1,5,15),(50,100,1.2,.8,9),(14,34,1.2,1.2,9)})
        Compare(prices,p,q,a,b,n);
    real += prices.Length;
}
Console.WriteLine($"MacdRsiAdaptive passed {checks} values, {grids} series, real bars {real}.");
