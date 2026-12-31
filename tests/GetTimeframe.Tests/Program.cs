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

var block = new GetTimeframe();
var start = new DateTime(2026, 1, 29, 10, 45, 0);
IDataBar[] Bars(IEnumerable<DateTime> dates) => dates.Select((t, i) =>
    (IDataBar)new DataBar(t, i, i+3, i-2, i+1, 100+i, 7)).ToArray();
void Check(double value, params DateTime[] dates)
{
    var bars = Bars(dates);
    var result = block.Execute(Feed.New(bars));
    Require(result.Count == dates.Length, "Length");
    for (int i = 0; i < result.Count; ++i)
    {
        Require(result[i] == (i < 3 ? 0 : value),
            $"Bar {i} from {dates[0]:O}, expected {value}, got {result[i]}");
        Require(dates[i] == bars[i].Date, "Source unchanged");
    }
}
DateTime[] Grid(Func<int, DateTime> step, int count = 8) =>
    Enumerable.Range(0, count).Select(step).ToArray();
for (int n = 0; n < 4; ++n)
    Check(0, Grid(i => start.AddMinutes(i), n));
foreach (var (span, expected) in new (TimeSpan, double)[] {
    (TimeSpan.FromSeconds(45),45), (TimeSpan.FromSeconds(90),90),
    (TimeSpan.FromMinutes(45),45), (TimeSpan.FromMinutes(90),90),
    (TimeSpan.FromMinutes(75),75), (TimeSpan.FromHours(18),18),
    (TimeSpan.FromHours(24),1), (TimeSpan.FromHours(36),36),
    (TimeSpan.FromDays(7),7), (TimeSpan.FromMilliseconds(250),0.25),
    (TimeSpan.Zero,0), (TimeSpan.FromMinutes(-1),0) })
    Check(expected, Grid(i => start + i * span));
Check(0, start, start.AddMinutes(1), start.AddMinutes(3), start.AddMinutes(6));
Check(0, start, start.AddHours(1), start.AddHours(25), start.AddHours(25).AddMinutes(1));
Check(0, start, start.AddSeconds(1), start.AddSeconds(2).AddTicks(1), start.AddSeconds(5));
Check(5, start, start.AddHours(2), start.AddMinutes(125), start.AddMinutes(130));
Check(5, start, start.AddMinutes(5), start.AddMinutes(35), start.AddMinutes(40));
Check(5, start, start.AddMinutes(5), start.AddMinutes(10), start.AddMinutes(12));
Check(1, start, start.AddDays(1), start.AddDays(4), start.AddDays(5));
Check(1, start, start.AddMonths(1), start.AddMonths(2), start.AddMonths(5));
Check(1, new DateTime(2024,1,31), new DateTime(2024,2,29),
    new DateTime(2024,3,31), new DateTime(2024,4,30));
Check(0, new DateTime(2024,1,1), new DateTime(2024,2,1),
    new DateTime(2024,3,1,1,0,0), new DateTime(2024,4,1,3,0,0));
Check(0, DateTime.MinValue, DateTime.MaxValue, DateTime.MaxValue, DateTime.MaxValue);
foreach (int n in new[] {1, 2, 3, 5, 6, 12, 24})
    foreach(int day in new[] {1, 28, 29, 30, 31})
        for(int year = 2023; year <= 2026; ++year)
            Check(n, Grid(i => new DateTime(year,1,day,10,0,0).AddMonths(n*i)));
var random = new Random(341);
for (int j = 0; j < 500; ++j)
{
    int size = 1 + random.Next(59);
    int unit = new[]{1,60,3600}[j%3];
    if (unit == 3600 && size % 24 == 0) ++size;
    int seconds = size * unit;
    var origin = new DateTime(2020,1,1).AddSeconds(random.Next(260000000));
    var steps = new[]{seconds,seconds,seconds};
    steps[j % 3] += random.Next(1, 10000);
    Check(size, origin, origin.AddSeconds(steps[0]),
        origin.AddSeconds(steps[0]+steps[1]), origin.AddSeconds(steps.Sum()));
}
var sample = Grid(i => start.AddMinutes(i <= 3 ? i*5 : i+12), 500);
Check(5, sample);
Check(1, sample[3..]);
foreach(int n in new[]{1,2,3,4,5,39,100,499})
    Check(5, sample[..n]);
var changed = (DateTime[])sample.Clone();
changed[1] = start.AddMinutes(2);
Check(0, changed);
Check(5, sample);
Console.WriteLine($"GetTimeframe: {checks} checks passed.");

public class Feed : DispatchProxy
{
    private IDataBar[] bars = [];
    public static ISecurity New(IDataBar[] data)
    {
        var instance = Create<ISecurity, Feed>();
        ((Feed)(object)instance).bars = data;
        return instance;
    }

    protected override object? Invoke(MethodInfo? m, object?[]? args) =>
        m?.Name == "get_Bars" ? bars : throw new NotSupportedException(m?.Name);
}
