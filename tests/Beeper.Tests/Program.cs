using System.Reflection;
using System.Globalization;
using TSLab.Script.Handlers;
using TSLabIndicators;

int checks = 0, count = 0, bar = -1;
bool closed = false, accepted = true;
var sounds = new List<(int Bar, uint Kind)>();
void Check(bool ok)
{
    if (!ok) throw new Exception($"Check {checks + 1} failed on bar {bar} of {count}, closed: {closed}.");
    ++checks;
}
var context = DispatchProxy.Create<IContext, Stub>();
((Stub)(object)context).Read = method => method.Name switch
{
    "get_BarsCount" => count,
    "get_IsLastBarClosed" => closed,
    _ => throw new NotSupportedException(method.Name)
};
Func<uint, bool> play = kind =>
{
    sounds.Add((bar, kind));
    return accepted;
};
var ctor = typeof(Beeper).GetConstructor(BindingFlags.Instance | BindingFlags.NonPublic,
    null, [typeof(Func<uint, bool>)], null)!;
var block = (Beeper)ctor.Invoke([play]);
block.Context = context;
Check(new Beeper().SoundName == "beep" && block.SoundName == "beep");
void Run(bool signal, bool plays, uint kind)
{
    int before = sounds.Count;
    Check(block.Execute(signal, bar) == signal);
    Check(sounds.Count == before + (plays ? 1 : 0));
    if (plays) Check(sounds[^1] == (bar, kind));
}
count = 1; bar = 0; closed = true;
Run(true, true, 0);
var choices = new (string Name, uint Code)[] {
    ("beep", 0), ("asterisk", 64), ("exclamation", 48), ("hand", 16), ("question", 32)
};
var savedCulture = CultureInfo.CurrentCulture;
try
{
    CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");
    foreach (var (name, code) in choices)
    {
        block.SoundName = name.ToUpperInvariant();
        Check(block.SoundName == name);
        foreach (bool lastClosed in new[] { false, true })
        {
            closed = lastClosed;
            for (count = 0; count <= 10; count++)
            {
                var history = Enumerable.Range(0, count).ToList();
                if (history.Count > 0 && !closed) history.RemoveAt(history.Count - 1);
                int target = history.LastOrDefault(-1);
                for (int mask = 0; mask < (1 << count); mask++)
                {
                    for (bar = 0; bar < count; bar++)
                    {
                        bool value = (mask & (1 << bar)) != 0;
                        Run(value, value && bar == target, code);
                    }
                }
                bar = -1; Run(true, false, code);
                bar = count; Run(true, false, code);
            }
        }
        count = 5; bar = 3; closed = false;
        Run(true, true, code); Run(true, true, code);
        accepted = false; Run(true, true, code); accepted = true;
        closed = true; Run(true, false, code);
        bar++; Run(true, true, code);
        foreach (string? invalid in new[] { null, "", " ", "none", "beep ", "1", "test.wav" })
        {
            bool refused = false;
            try { block.SoundName = invalid!; }
            catch (ArgumentException) { refused = true; }
            Check(refused && block.SoundName == name);
            Run(true, true, code);
        }
    }
}
finally { CultureInfo.CurrentCulture = savedCulture; }
block.SoundName = "beep";
foreach (int n in new[] {100000, 100001})
{
    count = n;
    foreach (bool lastClosed in new[] { false, true })
    {
        closed = lastClosed;
        int target = closed ? count - 1 : count - 2;
        for (bar = 0; bar < n; bar++) Run(true, bar == target, 0);
    }
}
Console.WriteLine($"Beeper.Tests {checks} checks passed.");

public class Stub : DispatchProxy
{
    public Func<MethodInfo, object?> Read = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!);
}
