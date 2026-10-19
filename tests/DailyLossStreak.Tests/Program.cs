using System.Globalization;
using System.Reflection;
using System.Resources;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLabIndicators;

var checks = new List<(string Name, Action Run)>();
int assertions = 0;

void Equal(double expected, double actual, string message)
{
    assertions++;
    if (actual != expected)
        throw new InvalidOperationException($"{message}: expected {expected}, got {actual}.");
}

DateTime[] Times(params string[] values) =>
    values.Select(value => DateTime.Parse(value, CultureInfo.InvariantCulture)).ToArray();

Timeline Day() => new(Times(
    "2026-10-19T09:00", "2026-10-19T10:00", "2026-10-19T11:00", "2026-10-19T12:00"));

Timeline Midnight() => new(Times(
    "2026-10-18T23:58", "2026-10-18T23:59", "2026-10-19T00:00", "2026-10-19T00:01"));

void Sequence(string name, Timeline timeline, double[] expected, bool compareWithBuiltIn = false)
{
    checks.Add((name, () =>
    {
        var daily = new DailyLossStreak();
        var original = new DrowdownCount();
        for (var bar = 0; bar < expected.Length; bar++)
        {
            var actual = daily.Execute(timeline.Security, bar);
            Equal(expected[bar], actual, $"{name}, bar {bar}");
            if (compareWithBuiltIn)
                Equal(original.Execute(timeline.Security, bar), actual, $"{name}, built-in parity at {bar}");
        }
    }));
}

Sequence("No trades", Midnight(), [0, 0, 0, 0]);
Sequence("Consecutive losses in one day", Day().Close(0, -10).Close(1, -20).Close(3, -5),
    [1, 2, 2, 3], true);
Sequence("Profitable close resets the streak", Day().Close(0, -10).Close(1, -20).Close(2, 5).Close(3, -1),
    [1, 2, 0, 1], true);
Sequence("Break-even positions extend the streak", Day().Close(0, -10).Close(1, 0).Close(2, -1).Close(3, 0),
    [1, 2, 3, 4], true);
Sequence("First break-even position counts", Day().Close(0, 0), [1, 1, 1, 1], true);
Sequence("Only profitable positions", Day().Close(0, 10).Close(2, 20), [0, 0, 0, 0], true);
Sequence("Midnight resets without a new close", Midnight().Close(0, -10).Close(1, -20),
    [1, 2, 0, 0]);
Sequence("New-day loss starts from one", Midnight().Close(0, -10).Close(1, -20).Close(3, -1),
    [1, 2, 0, 1]);
Sequence("A close exactly at midnight belongs to the new day",
    Midnight().Close(0, -10).Close(1, -20).Close(2, -1), [1, 2, 1, 1]);
Sequence("Overnight position counts on its closing day", Midnight().Close(2, -5, entryBar: 0),
    [0, 0, 1, 1]);
Sequence("Open position is ignored", Midnight().Open(0), [0, 0, 0, 0]);
Sequence("Missing midnight bar", new Timeline(Times("2026-10-18T23:55", "2026-10-19T09:00")).Close(0, -5),
    [1, 0]);
Sequence("Weekend and month boundary",
    new Timeline(Times("2026-10-30T23:55", "2026-11-02T09:00")).Close(0, -5), [1, 0]);
Sequence("Year boundary",
    new Timeline(Times("2026-12-31T23:59", "2027-01-01T00:00")).Close(0, -5), [1, 0]);
Sequence("Closing order takes precedence over position insertion order",
    Day().Close(3, -5).Close(1, 10).Close(0, -2), [1, 0, 0, 1], true);
Sequence("Simultaneous closes preserve built-in ordering",
    Day().Close(0, -10).Close(0, 10).Close(1, -2).Close(1, 0), [1, 3, 3, 3], true);
Sequence("Net Profit result determines loss", Day().Close(0, -0.01), [1, 1, 1, 1], true);
Sequence("NaN profit stops the streak like the original",
    Day().Close(0, -1).Close(1, double.NaN).Close(2, -5), [1, 0, 1, 1], true);

checks.Add(("Bar timestamps are used without UTC conversion", () =>
{
    var times = Times("2026-10-18T23:59", "2026-10-19T00:00")
        .Select(date => DateTime.SpecifyKind(date, DateTimeKind.Utc)).ToArray();
    var timeline = new Timeline(times).Close(0, -5);
    var daily = new DailyLossStreak();
    Equal(1, daily.Execute(timeline.Security, 0), "UTC-labelled chart day before midnight");
    Equal(0, daily.Execute(timeline.Security, 1), "UTC-labelled chart day after midnight");
}));

checks.Add(("Historical recalculation does not leak future or prior-day results", () =>
{
    var timeline = Midnight().Close(0, -5).Close(1, -6).Close(3, -7);
    var daily = new DailyLossStreak();
    foreach (var (bar, expected) in new (int, double)[] { (3, 1), (0, 1), (2, 0), (1, 2), (3, 1) })
        Equal(expected, daily.Execute(timeline.Security, bar), $"Out-of-order bar {bar}");
}));

