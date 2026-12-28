using System.Reflection;
using System.Text.Json;
using TSLab.Script;
using TSLabIndicators;

// Independent oracle: the impulse response of the original 56-tap filter.
decimal[] response =
[
    35.52418194m, 29.33398965m, 18.42774496m, 5.341847567m,
    -7.023163695m, -16.17628156m, -20.65662104m, -20.32661158m,
    -16.27023906m, -10.35240127m, -4.596423992m, -0.5817527531m,
    0.9559211961m, 0.2191111431m, -1.861734281m, -4.04333043m,
    -5.234224328m, -4.851086292m, -2.960440887m, -0.1815496232m,
    2.591938701m, 4.535883446m, 5.180855695m, 4.54225353m,
    3.067145982m, 1.431012658m, 0.2740437883m, -0.0260722294m,
    0.5359717954m, 1.62749164m, 2.732295856m, 3.358959682m,
    3.221651455m, 2.332625794m, 0.9760510577m, -0.4132650195m,
    -1.420216677m, -1.796998735m, -1.54127228m, -0.8771442423m,
    -0.1561848839m, 0.2797065802m, 0.2245901578m, -0.3278853523m,
    -1.188784148m, -2.057741075m, -2.627040982m, -2.697374234m,
    -2.228994128m, -1.353679243m, -0.3089253193m, 0.6386689841m,
    1.276670767m, 1.513691845m, 1.377516078m, 1.615617397m
];
if (response.Length != 56 || response.Sum() != -0.9999999943m)
    throw new Exception("Invalid response");

var handler = new RBCI();
var source = DispatchProxy.Create<ISecurity, Feed>();
var feed = (Feed)(object)source;
int checks = 0;
IList<double> Run(double[] prices)
{
    feed.Closes = prices;
    var output = handler.Execute(source);
    if (output.Count != prices.Length) throw new Exception("Count");
    return output;
}
void Check(double value, double expected, double tolerance = 1e-8)
{
    if (double.IsNaN(expected) ? !double.IsNaN(value) :
        !double.IsFinite(value) || Math.Abs(value - expected) > tolerance)
        throw new Exception($"Expected {expected:R}, got {value:R}");
    checks++;
}
void Verify(double[] input)
{
    var output = Run(input);
    for (int i = 0; i < input.Length; ++i)
    {
        bool valid = i >= 55;
        decimal total = 0;
        for (int j = 0; valid && j < response.Length; j++)
        {
            double price = input[i - j];
            if (!double.IsFinite(price)) valid = false;
            else total += response[j] * (decimal)price;
        }
        Check(output[i], valid ? (double)total : double.NaN);
    }
}
try { handler.Execute(null!); throw new Exception("null"); } catch (ArgumentNullException) { }
for (int length = 0; length < 60; ++length)
    Verify(Enumerable.Repeat(100d, length).ToArray());

var pulse = new double[220];
pulse[100] = 1;
var actual = Run(pulse);
for (int j = 0; j < 56; ++j) Check(actual[100 + j], (double)response[j], 0);
Check(actual[99], 0, 0);
Check(actual[156], 0, 0);
Verify(pulse);
var step = Enumerable.Range(0, 240).Select(i => i < 100 ? 100d : 101d).ToArray();
Verify(step);
Check(Run(step)[99], -99.99999943, 1e-12);
Check(Run(step)[100], -64.47581749, 1e-12);
Check(Run(step)[155], -100.9999994243, 1e-12);
var movement = Enumerable.Range(0, 354).Select(i => ((i * 347) % 529 - 149) / 10d).ToArray();
var baseline = Run(movement);
Verify(movement);
var shifted = Run(movement.Select(v => v + 1000).ToArray());
for (int i = 55; i < movement.Length; i++)
    Check(shifted[i] - baseline[i], -999.9999943, 1e-10);
foreach (double gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    double[] broken = [.. movement];
    broken[88] = gap;
    Verify(broken);
    var result = Run(broken);
    for (int k = 88; k < 144; ++k) Check(result[k], double.NaN);
    Check(result[144], baseline[144], 0);
}
for (int k = 1; k <= movement.Length; k++)
{
    var part = Run(movement[..k]);
    for (int j = 0; j < k; j++) Check(part[j], baseline[j], 0);
}
foreach (double price in new[] { double.MaxValue, 1e306, 1e-300, -1e303 })
{
    var values = Run(Enumerable.Repeat(price, 110).ToArray());
    for (int j = 55; j < values.Count; j++) Check(values[j] / price, -0.9999999943, 4e-16);
}
var extremes = new double[112];
extremes[55] = double.MaxValue;
Check(Run(extremes)[55], double.NaN);
Check(Run(extremes)[111], 0, 0);
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    Verify(file.RootElement.GetProperty("Src").EnumerateArray().Select(bar => bar.GetProperty("close").GetDouble()).ToArray());
}
Console.WriteLine($"RBCI: {checks} checks passed.");

public class Feed : DispatchProxy
{
    public double[] Closes = [];
    protected override object Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_ClosePrices" ? Closes : throw new NotSupportedException(m?.Name);
}
