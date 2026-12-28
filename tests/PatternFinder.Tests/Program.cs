using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLabIndicators;

int checks = 0;
var model = new PatternFinder();
var security = DispatchProxy.Create<ISecurity, Feed>();
var feed = (Feed)(object)security;
IList<double> Run(int number, Bar[] rows)
{
    model.PatternNo = number;
    feed.Open = Array.ConvertAll(rows, r => r.Open);
    feed.High = Array.ConvertAll(rows, r => r.High);
    feed.Low = Array.ConvertAll(rows, r => r.Low);
    feed.Close = Array.ConvertAll(rows, r => r.Close);
    var result = model.Execute(security);
    if (result.Count != rows.Length) throw new Exception("Length");
    ++checks;
    return result;
}
void Test(int mode, int expected, params Bar[] rows)
{
    if (Run(mode, rows)[^1] != expected)
        throw new Exception($"Pattern {mode}: {string.Join(", ", rows.AsEnumerable())}, expected {expected}");
    ++checks;
}
void Prefixes(Bar[] rows, bool everyBar)
{
    for (int n = 0; n < 16; ++n)
    {
        var full = Run(n, rows);
        for (int i = 0; i < full.Count; i++)
        {
            if (full[i] is not (0 or 1)) throw new Exception("Not binary");
            if (everyBar || i < 10 || i % 53 == 0)
            {
                var prefix = Run(n, rows[..(i + 1)]);
                for (int j = 0; j <= i; j++)
                {
                    if (full[j] != prefix[j]) throw new Exception($"Prefix {n}/{i}/{j}");
                    ++checks;
                }
            }
        }
    }
}

if (model.PatternNo != 0) throw new Exception("Default");
for (int n = 0; n < 16; ++n)
{
    Run(n, []);
    if (Run(n, Enumerable.Repeat(new Bar(1,1,1,1), 24).ToArray()).Any(x => x != 0))
        throw new Exception("Flat input");
}
foreach (int n in new[] {-1, 16})
{
    try { Run(n, []); throw new Exception("Invalid index accepted"); }
    catch (ArgumentOutOfRangeException) { ++checks; }
}

// The first complete pair is sufficient. Shadows do not define engulfing.
Bar up = new(100,111,99,110), down = new(110,111,99,100);
Test(0, 1, new(100,106,99,105), new(105,106,97,98));
Test(0, 0, up, down);
Test(1, 1, new(105,120,87,100), up);
Test(1, 0, down, up);
Test(1, 0, down, new(100.1,112,99,111));
Test(2, 1, new(100,106,99,105), down, new(100,100,98,99));
Test(2, 0, new(100,106,99,105), down, new(97,100,96,99));
Test(3, 1, new(105,106,99,100), up, new(110,112,110,111));
Test(3, 0, new(105,106,99,100), up, new(108,111,106,110));
Test(4, 1, up, new(111,112,100,103));
Test(4, 0, up, new(111,112,103,105));
Test(4, 0, up, new(110.5,111.5,101.5,104.5)); // exactly 60%
Test(4, 0, new(10,11,10,11), new(11.02,11.1,10.1,10.42));
Test(4, 1, new(10,11,10,11), new(11.02,11.1,10.1,10.41999));
Test(4, 1, new(.010,.011,.010,.011), new(.0111,.0112,.010,.0103));
Test(5, 1, down, new(99,109,98,107));
Test(5, 0, down, new(99,109,98,105));

// A true doji must match without testing the sign of a zero-length body.
Bar top = new(113,115,112,113), bottom = new(97,98,95,97);
Bar drop = new(111,112,101,102), rise = new(99,109,98,108);
Test(6, 1, up, top, drop);
Test(7, 1, down, bottom, rise);
Test(8, 0, up, top, drop);
Test(9, 0, down, bottom, rise);
Test(6, 0, up, top, new(111,112,103,105));
Test(7, 0, down, new(97,97,88,88), rise);
Test(9, 0, down, new(97,97,88,88), rise);
Test(8, 0, up, new(113,115,111,114), new(112,112,109,111));
Test(8, 1, up, new(113,115,111,114), drop);
Test(8, 1, up, new(114,115,111,113), drop);
Test(8, 0, up, new(114,115,112,113), drop); // one third
Test(9, 1, down, new(97,98,94,96), rise);
Test(9, 1, down, new(96,98,94,97), rise);
Test(9, 0, down, new(100,101,97,99), rise);
Test(10, 1, down, new(100,115,98,105));
Test(11, 1, up, new(108,115,98,105));
Test(10, 0, down, up);
Test(11, 0, up, down);
Test(12, 1, down, new(107,107,94,95), new(103,103,91,92));
Test(12, 0, down, new(107,107,94,95), new(103,103,91,96));
Test(13, 1, up, new(107,116,106,115), new(110,121,110,120));
Test(13, 0, up, new(107,116,106,115), new(110,122,107,119)); // 20%
Test(13, 0, new(100,101,100,101), new(100.5,103,100,103), new(102,110,102,109));
Test(14, 1, up, new(108,110,102,103), new(107,108,99,100));
Test(15, 1, down, new(102,110,102,107), new(103,109,101,108));
Test(14, 0, up, new(108,110,102,103), new(108,108,99,100));
Test(15, 0, down, new(102,110,102,107), new(103,109,101,107));
foreach (var missing in new Bar[] { new(101,102,99,double.NaN), new(101,double.PositiveInfinity,99,100), new(101,98,100,100) })
{
    Test(0, 0, up, missing);
    Test(8, 0, up, missing, drop);
    Test(6, 1, missing, up, top, drop);
}
Prefixes([up, down, bottom, rise, up, top, drop, down, up], true);
if (args.Length == 1)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var rows = file.RootElement.GetProperty("Src").EnumerateArray().Select(b => new Bar(
        b.GetProperty("open").GetDouble(), b.GetProperty("high").GetDouble(),
        b.GetProperty("low").GetDouble(), b.GetProperty("close").GetDouble())).ToArray();
    Prefixes(rows, false);
    foreach (var (key, n) in new[] { ("Bear", 0), ("Bull", 1), ("BearNext", 2), ("BullNext", 3) })
    {
        var reference = file.RootElement.GetProperty(key).EnumerateArray().Select(t => t.GetDouble()).ToArray();
        if (!Run(n, rows).SequenceEqual(reference)) throw new Exception(key);
        checks += reference.Length;
    }
}
Console.WriteLine($"PatternFinder: {checks} checks passed.");

readonly record struct Bar(double Open, double High, double Low, double Close);
public class Feed : DispatchProxy
{
    public double[] Open = [], High = [], Low = [], Close = [];
    protected override object Invoke(MethodInfo? m, object?[]? args) => m?.Name switch
    {
        "get_OpenPrices" => Open, "get_HighPrices" => High,
        "get_LowPrices" => Low, "get_ClosePrices" => Close,
        _ => throw new NotSupportedException(m?.Name)
    };
}
