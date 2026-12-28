using System.Text.Json;
using TSLabIndicators;

var block = new RMI();
if (block.MOMperiod != 5 || block.RMIperiod != 14) throw new Exception("Defaults");
int checks = 0;
void Check(double value, double expected, double tolerance = 2e-10)
{
    if (double.IsNaN(expected) ? !double.IsNaN(value) :
        !double.IsFinite(value) || value < 0 || value > 100 || Math.Abs(value - expected) > tolerance)
        throw new Exception($"Expected {expected:R}, got {value:R}");
    checks++;
}
IList<double> Run(double[] prices, int lag = 5, int period = 14)
{
    block.MOMperiod = lag;
    block.RMIperiod = period;
    var result = block.Execute(prices);
    if (result.Count != prices.Length) throw new Exception("Length");
    return result;
}

// Independent reference. Compute ordinary decimal averages, then apply Wilder's recurrence.
void Verify(double[] prices, int lag, int period)
{
    var result = Run(prices, lag, period);
    decimal gain = 0, loss = 0;
    int start = 0;
    double last = double.NaN;
    for (int i = 0; i < prices.Length; i++)
    {
        if (!double.IsFinite(prices[i]))
        {
            gain = loss = 0;
            last = double.NaN;
            start = i + 1;
        }
        int count = i - start - lag + 1;
        if (count > 0)
        {
            decimal delta = (decimal)prices[i] - (decimal)prices[i - lag];
            decimal up = Math.Max(delta, 0), down = Math.Max(-delta, 0);
            if (count <= period)
            {
                gain += up;
                loss += down;
                if (count == period)
                {
                    gain /= period;
                    loss /= period;
                }
            }
            else
            {
                gain = (gain * (period - 1) + up) / period;
                loss = (loss * (period - 1) + down) / period;
            }
            if (count >= period && gain + loss > 0)
                last = (double)(100m * gain / (gain + loss));
        }
        Check(result[i], last);
    }
}
try { block.Execute(null!); throw new Exception("Null"); } catch (ArgumentNullException) { }
var rise = Enumerable.Range(0, 100).Select(i => 100d + i).ToArray();
var fall = rise.Reverse().ToArray();
var flat = Enumerable.Repeat(50d, 100).ToArray();
var move = Enumerable.Range(0, 256).Select(i => (double)((i * i * 31 + 73 * i) % 257 - 120)).ToArray();
move[61] = double.NaN;
move[131] = double.PositiveInfinity;
move[190] = double.NegativeInfinity;
for (int n = 1; n <= 20; n++)
for (int m = 1; m <= 20; m++)
{
    int first = n + m - 1;
    var up = Run(rise, m, n);
    var down = Run(fall, m, n);
    var unchanged = Run(flat, m, n);
    for (int i = 0; i < rise.Length; i++)
    {
        Check(up[i], i < first ? double.NaN : 100, 0);
        Check(down[i], i < first ? double.NaN : 0, 0);
        Check(unchanged[i], double.NaN);
    }
    Verify(move, m, n);
    if (m == 5 && n == 14)
    {
        var prefix = Run(move);
        for (int k = 0; k <= move.Length; k++)
        {
            var part = Run(move[..k]);
            for (int j = 0; j < k; j++) Check(part[j], prefix[j], 0);
        }
    }
}
var one = Run([1, 1, 2, 2, 1, 1, double.NaN, 1, 1, 2], 1, 1);
double[] expected = [double.NaN, double.NaN, 100, 100, 0, 0, double.NaN, double.NaN, double.NaN, 100];
for (int i = 0; i < one.Count; i++) Check(one[i], expected[i], 0);
var turn = Run([10, 12, 11, 12, 9], 1, 3);
Check(turn[3], 75);
Check(turn[4], 100d * 6 / 17);
Check(Run([0, 1, 0], 1, 2)[2], 50, 0);
foreach (double scale in new[] { double.Epsilon, 1e-300, 1, 1e305, double.MaxValue })
{
    double[] alternating = [scale, -scale, scale, -scale, 0];
    var edge = Run(alternating, 1, 2);
    Check(edge[2], 50);
    Check(edge[3], 25);
    Check(edge[4], 50);
}
var pause = new double[20005];
pause[0] = 1;
pause[1] = 4;
pause[^1] = double.Epsilon;
var series = Run(pause, 1, 2);
Check(series[2], 300d / 7);
Check(series[^2], series[2], 0);
Check(series[^1], 100);
Check(Run([1, 2], -2, 0)[1], 100);
Check(Run(rise, 100, 100)[38], double.NaN);
Check(Run(rise, 100, 100)[39], 100);
if (args.Length != 0)
{
    using var file = JsonDocument.Parse(File.ReadAllBytes(args[0]));
    var closes = file.RootElement.GetProperty("BarC").EnumerateArray().Select(x => x.GetDouble()).ToArray();
    for (int n = 1; n <= 20; n++)
    for (int m = 1; m <= 20; m++)
        Verify(closes, m, n);
}
Console.WriteLine($"RMI: {checks} checks passed.");
