using System.Diagnostics;
using System.Reflection;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

int checks = 0;
void Require(bool ok, string message)
{
    if (!ok) throw new InvalidOperationException(message);
    checks++;
}

foreach (var t in new[] { typeof(HasActivePositionByName), typeof(ЕстьАктивнаяПозицияПоИмени) })
{
    Require(typeof(IBar2BoolHandler).IsAssignableFrom(t), "per-bar BOOL");
    Require(t.GetCustomAttribute<InputsCountAttribute>()?.Value == 1, "one instrument");
    Require(t.GetCustomAttribute<OutputTypeAttribute>()?.Value == TemplateTypes.BOOL, "BOOL");
    Require(t.IsDefined(typeof(HandlerInvisible)) == (t == typeof(ЕстьАктивнаяПозицияПоИмени)), "one visible type");
    var p = t.GetProperties().Single(p => p.IsDefined(typeof(HandlerParameter)));
    Require(p.GetCustomAttribute<System.ComponentModel.DisplayNameAttribute>()?.DisplayName
        is "Entry block name" or "Имя блока открытия", "desktop name");
    Require(p.Name == "EntryBlockName" && p.GetCustomAttribute<HandlerParameter>()!.NotOptimized, "fixed parameter");
    Require((string?)p.GetValue(Activator.CreateInstance(t)) == "openLong", "default name");
}

var main = new HasActivePositionByName();
var alias = new ЕстьАктивнаяПозицияПоИмени();
void Test(ISecurity? s, string? name, int i, bool expected)
{
    main.EntryBlockName = alias.EntryBlockName = name!;
    Require(main.Execute(s!, i) == expected, $"primary {name} bar {i}");
    Require(alias.Execute(s!, i) == expected, $"legacy {name} bar {i}");
}

var a = new Book(24);
Test(null, "openLong", 0, false);
Test(a.Security, "openLong", -1, false);
Test(a.Security, "openLong", 1, false);
a.Add("openLong", 1, 4);
a.Add("secondBuy", 3, 8);
a.Add("openLong", 9, 12);
a.Add("openLong", 10, 11);
a.Add("Вход 1", 13, 16);
a.Add("openLong", 18, null);
foreach (int i in Enumerable.Range(0, 24).Concat([1, 8, 3, 10, 11, 23, 0]))
{
    var expected = i is >= 1 and < 4 or >= 9 and < 12 or >= 18;
    Test(a.Security, "openLong", i, expected);
    Test(a.Security, "  openLong\t", i, expected);
    Test(a.Security, "secondBuy", i, i is >= 3 and < 8);
    Test(a.Security, "Вход 1", i, i is >= 13 and < 16);
    foreach (var missing in new[] { null, "", "\t ", "OPENLONG", "open", "Вход1", "unknown" })
        Test(a.Security, missing, i, false);
}
var b = new Book(2);
Test(b.Security, "openLong", 1, false);
b.Add("openLong", 1, null);
Test(b.Security, "openLong", 1, true);
b.Trades[0].Exit = 1;
Test(b.Security, "openLong", 1, false);
Test(a.Security, "openLong", 1, true);
Require(a.FallbackCalls == 0 && b.FallbackCalls == 0, "no historical fallback");

var live = new Book(15) { Realtime = true, MissPrimary = true, Simulate = true };
live.Add("A", 4, 9);
Test(live.Security, "A", 6, false);
Require(live.FallbackCalls == 0, "simulated ordering");
live.Simulate = false;
Test(live.Security, "A", 2, false);
Test(live.Security, "A", 6, true);
Test(live.Security, "A", 9, false);
Test(live.Security, "B", 6, false);
Require(live.FallbackCalls == 8, "one fallback per miss and type");
live.MissPrimary = false;
Test(live.Security, "A", 5, true);
Require(live.FallbackCalls == 8, "primary lookup wins");

var replay = new Book(0);
for (int bar = 0; bar < 2000; bar++)
{
    replay.Count++;
    if (bar % 8 == 1) replay.Add("openLong", bar, null);
    if (bar % 8 == 5) replay.Add("secondBuy", bar, null);
    if (bar > 0 && bar % 4 == 0) replay.Trades[^1].Exit = bar;
    Test(replay.Security, "openLong", bar, bar % 8 is 1 or 2 or 3);
    Test(replay.Security, "secondBuy", bar, bar % 8 is 5 or 6 or 7);
}
for (int bar = 0; bar < replay.Count; bar++)
{
    Test(replay.Security, "openLong", bar, bar % 8 is 1 or 2 or 3);
    Test(replay.Security, "secondBuy", bar, bar % 8 is 5 or 6 or 7);
}
Console.WriteLine($"{checks} checks passed, two serialized types, historical and simulated real-time lookups.");

