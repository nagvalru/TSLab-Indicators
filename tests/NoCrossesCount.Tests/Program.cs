using TSLabIndicators;

var block = new NoCrossesCount();
int checks = 0;
void Require(bool ok)
{
    if (!ok) throw new InvalidOperationException($"Mismatch at check {checks}");
    checks++;
}
void Check(double[] x, double[] y, params double[] fixedValues)
{
    var result = block.Execute(x, y);
    Require(result.Count == x.Length);
    if (fixedValues.Length != 0) Require(result.SequenceEqual(fixedValues));
    Require(result.SequenceEqual(block.Execute(y, x)));
    bool Valid(int i) => double.IsFinite(x[i]) && double.IsFinite(y[i]);
    int start = 0;
    for (int i = 0; i < result.Count; ++i)
    {
        if (i == 0 || !Valid(i) || !Valid(i - 1) ||
            x[i - 1] <= y[i - 1] && x[i] > y[i] ||
            x[i - 1] >= y[i - 1] && x[i] < y[i])
            start = i;
        Require(result[i] == i - start);
    }
}
Check([], []);
Check([2], [2], 0);
Check([1, 2, 0, 3, 4], new double[5], 0, 1, 2, 0, 1);
Check([1, 2, 0, -3, -4], new double[5], 0, 1, 2, 0, 1);
Check([0, 0, 0, 0], new double[4], 0, 1, 2, 3);
Check([0, 1, 1, -1, 0, 0, 1], new double[7], 0, 0, 1, 0, 1, 2, 0);
Check([1, 2, 3, 4, 5], [2, 1, 4, 5, 6], 0, 0, 0, 1, 2);
Check([1, 2, double.NaN, 3, 4], new double[5], 0, 1, 0, 0, 1);
Check([1, double.NegativeInfinity, 2, 3, double.PositiveInfinity], new double[5], 0, 0, 0, 1, 0);
foreach (double v in new[] { -1e300, -1, 0, 1, 1e300 })
{
    double above = Math.BitIncrement(v), below = Math.BitDecrement(v);
    Check([below, below, v, above, above, below], Enumerable.Repeat(v, 6).ToArray(), 0, 1, 2, 0, 1, 0);
}
for (int code = 0; code < 729; ++code)
{
    var series = new double[6];
    int k = code;
    for (int i = 0; i < 6; ++i, k /= 3) series[i] = k % 3 - 1;
    Check(series, new double[6]);
}
var rand = new Random(346);
var first = Enumerable.Range(0, 100000).Select(i => (double)rand.Next(7)).ToArray();
var second = Enumerable.Range(0, first.Length).Select(i => (double)rand.Next(7)).ToArray();
for (int i = 117; i < first.Length; i += 199) first[i] = double.NaN;
Check(first, second);
Require(block.Execute(first[..400], second[..400]).SequenceEqual(block.Execute(first, second).Take(400)));
double[] a = [1, 2, 3, 4, 5], b = new double[5];
Check(a, b, 0, 1, 2, 3, 4);
a[2] = -1;
Check(a, b, 0, 1, 0, 0, 1);
a[2] = 3;
Check(a, b, 0, 1, 2, 3, 4);
foreach (var (x, y) in new[] { (a, b[..2]), (b[..2], a) })
{
    try { block.Execute(x, y); throw new Exception("Different lengths accepted"); }
    catch (ArgumentException e) { Require(e.ParamName == "y"); }
}
Console.WriteLine($"{checks} checks passed.");
