using System.Reflection;
using TSLab.Script.Handlers;
using TSLabIndicators;

int checks = 0;
var results = new Dictionary<string, double>();
var context = DispatchProxy.Create<IContext, Stub>();
((Stub)(object)context).Read = (method, args) => method.Name == "get_ScriptResults"
    ? results : throw new NotSupportedException(method.Name);
var score = new SaveToScriptResult { Context = context, VariableVisual = "Score" };
var other = new SaveToScriptResult { Context = context, VariableVisual = "Цена" };

void Check(bool ok)
{
    if (!ok) throw new Exception($"Check {checks + 1} failed.");
    ++checks;
}

void Run(SaveToScriptResult block, string key, double value, int bar)
{
    long bits = BitConverter.DoubleToInt64Bits(value);
    Check(BitConverter.DoubleToInt64Bits(block.Execute(value, bar)) == bits);
    Check(BitConverter.DoubleToInt64Bits(results[key]) == bits);
}

Check(results.Count == 0);
Check(score.Execute(Array.Empty<double>()).Count == 0 && results.Count == 0);
Run(other, "Цена", 18.5, 0);
double[] values = [1.25, -5, 0, -0.0, double.Epsilon, double.MaxValue, double.MinValue,
    double.PositiveInfinity, double.NegativeInfinity, double.NaN, 3.125];
for (int bar = 0; bar < values.Length; bar++)
{
    Run(score, "Score", values[bar], bar);
    Check(results.Count == 2 && results["Цена"] == 18.5);
}
// Stream and per-bar execution must give the same result for every prefix.
for (int n = 1; n <= values.Length; n++)
{
    var source = Array.AsReadOnly(values[..n]);
    var output = score.Execute(source);
    Check(output.Count == n && results["Цена"] == 18.5);
    for (int i = 0; i < n; i++)
        Check(BitConverter.DoubleToInt64Bits(output[i]) == BitConverter.DoubleToInt64Bits(values[i]));
    Check(BitConverter.DoubleToInt64Bits(results["Score"]) == BitConverter.DoubleToInt64Bits(values[n - 1]));
}
Check(score.Execute(Array.Empty<double>()).Count == 0 && results["Score"] == 3.125);
// Recalculate the last bar, then restart with less history.
Run(score, "Score", -7.5, values.Length - 1);
Run(score, "Score", 2, 0);
Run(score, "Score", 0, 1);
Run(other, "Цена", -1.5, 1);
Check(results["Score"] == 0);
other.VariableVisual = "Score";
Run(other, "Score", 12.5, 2);
Check(results["Цена"] == -1.5 && results.Count == 2);
for (int bar = 0; bar < 10000; bar++)
    Run(score, "Score", Math.Sin(bar), bar);
Check(results.Count == 2);
Console.WriteLine($"SaveToScriptResult: {checks} checks passed.");

public class Stub : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
