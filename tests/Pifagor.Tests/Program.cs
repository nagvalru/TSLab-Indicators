using System.Globalization;
using TSLabIndicators;

var block = new Pifagor();
int checks = 0;

void Assert(bool ok, string detail)
{
    if (!ok) throw new InvalidOperationException(detail);
    checks++;
}

double Reference(double x)
{
    if (!double.IsFinite(x)) return double.NaN;
    var digits = Math.Abs(x).ToString("G", CultureInfo.InvariantCulture).Split('E')[0];
    int sum = digits.Where(char.IsAsciiDigit).Sum(ch => ch - '0');
    while (sum >= 10)
        sum = sum.ToString(CultureInfo.InvariantCulture).Sum(ch => ch - '0');
    return sum;
}

void Check(double[] values, double[] expected)
{
    var copy = values.ToArray();
    var actual = block.Execute(values);
    Assert(actual.Count == expected.Length, "Length");
    Assert(copy.SequenceEqual(values), "Input changed");
    for (int i = 0; i < actual.Count; i++)
        Assert(expected[i].Equals(actual[i]), $"Mismatch at {i} for {values[i]:R}: {actual[i]} vs {expected[i]}");
}

try { block.Execute(null!); throw new Exception("Missing argument check"); }
catch (ArgumentNullException ex) { Assert(ex.ParamName == "source", "Argument name"); }
Check([], []);
var saved = CultureInfo.CurrentCulture;
try
{
    foreach (string culture in new[] { "ru-RU", "en-US", "ar-SA" })
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        Check([0.0, -0.0, 9, -18, 19, 99, 12345, 998, -123.45, 123.45, 49918.7, 0.125, 1.25e-4],
              [0, 0, 9, 9, 1, 9, 6, 8, 6, 6, 2, 8, 8]);
        Check([double.NaN, 0.1, double.PositiveInfinity, 0.1 + 0.2, double.NegativeInfinity, 0.3],
              [double.NaN, 1, double.NaN, 7, double.NaN, 3]);
        Check([1e16, -1e17, 1e-5, -1e-100, 1e300, double.Epsilon, -double.Epsilon, 9.99e-87],
              [1, 1, 1, 1, 1, 5, 5, 9]);
        var special = new[] { double.MinValue, double.MaxValue, Math.BitIncrement(0.0), Math.BitDecrement(0.0),
            Math.BitIncrement(1.0), Math.BitDecrement(1.0), Math.BitIncrement(10.0), Math.BitDecrement(10.0),
            Math.BitDecrement(1e-4), Math.BitIncrement(1e-4), 9007199254740991, 9007199254740992, 1.2345678901234567e+105 };
        Check(special, special.Select(Reference).ToArray());
    }
}
finally { CultureInfo.CurrentCulture = saved; }

var whole = Enumerable.Range(0, 100001).Select(x => (double)x).ToArray();
Check(whole, whole.Select(x => x == 0 ? 0 : (x - 1) % 9 + 1).ToArray());
var random = new Random(350);
var bits = new byte[8];
var arbitrary = Enumerable.Range(0, 25000).Select(_ => {
    random.NextBytes(bits);
    return BitConverter.ToDouble(bits);
}).ToArray();
Check(arbitrary, arbitrary.Select(Reference).ToArray());
var prefix = arbitrary[..100];
var results = prefix.Select(Reference).ToArray();
for (int length = 1; length <= prefix.Length; ++length)
    Check(prefix[..length], results[..length]);
var edited = new[] { 123.45, -19.0, 0.001, 0.0 };
Check(edited, [6, 1, 1, 0]);
edited[1] = double.NaN;
Check(edited, [6, double.NaN, 1, 0]);
edited[1] = 99;
Check(edited, [6, 9, 1, 0]);
Console.WriteLine($"Pifagor.Tests {checks} checks passed.");
