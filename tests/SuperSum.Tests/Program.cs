using TSLabIndicators;

var block = new SuperSum();
int checks = 0;
void Require(bool ok, string id)
{
    if (!ok) throw new InvalidOperationException(id);
    ++checks;
}
void Reject(Action run)
{
    try { run(); }
    catch (ArgumentException) { ++checks; return; }
    throw new InvalidOperationException("Bad input accepted");
}
void CheckRow(double[] values, double expected)
{
    var streams = values.Skip(1).Select(v => (IList<double>)new[] { v }).ToArray();
    var result = block.Execute(new[] { values[0] }, streams);
    Require(result.Count == 1 && result[0].Equals(expected), "Stream result");
    foreach (int i in new[] { 0, 1, 1000, 1_000_000, int.MaxValue })
    {
        double value = block.Execute(values[0], values.Skip(1).Append((double)i).ToArray());
        Require(value.Equals(expected), "Scalar result");
    }
}
Require(block.Execute(Array.Empty<double>(), Array.Empty<double>()).Count == 0, "Empty series");
Reject(() => block.Execute(new[] { 1d }, new[] { 1d, 2d }));
Reject(() => block.Execute(new[] { 1d }));
Reject(() => block.Execute(new[] { 1d }, Enumerable.Repeat<IList<double>>(new[] { 1d }, 100).ToArray()));
Reject(() => block.Execute(1d, 3d));
Reject(() => block.Execute(1d, new double[101]));
CheckRow([1e-14, 1e-14], 2e-14);
CheckRow([0.1, 0.2], 0.1 + 0.2);
CheckRow([83710, 83420, 83460], 250590);
CheckRow([1e16, -1e16, 1], 1);
CheckRow([1e16, 1, -1e16], 1);
CheckRow([1, 1e16, -1e16], 1);
CheckRow([0, 0, 0], 0);
CheckRow([double.MaxValue, double.MaxValue, -double.MaxValue], double.MaxValue);
CheckRow([double.MaxValue, double.MaxValue, 0], double.PositiveInfinity);
CheckRow([double.MinValue, double.MinValue, double.MaxValue], double.MinValue);
CheckRow([double.Epsilon, double.Epsilon, -double.Epsilon], double.Epsilon);
CheckRow([1, double.NaN, 2], double.NaN);
CheckRow([1, double.PositiveInfinity, double.NegativeInfinity], double.NaN);
CheckRow([1, double.NegativeInfinity, 4], double.NegativeInfinity);
CheckRow([double.PositiveInfinity, double.MaxValue, double.MaxValue], double.PositiveInfinity);
CheckRow([1e280, 1e160, double.Epsilon, -1e280, -1e160], double.Epsilon);
double half = Math.ScaleB(1, -53);
CheckRow([1e150, 1, half, -1e150], 1);
CheckRow([1e150, 1, half, double.Epsilon, -1e150], Math.BitIncrement(1));
CheckRow([-1e150, -1, -half, -double.Epsilon, 1e150], Math.BitDecrement(-1));
CheckRow(Enumerable.Repeat(.1, 100).ToArray(), 10);

var rng = new Random(330);
foreach (int count in Enumerable.Range(2, 99))
{
    // All values here are multiples of 1/256. Integer units give the exact sum.
    const int bars = 512;
    var inputs = Enumerable.Range(0, count)
        .Select(_ => (IList<double>)Enumerable.Range(0, bars).Select(_ => rng.Next(-1000000, 1000001) / 256d).ToArray())
        .ToArray();
    var expected = new long[bars];
    foreach (var column in inputs)
        for (int i = 0; i < bars; ++i)
            expected[i] += (long)(column[i] * 256);
    var result = block.Execute(inputs[0], inputs[1..]);
    Require(result.Count == bars, "Length");
    double[] data = new double[count];
    for (int i = 0; i < bars; ++i)
    {
        for (int j = 1; j < count; ++j) data[j - 1] = inputs[j][i];
        data[^1] = i;
        Require(result[i] == expected[i] / 256d, "All counts, stream");
        Require(block.Execute(inputs[0][i], data) == result[i], "All counts, scalar");
        Require(data[^1] == i, "Index unchanged");
    }
    inputs[^1][^1] += 10;
    var updated = block.Execute(inputs[0], inputs[1..]);
    Require(updated[^1] == result[^1] + 10, "Last update");
    for (int i = 0; i < bars - 1; ++i)
        Require(updated[i] == result[i], "Previous bars unaffected");
    var prefix = inputs.Select(x => (IList<double>)x.Take(37).ToArray()).ToArray();
    Require(block.Execute(prefix[0], prefix[1..]).SequenceEqual(result.Take(37)), "History prefix");
}
Console.WriteLine($"SuperSum: {checks} checks passed.");
