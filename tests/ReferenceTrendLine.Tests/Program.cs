using System.Globalization;
using System.Text.Json;
using TSLabIndicators;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
int checkedBars = 0;
static void Require(bool ok, string problem)
{
    if (!ok) throw new InvalidOperationException(problem);
}

var block = new ReferenceTrendLine();
Require(!block.DrawRSTL && block.GetType().GetProperties().Single().Name == "DrawRSTL", "interface");
try
{
    block.Execute(null!);
    throw new Exception("null accepted");
}
catch (ArgumentNullException) { }

// Integer impulse responses independently recorded from the original filter
// (units of 1e-8). Use a direct decimal sum in chronological order.
int[] fastImpulse =
[
    -2232324, 2268676, 8389067, 14630380, 19282649, 21002638, 19282649, 14630380,
    8389067, 2268676, -2232324, -4296564, -3980614, -2082171, 243636, 1950580,
    2460929, 1799295, 470540, -831985, -1544722, -1456262, -733980, 201852,
    902504, 1093067, 766099, 145478, -447175, -750446, -671646, -304016,
    143433, 457475, 517589, 336708, 34406, -233637, -352280, -293522,
    -114249, 83536, 215524, 604133, -13046,
];
int[] slowImpulse =
[
    -514293, -398417, -262594, -107121, 66887, 258172, 465269, 686394,
    919334, 1161720, 1411056, 1664635, 1919533, 2172747, 2421320, 2662203,
    2892446, 3109071, 3309496, 3490921, 3651145, 3788045, 3899804, 3984915,
    4042329, 4071263, 4071263, 4042329, 3984915, 3899804, 3788045, 3651145,
    3490921, 3309496, 3109071, 2892446, 2662203, 2421320, 2172747, 1919533,
    1664635, 1411056, 1161720, 919334, 686394, 465269, 258172, 66887,
    -107121, -262594, -398417, -514293, -609634, -684602, -739452, -774847,
    -791630, -790940, -774085, -742482, -697718, -641613, -576108, -502957,
    -423873, -340812, -255923, -170217, -85902, -4113, 73700, 146422,
    213007, 272649, 324752, 368922, 405000, 433024, 453068, 465046,
    469058, 466041, 457855, 442491, 423019, 399201, 372169, 342736,
    311822, 280309, 249088, 219089, 191283, 166683, 146419, 131867,
    124645, 126836, -401854,
];
var random = new Random(9701);
var market = args.Length == 0 ? null : JsonDocument.Parse(File.ReadAllBytes(args[0])).RootElement
    .GetProperty("Src").EnumerateArray().Select(p => p.GetProperty("close").GetDouble()).ToArray();
var outputs = new List<IList<double>>();
foreach (bool slow in new[] { false, true })
{
    block.DrawRSTL = slow;
    int[] w = slow ? slowImpulse : fastImpulse;
    int n = w.Length;
    decimal sum = w.Sum();
    Require(n == (slow ? 99 : 45) && sum == (slow ? 99999999 : 100000003), "coefficient sums");
    foreach (double level in new[] { 0, 0.1, 50_000, -3.2, double.MaxValue, double.MinValue })
    {
        var flat = Enumerable.Repeat(level, 250).ToArray();
        Require(block.Execute(flat).SequenceEqual(flat), "flat price");
    }
    var pulse = new double[320];
    pulse[120] = 1;
    var response = block.Execute(pulse);
    for (int i = 0; i < pulse.Length; i++)
    {
        double expected = i >= 120 && i < 120 + n ? (double)(w[i - 120] / sum) : 0;
        Require(Math.Abs(expected - response[i]) < 2e-15, $"impulse at {i}");
    }

    var prices = Enumerable.Range(0, 650).Select(i => (double)random.Next(-10000, 10001) / 8).ToArray();
    void Check(double[] x)
    {
        var copy = x.ToArray();
        var y = block.Execute(Array.AsReadOnly(x));
        Require(y.Count == x.Length && x.SequenceEqual(copy), "size or mutation");
        for (int i = 0; i < y.Count; i++)
        {
            decimal total = 0;
            if (i >= n - 1)
                for (int lag = n - 1; lag >= 0; lag--)
                    total += (decimal)x[i - lag] * w[lag];
            double target = i < n - 1 ? x[i] : (double)(total / sum);
            Require(Math.Abs(y[i] - target) <= 3e-11, $"decimal {slow} at {i} {y[i]:R} vs {target:R}");
            checkedBars++;
        }
        foreach (int end in new[] { 0, 1, n - 2, n - 1, n, n + 1, 255, x.Length - 1 })
            Require(block.Execute(x[..end]).SequenceEqual(y.Take(end)), $"prefix {end}");
        if (x == market) outputs.Add(y);
    }
    Check(prices);
    if (market != null) Check(market);
    foreach (double gap in new[] { double.NaN, double.PositiveInfinity, double.NegativeInfinity })
    {
        var x = Enumerable.Repeat(50d, 400).ToArray();
        x[0] = x[155] = x[156] = gap;
        var y = block.Execute(x);
        for (int i = 0; i < x.Length; i++)
        {
            bool affected = i == 0 || i == n - 1 || (i >= 155 && i < 156 + n);
            Require(affected ? double.IsNaN(y[i]) : y[i] == 50, $"gap at {i}");
        }
    }
    var large = Enumerable.Repeat(0d, n).ToArray();
    large[^1] = double.MaxValue;
    large[^2] = -double.MaxValue;
    double limit = (double)((w[0] - w[1]) / sum);
    Require(Math.Abs(block.Execute(large).Last() / double.MaxValue - limit) < 2e-15, "overflow");
    Console.WriteLine($"slow={slow} width={n} flat={block.Execute(Enumerable.Repeat(50000d, 220).ToArray()).Last():R}");
}
if (args.Length > 1) File.WriteAllText(args[1], JsonSerializer.Serialize(outputs));
Console.WriteLine($"ReferenceTrendLine OK decimal checks={checkedBars}");
