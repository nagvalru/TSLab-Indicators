using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

int checks = 0;
void Check(bool ok)
{
    if (!ok) throw new Exception($"Check {checks + 1} failed.");
    checks++;
}
void Equal(double actual, double expected)
{
    if (!(Math.Abs(actual - expected) <= 2e-12 * Math.Max(1, Math.Abs(expected))))
        throw new Exception($"Check {checks + 1}: {actual:R} != {expected:R}.");
    ++checks;
}
var start = new DateTime(2026, 12, 8, 21, 0, 0);
IDataBar[] bars = [];
var interval = new Interval(15, DataIntervals.MINUTE);
var sec = DispatchProxy.Create<ISecurity, Stub>();
((Stub)(object)sec).Read = method => method.Name switch
{
    "get_Bars" => bars,
    "get_IntervalInstance" => interval,
    _ => throw new NotSupportedException(method.Name)
};
void SetBars(int count, int minutes = 15) =>
    bars = Enumerable.Range(0, count).Select(i => (IDataBar)new DataBar { Date = start.AddMinutes(i * minutes) }).ToArray();

var block = new AvgLinRegError();
Check(!block.Continuous && block.CompressMode == RegressionCompression.None);
block.Continuous = true;
SetBars(4);
double[] original = [1, 3, 2, 4];
for (int i = 0; i < original.Length; i++) block.Execute(sec, original[i], i);
Equal(block.Execute(sec, 4, 3), 9.0 / 32);
Equal(block.Execute(sec, 4, 3), 9.0 / 32);
Equal(block.Execute(sec, -7, 3), Reference([1, 3, 2, -7]));
Equal(block.Execute(sec, 2, 2), 13.0 / 36);
Equal(block.Execute(sec, 4, 3), 9.0 / 32);

// Independent normal equations, using decimal arithmetic and raw moments.
static double Reference(List<double> data)
{
    if (data.Count < 3) return 0;
    decimal n = data.Count, x = 0, y = 0, xx = 0, xy = 0;
    for (int i = 0; i < n; i++)
    {
        x += i;
        y += (decimal)data[i];
        xx += i * i;
        xy += i * (decimal)data[i];
    }
    decimal slope = (n * xy - x * y) / (n * xx - x * x);
    decimal intercept = (y - slope * x) / n;
    decimal sum = 0;
    int count = 0;
    for (int i = 0; i < n; i++)
    {
        decimal actual = (decimal)data[i];
        if (actual == 0) continue;
        sum += Math.Abs((actual - intercept - slope * i) / actual);
        count++;
    }
    return count == 0 ? 0 : (double)(sum / count);
}

void Verify(double[] input, int minutes)
{
    SetBars(input.Length, minutes);
    interval = new Interval(minutes, DataIntervals.MINUTE);
    foreach (var mode in Enum.GetValues<RegressionCompression>())
    foreach (bool continuous in new[] { false, true })
    {
        var calc = new AvgLinRegError { CompressMode = mode, Continuous = continuous };
        var vector = calc.Execute(sec, input);
        Check(vector.Count == input.Length);
        var points = new List<double>();
        for (int i = 0; i < input.Length; i++)
        {
            if (mode == RegressionCompression.None) points.Add(input[i]);
            else if (i > 0)
            {
                var prev = bars[i - 1].Date;
                var current = bars[i].Date;
                if (prev.Date != current.Date || (mode == RegressionCompression.Hour && prev.Hour != current.Hour))
                    points.Add(input[i - 1]);
            }
            double expected = continuous || i == input.Length - 1 ? Reference(points) : 0;
            Equal(vector[i], expected);
            Equal(calc.Execute(sec, input[i], i), expected);
            Equal(calc.Execute(sec, input[i], i), expected);
        }
        var again = calc.Execute(sec, input);
        for (int i = 0; i < input.Length; i++) Equal(again[i], vector[i]);
    }
}
foreach (double[] sample in new double[][] { [], [0], [1, 3], [0, 2, 1, 7], [0, 0, 0], [1, 2, 3, 4],
         [-1, -3, -2, -4], [1, 3, 2, 4, 0, -1, 6, 5, 0, 9, 10, 3] })
    Verify(sample, 30);
Verify(new double[32], 15);
Verify(Enumerable.Range(1, 128).Select(i => (double)i).ToArray(), 15);
Verify(Enumerable.Range(0, 40).Select(i => i == 17 ? 1d : 0d).ToArray(), 15);
var random = new Random(370);
Verify(Enumerable.Range(0, 370).Select(i => i % 11 == 0 ? 0d : random.Next(-120, 121) / 8d).ToArray(), 30);
// A correction to the last value of a group must be used exactly once.
SetBars(10, 30);
var hourly = new AvgLinRegError { CompressMode = RegressionCompression.Hour, Continuous = true };
for (int i = 0; i < 10; i++) hourly.Execute(sec, i, i);
hourly.Execute(sec, 14, 7);
Equal(hourly.Execute(sec, 8, 8), Reference([1, 3, 5, 14]));
Equal(hourly.Execute(sec, 8, 8), Reference([1, 3, 5, 14]));
Equal(hourly.Execute(sec, 9, 9), Reference([1, 3, 5, 14]));
SetBars(6);
Equal(block.Execute(sec, new double[] { 1, 2, 3, 4, 5, 6 })[^1], 0);
Equal(block.Execute(sec, Enumerable.Repeat(1e290, 6).ToArray())[^1], 0);
SetBars(4);
foreach (double scale in new[] { 1e-250, 1e250, -1.0, 1.0 })
    Equal(block.Execute(sec, original.Select(x => x * scale).ToArray())[^1], 9.0 / 32);
foreach (var pair in new[] {
    (RegressionCompression.Hour, new Interval(60, DataIntervals.MINUTE)),
    (RegressionCompression.Hour, new Interval(3600, DataIntervals.SECONDS)),
    (RegressionCompression.Day, new Interval(1440, DataIntervals.MINUTE)),
    (RegressionCompression.Day, new Interval(1, DataIntervals.DAYS)) })
{
    interval = pair.Item2;
    block.CompressMode = pair.Item1;
    bool thrown = false;
    try { block.Execute(sec, original); }
    catch (InvalidOperationException) { thrown = true; }
    Check(thrown);
}
Console.WriteLine($"AvgLinRegError: {checks} checks passed.");

public class Stub : DispatchProxy
{
    public Func<MethodInfo, object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!);
}
