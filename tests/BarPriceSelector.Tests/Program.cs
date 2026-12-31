using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLabIndicators;

int checks = 0;
void Require(bool ok, string id)
{
    if (!ok) throw new InvalidOperationException(id);
    ++checks;
}

var block = new BarPriceSelector();
var start = new DateTime(2026, 12, 21, 23, 58, 0);
IDataBar Bar(int i, double o, double h, double l, double c) =>
    new DataBar(start.AddMinutes(i), o, h, l, c, 10 + i, 300 + i)
    {
        OriginalFirstIndex = 5 * i,
        OriginalLastIndex = 5 * i + 4,
        IsAdditional = i == 2,
        IsReadonly = i % 2 == 0
    };

Require(block.Price == 0, "Default price");
var random = new Random(335);
var sample = Enumerable.Range(0, 2048).Select(i =>
{
    int low = random.Next(-100000, 100000);
    int high = low + random.Next(0, 10000);
    return Bar(i, random.Next(low, high + 1) / 100d, high / 100d, low / 100d,
        random.Next(low, high + 1) / 100d);
}).ToArray();
var input = Feed.New(sample);
foreach (int n in new[] { 0, 1, 2, 3, 4, 5, 6, 0 })
{
    block.Price = n;
    Require(block.Execute(Feed.New([])).Count == 0, "Empty input");
    var values = block.Execute(input);
    Require(values.Count == sample.Length, "Length");
    var prefix = block.Execute(Feed.New(sample[..321]));
    Require(values.Take(321).SequenceEqual(prefix), "No lookahead");
    Require(values.Skip(123).SequenceEqual(block.Execute(Feed.New(sample[123..]))), "No history dependency");
    for (int i = 0; i < sample.Length; ++i)
    {
        var bar = sample[i];
        decimal h = (decimal)bar.High, l = (decimal)bar.Low, c = (decimal)bar.Close;
        double expected = n switch
        {
            0 => bar.Close, 1 => bar.Open, 2 => bar.Low, 3 => bar.High,
            4 => (double)(l + (h - l) / 2),
            5 => (double)(l + (h - l + (c - l)) / 3),
            _ => (double)((c + (h + l) / 2) / 2)
        };
        Require(Math.Abs(values[i] - expected) <= 2 * Math.Abs(Math.BitIncrement(expected) - expected), "Price " + n);
    }
    foreach (double x in new[] { 0.1, 100.1, -0.1, 0, double.MaxValue, double.MinValue, double.Epsilon })
        Require(block.Execute(Feed.New([Bar(0, x, x, x, x)])).Single() == x, "Flat bar");
    if (n == 6) Require(values.SequenceEqual(new WeightedClose().Execute(input)), "Weighted close");
    if (n is 4 or 5 or 6)
    {
        double max = double.MaxValue;
        foreach (int sign in new[] { 1, -1 })
        {
            double x = max * sign;
            double value = block.Execute(Feed.New([Bar(0, x, Math.Max(x, x / 2), Math.Min(x, x / 2), x * 0.75)])).Single();
            Require(Math.Abs(value - x * 0.75) <= Math.ScaleB(1, 973), "Large quotes");
        }
        var missing = block.Execute(Feed.New([Bar(0, 1, 2, 0, double.NaN), Bar(1, 1, double.NaN, 0, 1), Bar(2, 1, 2, 0, 1)]));
        Require((n == 4 ? missing[0] == 1 : double.IsNaN(missing[0])) && double.IsNaN(missing[1]) && missing[2] == 1, "Missing quote");
    }
}
foreach (int n in new[] { int.MinValue, -1, 7, int.MaxValue })
{
    block.Price = n;
    try
    {
        block.Execute(input);
        throw new InvalidOperationException("Bad price code accepted");
    }
    catch (ArgumentOutOfRangeException) { ++checks; }
}
Console.WriteLine($"BarPriceSelector: {checks} checks passed.");

public class Feed : DispatchProxy
{
    private IDataBar[] bars = [];
    public static ISecurity New(IDataBar[] data)
    {
        var instance = Create<ISecurity, Feed>();
        var feed = (Feed)(object)instance;
        feed.bars = data;
        return instance;
    }

    protected override object? Invoke(MethodInfo? m, object?[]? args) => m?.Name switch
    {
        "get_Bars" => bars,
        "get_OpenPrices" => bars.Select(b => b.Open).ToArray(),
        "get_HighPrices" => bars.Select(b => b.High).ToArray(),
        "get_LowPrices" => bars.Select(b => b.Low).ToArray(),
        "get_ClosePrices" => bars.Select(b => b.Close).ToArray(),
        _ => throw new NotSupportedException(m?.Name)
    };
}
