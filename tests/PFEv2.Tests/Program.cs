using TSLabIndicators;

var block = new PFEv2();
if (block.PfePeriod != 9 || block.smooth != 5) throw new Exception("Defaults");
int checks = 0;
void Equal(double actual, double expected, double tolerance = 1e-8)
{
    ++checks;
    if (actual == expected || double.IsNaN(expected) && double.IsNaN(actual)) return;
    if (!double.IsFinite(actual) || !double.IsFinite(expected) || Math.Abs(actual - expected) > tolerance)
        throw new Exception($"Expected {expected:R}, got {actual:R}");
}

// Build each reference path from the latest segment backwards and
// compare with a separate pass of the public, fixed-phase JMA block.
void Check(double[] x, int n, int m)
{
    block.PfePeriod = n;
    block.smooth = m;
    var copy = x.ToArray();
    var result = block.Execute(x);
    if (!x.SequenceEqual(copy)) throw new Exception("Input changed");
    Equal(result.Count, x.Length);
    var raw = new double[x.Length];
    for (int i = n; i < x.Length; ++i)
    {
        double dy = x[i] - x[i-n], path = 0;
        for (int k = i; k > i - n; --k)
            path += double.Hypot(1, x[k] - x[k-1]);
        double reference = Math.Sign(dy) * double.Hypot(n, dy) / path * 100;
        // A short window exposes the unsmoothed value. Check its geometry
        // independently, then feed JMA the exact samples. Reassociating a
        // sum can break ties in the adaptive ranks on periodic inputs.
        raw[i] = block.Execute(x[(i - n)..(i + 1)])[n];
        Equal(raw[i], reference, 1e-10);
    }
    var expected = new JMA { Length = m, Phase = 0 }.Execute(raw);
    for (int i = 0; i < x.Length; i++)
    {
        Equal(result[i], expected[i], 0);
        if (i < m + 60) Equal(result[i], raw[i], 1e-10);
    }
}

Check([], 9, 5);
Check([7, 8, 6, 9], 9, 5);
double[] prices = [47584.1, 47447.3, 47433, 47523, 47544.8, 47606, 47627.8, 47639.9, 47628, 47620.7, 47574, 47599.7, 47604.2, 47668.1, 47704.7, 47663, 47604.7, 47601.3, 47534.4, 47566.6, 47652.1, 47699.5, 47682.7, 47649.1, 47652.9, 47645, 47612.3, 47619.4, 47581.5, 47529.1, 47573.3, 47551.3, 47461.8, 47461.2, 47543.7, 47577.8, 47639.9, 47675, 47676.1, 47640.8, 47592.8, 47570, 47633.7, 47646, 47687.2, 47643.6, 47659.2, 47667.9, 47601.1, 47633.7, 47604.4, 47667.2, 47633.5, 47577.1, 47594.1, 47548.6, 47518.4, 47523, 47492.4, 47529.2, 47558, 47531.2, 47553.9, 47616.6, 47608.3, 47642.3, 47569.3, 47522.4, 47525.6, 47512.1, 47552.5, 47541.5, 47569.2, 47570.4, 47571.2, 47502.8, 47557.9, 47547.8, 47537.5, 47487, 47483.9, 47519.5, 47532.2, 47494.2, 47452.6, 47453.2, 47526.2, 47553.8, 47569.7, 47632.4, 47580.7, 47578.2, 47564.8, 47508, 47491.4, 47584.4, 47605.5, 47615.5, 47598.7, 47651.2, 47634.6, 47665.1, 47682.6, 47650.1, 47647.2, 47542.1, 47535.4, 47491.1, 47505.2, 47510.9, 47452.9, 47426.5, 47488, 47447.5, 47420.9, 47424.1, 47427.3, 47413.8, 47378.6, 47375.5, 47390.3, 47416.6, 47439.4, 47488.4, 47481.6, 47469.7, 47412.9, 47426.3, 47357.6, 47417.9, 47435.7, 47427.8, 47386.5, 47419.1, 47397.9, 47372.8, 47350, 47355.1, 47353.1, 47408];
if (args.Length != 0)
{
    using var day = System.Text.Json.JsonDocument.Parse(File.ReadAllText(args[0]));
    prices = day.RootElement.GetProperty("Src").EnumerateArray().Select(bar => bar.GetProperty("close").GetDouble()).ToArray();
}
var data = Enumerable.Range(0, 360).Select(i => (double)(i * i % 23 - 5)).ToArray();
for (int n = 2; n <= 20; ++n)
    for (int m = 2; m <= 20; ++m)
    {
        Check(data, n, m);
        Check(prices, n, m);
    }

block.PfePeriod = 2;
block.smooth = 5;
Equal(block.Execute([5, 3, 1])[2], -100);
Equal(block.Execute([5, 3, 1, 3])[3], 0);
Equal(block.Execute([0, 1e-200, 2e-200])[2], 100);
Equal(block.Execute([-double.MaxValue, 0, double.MaxValue])[2], 100);
Equal(block.Execute([double.MaxValue, -double.MaxValue, double.MaxValue])[2], 0);
Equal(block.Execute([0, 2, 1])[2], 100 * Math.Sqrt(5) / (Math.Sqrt(5) + Math.Sqrt(2)));
var gap = block.Execute([0, 1, 2, double.NaN, 3, 4, 5, double.PositiveInfinity, 8, 8, 8]);
double[] expectedGap = [0, 0, 100, double.NaN, 0, 0, 100, double.NaN, 0, 0, 0];
for (int i = 0; i < gap.Count; ++i) Equal(gap[i], expectedGap[i]);
block.PfePeriod = 9;
var flatAfterRise = Enumerable.Range(0,320).Select(i => (double)Math.Min(i,100)).ToArray();
Equal(block.Execute(flatAfterRise)[^1], 0, 1e-9);
Equal(block.Execute(flatAfterRise.Select(x => -x).ToArray())[^1], 0, 1e-9);
if (block.Execute(new double[200]).Any(x => x != 0)) throw new Exception("Flat input");
var snapshot = block.Execute(data);
var reset = block.Execute([.. prices, double.NaN, .. data]);
for (int i = 0; i < data.Length; ++i) Equal(reset[i+prices.Length+1], snapshot[i], 0);
for (int end = 1; end <= data.Length; end++)
{
    var part = block.Execute(data[..end]);
    for (int j = 0; j < end; j++) Equal(part[j], snapshot[j], 0);
}
Console.WriteLine($"Fractal efficiency with JMA: {checks} checks passed over 361 parameter combinations.");