// Includes the interface proxy and the sample position search. Excludes fixture creation.
const int size = 10_000, runs = 11, tail = 128;
main.EntryBlockName = "openLong";
var full = new Book(size);
for (int k = 0; k < size; k += 100)
    full.Add("openLong", k + 1, k + 20);
var allTimes = new double[runs];
var newTimes = new double[runs];
var allAlloc = new long[runs];
var newAlloc = new long[runs];
for (int j = -3; j < runs; j++)
{
    var startBytes = GC.GetAllocatedBytesForCurrentThread();
    var start = Stopwatch.GetTimestamp();
    int hits = 0;
    for (int k = 0; k < size; k++) if (main.Execute(full.Security, k)) hits++;
    var elapsed = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
    var allocated = GC.GetAllocatedBytesForCurrentThread() - startBytes;
    if (hits != 1900) throw new InvalidOperationException();
    var more = new Book(size);
    more.Trades.AddRange(full.Trades);
    long ticks = 0, bytes = 0;
    for (int i = 0; i < tail; i++)
    {
        int bar = more.Count++;
        if (i % 4 == 0) more.Add("openLong", bar, null);
        if (i % 4 == 2) more.Trades[^1].Exit = bar;
        long before = GC.GetAllocatedBytesForCurrentThread();
        long stamp = Stopwatch.GetTimestamp();
        bool v = main.Execute(more.Security, bar);
        ticks += Stopwatch.GetTimestamp() - stamp;
        bytes += GC.GetAllocatedBytesForCurrentThread() - before;
        if (v != (i % 4 < 2)) throw new InvalidOperationException();
    }
    if (j < 0) continue;
    allTimes[j] = elapsed;
    allAlloc[j] = allocated;
    newTimes[j] = ticks * 1e6 / Stopwatch.Frequency / tail;
    newAlloc[j] = bytes / tail;
}
Array.Sort(allTimes); Array.Sort(newTimes);
Array.Sort(allAlloc); Array.Sort(newAlloc);
Console.WriteLine(FormattableString.Invariant($"10000 bars, 100 positions: {allTimes[runs/2]:F3} ms, {allAlloc[runs/2]} B allocated; median of {runs} runs"));
Console.WriteLine(FormattableString.Invariant($"128 appended bars: {newTimes[runs/2]:F3} us, {newAlloc[runs/2]} B allocated per new bar; median of {runs} batches"));

sealed class Trade(string signal, int entry, int? exit)
{
    public readonly string Name = signal;
    public readonly int Entry = entry;
    public int? Exit = exit;
    public bool Active(int bar) => Entry <= bar && (!Exit.HasValue || Exit.Value > bar);
    public IPosition Position { get; set; } = null!;
}

sealed class Book
{
    public int Count, FallbackCalls;
    public bool Realtime, MissPrimary, Simulate;
    public readonly List<Trade> Trades = [];
    public ISecurity Security { get; }
    public Book(int size)
    {
        Count = size;
        var positions = Stub.Create<IPositionsList>((method, args) =>
        {
            if (method == "get_BarsCount") return Count;
            string signal = (string)args![0]!;
            int bar = (int)args[1]!;
            if (method == "GetLastActiveForSignal")
            {
                if (MissPrimary) return null;
                for (int j = Trades.Count - 1; j >= 0; j--)
                    if (Trades[j].Name == signal && Trades[j].Active(bar)) return Trades[j].Position;
                return null;
            }
            if (method != "GetLastForSignal" || bar != Count) throw new InvalidOperationException(method);
            FallbackCalls++;
            return Trades.LastOrDefault(t => t.Name == signal && t.Entry < bar)?.Position;
        });
        Security = Stub.Create<ISecurity>((method, _) => method switch
        {
            "get_Positions" => positions,
            "get_IsRealtime" => Realtime,
            "get_SimulatePositionOrdering" => Simulate,
            _ => throw new InvalidOperationException(method)
        });
    }

    public void Add(string name, int entry, int? exit)
    {
        var t = new Trade(name, entry, exit);
        t.Position = Stub.Create<IPosition>((method, args) => method == "IsActiveForBar"
            ? t.Active((int)args![0]!) : throw new InvalidOperationException(method));
        Trades.Add(t);
    }
}

public class Stub : DispatchProxy
{
    private Func<string, object?[]?, object?> _call = null!;
    protected override object? Invoke(MethodInfo? m, object?[]? args) => _call(m!.Name, args);
    public static T Create<T>(Func<string, object?[]?, object?> f) where T : class
    {
        var obj = DispatchProxy.Create<T, Stub>();
        ((Stub)(object)obj)._call = f;
        return obj;
    }
}
