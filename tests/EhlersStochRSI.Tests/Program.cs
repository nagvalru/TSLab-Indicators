using TSLabIndicators;

int checks = 0;
double maxError = 0;
void Require(bool ok, string description)
{
    checks++;
    if (!ok) throw new InvalidOperationException(description);
}

void Equal(double actual, double expected, string label)
{
    if (double.IsNaN(expected)) Require(double.IsNaN(actual), label);
    else
    {
        double error = Math.Abs(actual - expected);
        maxError = Math.Max(error, maxError);
        Require(actual is >= 0 and <= 100 && error < 1e-10, $"{label}: {actual:R} expected {expected:R}");
    }
}

// Independent reference: absolute RSI levels from two decimal EMAs,
// direct min/max over the available history and an oldest-first WMA.
static double[] Reference(double[] prices, int r, int s, int w, bool signal)
{
    var levels = new List<decimal>();
    var ranks = new List<decimal>();
    var output = new List<double>();
    decimal gain = 0, loss = 0, past = 0, level = 50;
    double previous = double.NaN;
    foreach (double value in prices)
    {
        if (!double.IsFinite(value))
        {
            gain = loss = 0;
            level = 50;
            levels.Clear();
            ranks.Clear();
            output.Add(previous = double.NaN);
            continue;
        }
        decimal d = levels.Count == 0 ? 0 : (decimal)value - past;
        past = (decimal)value;
        gain = ((r - 1) * gain + 2 * Math.Max(d, 0)) / (r + 1);
        loss = ((r - 1) * loss + 2 * Math.Max(-d, 0)) / (r + 1);
        if (d != 0 || r == 1) level = gain + loss == 0 ? 50 : 100 * gain / (gain + loss);
        levels.Add(level);
        var range = levels.TakeLast(s);
        decimal lo = range.Min(), hi = range.Max();
        ranks.Add(hi == lo ? 50 : 100 * (level - lo) / (hi - lo));
        decimal sum = 0, weights = 0;
        int weight = 0;
        foreach (var rank in ranks.TakeLast(w))
        {
            sum += rank * ++weight;
            weights += weight;
        }
        double main = (double)(sum / weights);
        output.Add(signal ? previous : main);
        previous = main;
    }
    return output.ToArray();
}

var block = new EhlersStochRSI();
Require(block.RSIperiod == 9 && block.Stochperiod == 9 && block.WMAlength == 9 && !block.Trigger, "defaults");
foreach (int n in new[] { 0, 1, 2, 8, 9, 10, 17, 18, 19, 100 })
{
    double[] flat = Enumerable.Repeat(100d, n).ToArray();
    Require(block.Execute(flat).SequenceEqual(Enumerable.Repeat(50d, n)), $"flat {n}");
}
var random = new Random(251);
double[] sample = Enumerable.Range(0, 256).Select(i => (double)random.Next(5000, 5100)).ToArray();
sample[7] = sample[6];
sample[62] = double.NaN;
sample[77] = double.NegativeInfinity;
sample[78] = double.PositiveInfinity;
sample[155] = sample[156] = 900;
var saved = sample.ToArray();
foreach (var r in new[] { 1, 2, 9, 20 })
foreach (var s in new[] { 1, 2, 9, 20 })
foreach (var w in new[] { 1, 2, 9, 20 })
foreach (bool signal in new[] { false, true })
{
    var calc = new EhlersStochRSI { RSIperiod = r, Stochperiod = s, WMAlength = w, Trigger = signal };
    var expected = Reference(sample, r, s, w, signal);
    var actual = calc.Execute(sample);
    Require(actual.Count == sample.Length, "length");
    for (int i = 0; i < actual.Count; i++)
        Equal(actual[i], expected[i], $"{r}/{s}/{w}/{signal}/{i}");
    Require(calc.Execute(sample[79..]).SequenceEqual(actual.Skip(79)), "reset after gaps");
    Require(calc.Execute(sample[..170]).SequenceEqual(actual.Take(170)), "prefix");
}
Require(sample.SequenceEqual(saved), "input integrity");

var unsmoothed = new EhlersStochRSI { WMAlength = 1, Stochperiod = 2 };
foreach (double price in new[] { Math.BitDecrement(100d), 100, Math.BitIncrement(100d) })
{
    Equal(unsmoothed.Execute(new[] { 100d, 101d, 100d, price })[3],
        price < 100 ? 0 : price > 100 ? 100 : 50, "adjacent input prices");
}
var trend = Enumerable.Range(0, 300).Select(i => (double)i).ToArray();
Equal(unsmoothed.Execute(trend)[299], 50, "constant RSI at 100");
trend[0] = 2;
Equal(unsmoothed.Execute(trend)[299], 100, "tiny positive RSI changes near 100");
Equal(unsmoothed.Execute(trend.Select(p => -p).ToArray())[299], 0, "tiny negative RSI changes near 0");
var flatTail = new[] { 0d, 2d, 1d }.Concat(Enumerable.Repeat(1d, 16000)).Append(2d).ToArray();
Equal(unsmoothed.Execute(flatTail)[^2], 50, "decay preserves RSI");
Equal(unsmoothed.Execute(flatTail)[^1], 100, "recovery after a long pause");
foreach (var scale in new[] { double.Epsilon, 1e-220, 1e220, double.MaxValue })
{
    var a = block.Execute(new[] { -scale, scale, -scale, 0, scale, 0, -scale });
    var b = block.Execute(new[] { -1d, 1, -1, 0, 1, 0, -1 });
    for (int i = 0; i < b.Count; i++) Equal(a[i], b[i], "scale");
}
foreach (int invalid in new[] { 0, 21 })
foreach (var bad in new[] { new EhlersStochRSI { RSIperiod = invalid },
                           new EhlersStochRSI { Stochperiod = invalid },
                           new EhlersStochRSI { WMAlength = invalid } })
{
    try { bad.Execute(sample); Require(false, "invalid period accepted"); }
    catch (ArgumentOutOfRangeException) { checks++; }
}
try { block.Execute(null!); Require(false, "null accepted"); }
catch (ArgumentNullException) { checks++; }
Console.WriteLine($"EhlersStochRSI: {checks} checks passed, maximum absolute error {maxError:R}");
