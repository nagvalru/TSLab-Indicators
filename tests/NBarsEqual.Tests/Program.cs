using TSLabIndicators;
using TSLab.Script.Handlers;

int checks = 0;
void Require(bool ok, string id)
{
    if (!ok) throw new InvalidOperationException(id);
    ++checks;
}

var block = new NBarsEqual();
Require(block.NBars == 3 && block.Shift == 0, "Defaults");
Require(block is IBooleanReturns && block is IDoubleInputs, "Double to Boolean");

// Reference uses the whole window and its first value, without a counter.
static bool Expected(double[] x, int i, int n, int shift)
{
    int first = i - shift - n;
    if (first < 0 || !double.IsFinite(x[first])) return false;
    for (int j = first + 1; j <= i - shift; ++j)
        if (x[j] != x[first]) return false;
    return true;
}

void Check(double[] x, int n, int shift, params int[]? hits)
{
    block.NBars = n;
    block.Shift = shift;
    var snapshot = x.ToArray();
    IList<bool> actual = block.Execute(x);
    Require(actual.Count == x.Length, "Size");
    for (int i = 0; i < x.Length; ++i)
    {
        bool expected = hits == null ? Expected(x, i, n, shift) : hits.Contains(i);
        Require(actual[i] == expected, $"Mismatch for N={n}, shift={shift}, index={i}");
    }
    Require(block.NBars == n && block.Shift == shift && x.SequenceEqual(snapshot), "Immutable input");
}

Check([4,4,4,4,4,5,5,5,5], 3, 0, 3,4,8);
Check([4,4,4,4,4,5,5,5,5], 3, 1, 4,5);
Check([4,4,4,4], 3, 3);
Check([4,4,4,4,2,1,7,9], 3, 3, 6);
Check([0,-0.0,0,-0.0,double.Epsilon], 3, 0, 3);
Check([double.MaxValue,double.MaxValue,double.MaxValue,double.MaxValue], 3, 0, 3);
var rng = new Random(343);
var series = Enumerable.Range(0, 5000).Select(i =>
    i % 67 == 0 ? double.NaN : i % 61 < 30 ? -2.5 : rng.Next(4)).ToArray();
for (int n = 3; n <= 10; ++n)
for (int shift = 0; shift <= 3; ++shift)
{
    int first = n + shift;
    var flat = Enumerable.Repeat(1.0, 2 * first + 4).ToArray();
    for (int length = 0; length <= flat.Length; ++length)
        Check(flat[..length], n, shift, Enumerable.Range(0,length).Where(i => i >= first).ToArray());

    foreach (var different in new[] {Math.BitIncrement(1.0), Math.BitDecrement(1.0), -1.0,
                                      double.NaN, double.NegativeInfinity, double.PositiveInfinity})
    {
        Check(Enumerable.Repeat(different, flat.Length).ToArray(), n, shift, null);
        for (int j = 0; j <= n + 1; ++j)
        {
            var broken = flat.ToArray();
            broken[j] = different;
            Check(broken, n, shift, null);
        }
    }

    Check(series, n, shift, null);
    var result = block.Execute(series);
    foreach (int length in new[]{0,1,first,first+1,19,100,4999})
        Require(block.Execute(series[..length]).SequenceEqual(result.Take(length)), "Stable prefix");
    block.Shift = 0;
    var direct = block.Execute(series);
    Require(result.Skip(shift).SequenceEqual(direct.Take(series.Length-shift)), "Delay");
}

foreach (var (n, shift) in new[] {(int.MinValue,0),(0,0),(1,0),(2,0),(11,0),(int.MaxValue,0),
                                  (3,-1),(3,4),(3,int.MaxValue),(3,int.MinValue)})
{
    block.NBars = n;
    block.Shift = shift;
    try { block.Execute([1,1,1,1]); throw new InvalidOperationException("Bad settings accepted"); }
    catch (ArgumentOutOfRangeException ex)
    {
        Require(ex.ParamName == (n == 3 ? "Shift" : "NBars"), "Bad parameter");
        Require(block.NBars == n && block.Shift == shift, "No mutation on error");
    }
}
Console.WriteLine($"NBarsEqual: {checks} checks passed.");
