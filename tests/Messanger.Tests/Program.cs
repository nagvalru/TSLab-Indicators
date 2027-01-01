using System.Reflection;
using TSLab.Script.Handlers;
using TSLabIndicators;

int checks = 0, count = 0, bar = -1;
bool closed = false;
var messages = new List<(int Bar, string? Text)>();
void Check(bool ok)
{
    if (!ok) throw new Exception($"Check {checks + 1} failed on bar {bar} of {count}, closed: {closed}.");
    ++checks;
}

var context = DispatchProxy.Create<IContext, Stub>();
((Stub)(object)context).Read = (method, args) =>
{
    switch (method.Name)
    {
        case "get_BarsCount": return count;
        case "get_IsLastBarClosed": return closed;
        case "Log":
            Check(args is [_, MessageType.Info, false, null]);
            messages.Add((bar, (string?)args[0]));
            return null;
        default: throw new NotSupportedException(method.Name);
    }
};
var block = new Messanger { Context = context };
Check(block.Message == "message");
void Run(bool signal, bool writes)
{
    int before = messages.Count;
    Check(block.Execute(signal, bar) == signal);
    Check(messages.Count == before + (writes ? 1 : 0));
    if (writes)
        Check(messages[^1] == (bar, block.Message));
}

foreach (bool lastClosed in new[] { false, true })
{
    closed = lastClosed;
    for (count = 0; count <= 10; count++)
    {
        // Build the expected list from closed bars, independently of the index formula.
        var history = Enumerable.Range(0, count).ToList();
        if (!closed && history.Count != 0)
            history.RemoveAt(history.Count - 1);
        bar = -1;
        Run(true, false);
        bar = count;
        Run(true, false);
        for (int mask = 0; mask < (1 << count); mask++)
        {
            for (bar = 0; bar < count; ++bar)
            {
                bool signal = (mask & (1 << bar)) != 0;
                Run(signal, signal && history.Count > 0 && history[^1] == bar);
            }
        }
    }
}

count = 6;
bar = 4;
closed = false;
foreach (string text in new[] { "Цена > 100", "", "  ", "строка 1\r\nстрока 2", "A;\"B\" {0}", new string('Я', 2048) })
{
    block.Message = text;
    Run(true, true);
    Run(true, true);
    Run(false, false);
    Run(true, true);
}
closed = true;
Run(true, false);
bar = 5;
Run(true, true);
closed = false;
Run(true, false);
count++;
Run(true, true);
count = 1;
bar = 0;
Run(true, false);
closed = true;
Run(true, true);

block.Message = "Ready";
count = 100000;
int previous = messages.Count;
for (bar = 0; bar < count; bar++) Run(true, bar == count - 1);
Check(messages.Count == previous + 1);
count++;
Run(true, true);
Check(messages.Count == previous + 2);
bar--;
Run(true, false);
Console.WriteLine($"Messanger: {checks} checks passed, {messages.Count} local log calls intercepted.");

public class Stub : DispatchProxy
{
    public Func<MethodInfo, object?[], object?> Read { get; set; } = null!;
    protected override object? Invoke(MethodInfo? method, object?[]? args) => Read(method!, args ?? []);
}
