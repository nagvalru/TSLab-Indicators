using TSLabIndicators;
using TSLab.Script.Handlers;

int checks = 0;
void Require(bool ok, string id)
{
    if (!ok) throw new InvalidOperationException(id);
    ++checks;
}

var block = new NBarsDown();
Require(block.NBars == 3, "Default");
Require(typeof(IBooleanReturns).IsAssignableFrom(typeof(NBarsDown)), "Boolean output");
Require(typeof(IDoubleInputs).IsAssignableFrom(typeof(NBarsDown)), "Double input");
void Check(int n, double[] x, params bool[] expected)
{
    block.NBars = n;
    var snapshot = x.ToArray();
    IList<bool> actual = block.Execute(x);
    Require(actual.Count == x.Length && actual.SequenceEqual(expected), $"Incorrect output, n={n}");
    Require(block.NBars == n && x.SequenceEqual(snapshot), "Input and settings unchanged");
}
Check(3, []);
Check(3, [0], false);
Check(3, [10, 9, 8, 7, 6, 6, 4, 3, 2], false,false,false,true,true,false,false,false,true);
Check(3, [0,-1,-2,-3,2,1,0,-1], false,false,false,true,false,false,false,true);
Check(3, [2,1,0,-0.0], false,false,false,false);
Check(3, [2,1,0,-double.Epsilon], false,false,false,true);
Check(3, [4,3,2,Math.BitDecrement(2.0)], false,false,false,true);
Check(3, [4,3,2,Math.BitIncrement(2.0)], false,false,false,false);
Check(3, [4,3,2,2], false,false,false,false);
Check(3, [double.MaxValue,1,0,-double.MaxValue], false,false,false,true);
foreach (var gap in new[] {double.NaN, double.NegativeInfinity, double.PositiveInfinity})
    Check(3, [5,4,3,gap,2,1,0,-1], false,false,false,false,false,false,false,true);
var random = new Random(342);
var series = Enumerable.Range(0, 5000).Select(i => i % 53 == 0 ? double.NaN : 20.0-i%21+random.Next(3)).ToArray();
for (int n=3; n<=10; ++n)
{
    var descending = Enumerable.Range(0, 2*n+2).Select(i => -1.0-i).ToArray();
    for (int length=0; length<=descending.Length; ++length)
        Check(n, descending[..length], Enumerable.Range(0,length).Select(i=>i>=n).ToArray());
    for (int j=1; j<=n; ++j)
    {
        foreach (var value in new[]{descending[j-1],descending[j-1]+1,double.NaN})
        {
            var sample = descending.ToArray();
            sample[j] = value;
            int first = j+n+(double.IsNaN(value) ? 1 : 0);
            Check(n, sample, Enumerable.Range(0,sample.Length).Select(i=>i>=first).ToArray());
        }
    }
    block.NBars = n;
    var result = block.Execute(series);
    for (int i=0; i<series.Length; ++i)
    {
        // Independent reference: check the whole window, with no running counter.
        bool good = i >= n && Enumerable.Range(i-n, n).All(j =>
            double.IsFinite(series[j]) && double.IsFinite(series[j+1]) && series[j] > series[j+1]);
        Require(result[i] == good, $"Window {i} for {n}");
    }
    foreach (int length in new[]{0,1,n,n+1,19,100,4999})
        Require(block.Execute(series[..length]).SequenceEqual(result.Take(length)), "Stable prefix");
}
foreach (int n in new[]{int.MinValue,-1,0,1,2,11,int.MaxValue})
{
    block.NBars = n;
    try { block.Execute([5,4,3,2]); throw new InvalidOperationException("Bad settings accepted"); }
    catch (ArgumentOutOfRangeException) { Require(block.NBars == n, "No mutation on error"); }
}
Console.WriteLine($"NBarsDown: {checks} checks passed.");
