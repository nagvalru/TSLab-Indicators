using System.Text.Json;
using TSLabIndicators;

// Independent reference: two integer-tap filters, separate decimal sums,
// then an arithmetic average over the unmodified differences.
long[] fast =
[
    2149840610L, 2065763732L, 1903728890L, 1675422436L, 1397053150L,
    1087951881L, 768869405L, 460244906L, 180517395L, -55294579L,
    -236660212L, -358140055L, -419497760L, -425331450L, -384279507L,
    -307917433L, -209443384L, -102335925L, 932767L, 89950015L,
    157131144L, 198149331L, 211989019L, 200639819L, 168532934L,
    121825067L, 67474241L, 12444305L, -37087682L, -76300416L,
    -102110543L, -113306266L, -110462105L, -95662166L, -72080453L,
    -43494435L, -13771970L, 13575268L, 35760416L, 50946166L,
    58339574L, 58160431L, 51486631L, 39984014L, 25619380L,
    10531475L, -3481453L, -14937154L, -22905986L, -27000514L,
    -27359080L, -24543322L, -19409837L, -12957482L, -6179734L,
    57542L, 5111297L, 8605279L, 10441921L, 10775684L,
    9966494L, 8537300L, 7142855L, 6599146L, -8151017L
];
long[] slow =
[
    825641231L, 822783080L, 814249974L, 800166909L, 780735197L,
    756232268L, 727009740L, 693478349L, 656105823L, 615409157L,
    571939540L, 526285643L, 479025123L, 430785482L, 382152880L,
    333706133L, 286021160L, 239614376L, 194972056L, 152532583L,
    112682658L, 75745482L, 41980052L, 11588603L, -15292889L,
    -38593393L, -58303888L, -74473108L, -87203043L, -96645874L,
    -102995666L, -106483424L, -107374524L, -105952115L, -102516944L,
    -97377645L, -90838346L, -83237046L, -74804382L, -65902734L,
    -56742995L, -47554314L, -38574209L, -29983549L, -21924972L,
    -14513858L, -7848072L, -1995891L, 3009728L, 7162164L,
    10478905L, 12994016L, 14755433L, 15824007L, 16272598L,
    16185271L, 15648336L, 14747659L, 13569946L, 12193896L,
    10695971L, 9140878L, 7591540L, 16019033L
];
long fastTotal = fast.Sum(), slowTotal = slow.Sum();
int checks = 0, real = 0;
if (fastTotal != 10000000000 || slowTotal != 9999999999 || new DigitalMACD().SignalMAPeriod != 5)
    throw new Exception("weights or defaults");

double[] Run(double[] input, int p = 5) =>
    new DigitalMACD { SignalMAPeriod = p }.Execute(input).ToArray();

void Check(double value, double expected, string label, double error = 0)
{
    checks++;
    if (expected.Equals(value) || double.IsFinite(value) && Math.Abs(value - expected) <= error) return;
    throw new Exception($"{label} got {value:R}, expected {expected:R}");
}

void Compare(double[] input, string name)
{
    var copy = input.ToArray();
    decimal? Filter(int i, long[] taps, long total)
    {
        decimal sum = 0;
        for (int j = 0; j < taps.Length; j++)
        {
            if (!double.IsFinite(copy[i - j])) return null;
            sum += (decimal)copy[i - j] * taps[j];
        }
        return sum / total;
    }
    var raw = new decimal?[input.Length];
    for (int i = 64; i < raw.Length; i++)
        raw[i] = Filter(i, fast, fastTotal) - Filter(i, slow, slowTotal);

    foreach (int p in Enumerable.Range(1, 20).Append(101))
    {
        var series = Run(input, p);
        if (series.Length != input.Length || !copy.SequenceEqual(input)) throw new Exception(name);
        for (int i = 0; i < input.Length; i++)
        {
            decimal? sum = i >= 63 + p ? 0m : null;
            for (int j = 0; sum.HasValue && j < p; j++) sum += raw[i - j];
            Check(series[i], sum.HasValue ? (double)(sum.Value / p) : double.NaN, $"{name}/{p}/{i}", 2e-10);
        }
    }
}

try { Run([], 0); throw new Exception("period"); }
catch (ArgumentOutOfRangeException) { }
try { new DigitalMACD().Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { }
var random = new Random(210);
var series = Enumerable.Range(0, 4096).Select(_ => random.Next(-2000000, 2000001) / 10.0).ToArray();
foreach (int n in new[] { 0, 1, 2, 63, 64, 65, 66, 67, 68, 69, 70, 83, 84, 85, 4096 })
    Compare(series[..n], "random");
Check(Run([1, 2, 3], int.MaxValue)[2], double.NaN, "oversize");
foreach (double price in new[] { 0.0, -0.1, 50000, double.MaxValue, double.MinValue })
    foreach (double value in Run(Enumerable.Repeat(price, 512).ToArray()).Skip(68))
        Check(value, 0, "flat");
var impulse = new double[200];
impulse[80] = 100;
Compare(impulse, "impulse");
Check(Run(impulse)[149], 0, "finite response");
var ramp = Enumerable.Range(0, 1000).Select(i => (double)i).ToArray();
Compare(ramp, "ramp");
var baseSignal = Run(ramp);
var large = Run(ramp.Select(x => 1e15 + x).ToArray());
for (int i = 0; i < ramp.Length; i++) Check(large[i], baseSignal[i], "translation");
foreach (double missing in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
{
    var gap = ramp[..512];
    gap[123] = missing;
    Compare(gap, "gap");
    var actual = Run(gap);
    Check(actual[191], double.NaN, "last missing");
    Check(actual[192], baseSignal[192], "recovery");
}
var extreme = Enumerable.Range(0, 512).Select(i => i % 2 == 0 ? 1.0 : -1.0).ToArray();
var scaled = Run(extreme.Select(x => x * double.MaxValue).ToArray());
var normal = Run(extreme);
for (int i = 68; i < scaled.Length; i++)
    Check(scaled[i] / double.MaxValue, normal[i], "extreme", 2e-15);
foreach (int p in new[] { 1, 3, 5, 20 })
{
    var full = Run(series, p);
    var prefix = Run(series[..1700], p);
    var suffix = Run(series[1500..], p);
    for (int i = 0; i < prefix.Length; i++) Check(prefix[i], full[i], "prefix");
    for (int i = 63 + p; i < suffix.Length; i++) Check(suffix[i], full[1500 + i], "suffix");
}
foreach (string path in args)
{
    using var data = JsonDocument.Parse(File.ReadAllBytes(path));
    double[] prices = data.RootElement.GetProperty("Src").EnumerateArray().Select(bar => bar.GetProperty("close").GetDouble()).ToArray();
    Compare(prices, path);
    real += prices.Length;
}
Console.WriteLine($"DigitalMACD passed {checks} values, real bars {real}.");
