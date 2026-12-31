using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new Exception(detail);
    ++checks;
}

var indicator = new TotalBars();
var security = DispatchProxy.Create<ISecurity, BarsProxy>();
var source = (BarsProxy)(object)security;
IList<double> Calculate(int length)
{
    source.Items = new IDataBar[length];
    var actual = indicator.Execute(security);
    Check(actual.Count == length, "Output length");
    for (int i = 0; i < length; ++i)
        Check(actual[i] == length, "Expected the full history length at every index");
    return actual;
}

try
{
    indicator.Execute(null!);
    throw new Exception("Null input was accepted");
}
catch (ArgumentNullException ex)
{
    Check(ex.ParamName == "source", "Argument name");
}

Calculate(0);
IList<double> prior = Array.Empty<double>();
for (int length = 1; length <= 128; ++length)
{
    var current = Calculate(length);
    for (int i = 0; i < prior.Count; ++i)
    {
        Check(prior[i] == length - 1, "Previous result was overwritten");
        Check(current[i] == prior[i] + 1, "Appended bar did not change the earlier count");
    }
    prior = current;
}

var shortened = Calculate(24);
Check(shortened[23] == 24 && prior[23] == 128, "Shortened history");
var extended = Calculate(25);
Check(extended[23] == 25 && shortened[23] == 24, "Bar 24 after appending a bar");
source.Items[0] = DispatchProxy.Create<IDataBar, UnreadableBar>();
source.Items[^1] = DispatchProxy.Create<IDataBar, UnreadableBar>();
Check(indicator.Execute(security).SequenceEqual(extended), "Bar contents cannot affect the total");
var second = DispatchProxy.Create<ISecurity, BarsProxy>();
((BarsProxy)(object)second).Items = new IDataBar[1];
Check(indicator.Execute(second).Single() == 1, "Independent instrument");
Check(indicator.Execute(security).SequenceEqual(extended), "Original instrument");
Calculate(100_000);
Calculate(100_001);
Calculate(0);
Console.WriteLine($"TotalBars.Tests {checks} checks passed.");

public class BarsProxy : DispatchProxy
{
    public IDataBar[] Items { get; set; } = [];
    protected override object Invoke(MethodInfo? method, object?[]? args) =>
        method?.Name == "get_Bars" ? Items : throw new NotSupportedException(method?.Name);
}

public class UnreadableBar : DispatchProxy
{
    protected override object Invoke(MethodInfo? method, object?[]? args) =>
        throw new InvalidOperationException("The count should not require bar data.");
}
