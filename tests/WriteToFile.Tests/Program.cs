using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var tmp = Directory.CreateTempSubdirectory("TT-WriteTest-");
var instrument = DispatchProxy.Create<ISecurity, Stub>();
var context = DispatchProxy.Create<IContext, Stub>();
var sec = (Stub)(object)instrument;
var ctx = (Stub)(object)context;
var h = new WriteToFile { Context = context };
var path = Path.Combine(tmp.FullName, "FIXTURE_1M.txt");
var header = "<TICKER>,<PER>,<DATE>,<TIME>,<OPEN>,<HIGH>,<LOW>,<CLOSE>,<VOL>";
var date = new DateTime(2026, 12, 7, 23, 59, 0);
int assertions = 0;
void Check(bool ok, string message)
{
    if (!ok) throw new Exception(message);
    assertions++;
}
void Verify(params string[] rows)
{
    var actual = File.ReadAllLines(path);
    Check(actual.SequenceEqual(rows), string.Join(Environment.NewLine, actual.Take(4)));
}
void Reject<T>(Action action) where T : Exception
{
    var bytes = File.ReadAllBytes(path);
    try { action(); throw new Exception("Invalid export accepted"); }
    catch (T) { Check(bytes.SequenceEqual(File.ReadAllBytes(path)), "Previous export changed"); }
}
try
{
    var count = typeof(WriteToFile).GetCustomAttribute<InputsCountAttribute>();
    Check(count is { Value: 1, MaxValue: 200 }, "One instrument and up to 199 optional streams");
    var props = typeof(WriteToFile).GetProperties().Where(p => p.IsDefined(typeof(HandlerParameter))).ToArray();
    Check(props.Length == 4 && props.All(p => p.GetCustomAttribute<HandlerParameter>()!.NotOptimized), "Parameters");
    Check(h is { Header: "DATA0", Delimeter: ",", RealFormat: "0.000000", DirPath: "%temp%" }, "Defaults");
    h.DirPath = tmp.FullName;
    ctx.Closed = true;
    Check(h.Execute(instrument).Count == 0, "Empty input");
    Verify(header);
    ctx.Count = 2;
    sec.Bars = [new DataBar(date, 1, 2, 0.5, 1.25, 0, 900),
        new DataBar(date.AddMinutes(1), 1.25, 27, 1, 20, 42, 901)];
    const string first = "FIXTURE,1,20261207,235900,1.000000,2.000000,0.500000,1.250000,0.000000";
    const string second = "FIXTURE,1,20261208,000000,1.250000,27.000000,1.000000,20.000000,42.000000";
    double[] a = [0, -12.5], b = [7.125, 3];
    foreach (var culture in new[] { "ru-RU", "en-US" })
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
        h.Header = "DATA0";
        Check(h.Execute(instrument).SequenceEqual(new double[2]), "No numeric input");
        Verify(header, first, second);
        h.Execute(instrument, a);
        Verify(header + ",<DATA0>", first + ",0.000000", second + ",-12.500000");
        h.Execute(instrument, a, b);
        Verify(header + ",<DATA0>,<DATA1>", first + ",0.000000,7.125000", second + ",-12.500000,3.000000");
        h.Header = " signal ,price,unused";
        h.Execute(instrument, a, b);
        Verify(header + ",<SIGNAL>,<PRICE>", first + ",0.000000,7.125000", second + ",-12.500000,3.000000");
        var snapshot = File.ReadAllBytes(path);
        h.Execute(instrument, 0d, 7.125d, 0d);
        h.Execute(instrument, -12.5d, 3d, 1d);
        Check(snapshot.SequenceEqual(File.ReadAllBytes(path)), "Scalar and stream results differ");
        h.Execute(instrument, 0d);
        h.Execute(instrument, 1d);
        Verify(header, first, second);
        h.Execute(instrument);
        Verify(header, first, second);
    }
    ctx.Closed = false;
    h.Execute(instrument);
    Verify(header, first);
    ctx.Count = 1;
    h.Execute(instrument, 0d);
    Verify(header);
    ctx.Count = 2;
    ctx.Closed = true;
    h.Header = "";
    h.Execute(instrument, a, b);
    Verify(header + ",<DATA0>,<DATA1>", first + ",0.000000,7.125000", second + ",-12.500000,3.000000");
    h.Header = "same,SAME";
    Reject<ArgumentException>(() => h.Execute(instrument, a, b));
    Reject<ArgumentException>(() => h.Execute(instrument, new double[1]));
    h.Header = "ignored";
    h.Delimeter = ";";
    h.RealFormat = "0.00";
    h.Execute(instrument);
    Verify(header.Replace(',', ';'), "FIXTURE;1;20261207;235900;1.00;2.00;0.50;1.25;0.00",
        "FIXTURE;1;20261208;000000;1.25;27.00;1.00;20.00;42.00");
    h.RealFormat = "Q2";
    Reject<FormatException>(() => h.Execute(instrument));
    Check(tmp.GetFiles().Length == 1, "Orphaned partial file");
    h.RealFormat = "0.000000";
    h.Header = "DATA0";
    h.Delimeter = ",";
    h.Execute(instrument, Enumerable.Repeat<IList<double>>(a, 199).ToArray());
    var max = File.ReadAllLines(path);
    Check(max[0].EndsWith("<DATA198>") && max.All(row => row.Split(',').Length == 208), "199 series");
    sec.Bars = Enumerable.Range(0, 100001).Select(i =>
        (IDataBar)new DataBar(date.AddMinutes(i), 50, 55, 45, 50, i % 100, 0)).ToArray();
    var extra = Enumerable.Range(0, sec.Bars.Length).Select(i => i * 0.125).ToArray();
    foreach (int columns in new[] { 0, 1, 2 })
    {
        var series = Enumerable.Repeat<IList<double>>(extra, columns).ToArray();
        foreach (int n in new[] { 100000, 100001 })
        {
            ctx.Count = n;
            h.Execute(instrument, series);
            var times = new double[7];
            long start = GC.GetAllocatedBytesForCurrentThread();
            for (int j = 0; j < times.Length; j++)
            {
                long t = Stopwatch.GetTimestamp();
                h.Execute(instrument, series);
                times[j] = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
            }
            long bytes = (GC.GetAllocatedBytesForCurrentThread() - start) / times.Length;
            Array.Sort(times);
            Console.WriteLine($"{n} closed bars + {columns} series, full export, median of 7: {times[3]:F3} ms, {bytes} B/run, {new FileInfo(path).Length} B file");
            int i = 0;
            foreach (var row in File.ReadLines(path).Skip(1))
            {
                var cells = row.Split(',');
                Check(cells.Length == 9 + columns && cells[2] + cells[3] == date.AddMinutes(i).ToString("yyyyMMddHHmmss")
                    && double.Parse(cells[8], CultureInfo.InvariantCulture) == i % 100
                    && cells.Skip(9).All(s => double.Parse(s, CultureInfo.InvariantCulture) == extra[i]), $"row {i}");
                i++;
            }
            Check(i == n, "Row count");
        }
    }
    Console.WriteLine($"PASS: {assertions} checks");
}
finally
{
    if (File.Exists(path)) File.Delete(path);
    tmp.Delete();
}

public class Stub : DispatchProxy
{
    public int Count;
    public bool Closed;
    public IDataBar[] Bars = [];
    protected override object Invoke(MethodInfo? m, object?[]? args) => m?.Name switch
    {
        "get_Bars" => Bars, "get_Symbol" => "FIXTURE",
        "get_IntervalInstance" => new Interval(1, DataIntervals.MINUTE),
        "get_BarsCount" => Count, "get_IsLastBarClosed" => Closed,
        _ => throw new NotSupportedException(m?.Name)
    };
}