checks.Add(("Repeated calculation and new closes on the same bar", () =>
{
    var timeline = Day().Close(0, -5);
    var daily = new DailyLossStreak();
    Equal(1, daily.Execute(timeline.Security, 0), "First calculation");
    Equal(1, daily.Execute(timeline.Security, 0), "Repeated calculation");
    timeline.Close(0, -6);
    Equal(2, daily.Execute(timeline.Security, 0), "New close on the same bar");
    timeline.Close(1, 10);
    Equal(0, daily.Execute(timeline.Security, 1), "New profitable close");
}));

checks.Add(("Empty history and invalid bar indices", () =>
{
    var daily = new DailyLossStreak();
    Equal(0, daily.Execute(new Timeline([]).Security, 0), "Empty history");
    Equal(0, daily.Execute(Day().Security, -1), "Negative bar index");
    Equal(0, daily.Execute(Day().Security, 4), "Index outside history");
}));

checks.Add(("Exported handler contract and bilingual resources", () =>
{
    var type = typeof(DailyLossStreak);
    if (!typeof(IBar2ValueDoubleHandler).IsAssignableFrom(type))
        throw new InvalidOperationException("Expected a per-bar SECURITY-to-DOUBLE handler.");
    Equal(1, type.GetCustomAttribute<InputsCountAttribute>()!.Value, "Input count");
    if (type.GetCustomAttribute<OutputTypeAttribute>()!.Value != TemplateTypes.DOUBLE)
        throw new InvalidOperationException("Expected DOUBLE output.");

    var resources = new ResourceManager("TSLabIndicators.Properties.Resources", type.Assembly);
    foreach (var suffix in new[] { "", ".en", ".ru" })
    foreach (var key in new[] { "Name", "Description", "Formula", "Meaning", "Plot" })
    {
        if (string.IsNullOrWhiteSpace(resources.GetString("DailyLossStreak." + key + suffix,
            CultureInfo.InvariantCulture)))
            throw new InvalidOperationException("Missing resource: " + key + suffix);
        assertions++;
    }
}));

var failures = 0;
foreach (var (name, run) in checks)
{
    try
    {
        run();
        Console.WriteLine("PASS " + name);
    }
    catch (Exception error)
    {
        failures++;
        Console.Error.WriteLine($"FAIL {name}: {error.Message}");
    }
}
Console.WriteLine($"{checks.Count - failures}/{checks.Count} checks passed; {assertions} assertions.");
return failures == 0 ? 0 : 1;

// The calculation runs against the installed TSLab interfaces and the actual
// ClosedPositionCache/DrowdownCount implementations. Only market/position data is faked.
public class InterfaceStub : DispatchProxy
{
    public Func<MethodInfo, object?[]?, object?> Call { get; set; } = null!;

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
        Call(targetMethod!, args);

    public static T Create<T>(Func<MethodInfo, object?[]?, object?> call) where T : class
    {
        var proxy = DispatchProxy.Create<T, InterfaceStub>();
        ((InterfaceStub)(object)proxy).Call = call;
        return proxy;
    }
}

public sealed class Timeline
{
    private readonly List<(int? Exit, IPosition Position)> _positions = [];
    private readonly IReadOnlyList<IDataBar> _bars;

    public ISecurity Security { get; }

    public Timeline(DateTime[] timestamps)
    {
        _bars = timestamps.Select(date => (IDataBar)new DataBar(date, 1, 1, 1, 1, 1, 0)).ToArray();
        var positions = InterfaceStub.Create<IPositionsList>((method, args) => method.Name switch
        {
            "GetClosedForBar" => ClosedAt((int)args![0]!).Select(item => item.Position),
            "GetLastPositionClosed" => ClosedAt((int)args![0]!)
                .OrderBy(item => item.Exit).LastOrDefault().Position,
            _ => throw new NotSupportedException("Unexpected positions API: " + method.Name)
        });
        Security = InterfaceStub.Create<ISecurity>((method, _) => method.Name switch
        {
            "get_Bars" => _bars,
            "get_Positions" => positions,
            _ => throw new NotSupportedException("Unexpected security API: " + method.Name)
        });
    }

    private IEnumerable<(int? Exit, IPosition Position)> ClosedAt(int bar) =>
        _positions.Where(item => item.Exit.HasValue && item.Exit.Value <= bar);

    public Timeline Close(int exitBar, double profit, int entryBar = 0)
    {
        var position = InterfaceStub.Create<IPosition>((method, _) => method.Name switch
        {
            "get_EntryBarNum" => entryBar,
            "get_ExitBarNum" => exitBar,
            "get_EntryBar" => _bars[entryBar],
            "get_ExitBar" => _bars[exitBar],
            "Profit" => profit,
            _ => throw new NotSupportedException("Unexpected position API: " + method.Name)
        });
        _positions.Add((exitBar, position));
        return this;
    }

    public Timeline Open(int entryBar)
    {
        var position = InterfaceStub.Create<IPosition>((method, _) => method.Name switch
        {
            "get_EntryBarNum" => entryBar,
            "get_EntryBar" => _bars[entryBar],
            _ => throw new InvalidOperationException("An open position must not be inspected: " + method.Name)
        });
        _positions.Add((null, position));
        return this;
    }
}
