using System.Reflection;
using System.Text.Json;
using TSLab.Script.Handlers;
using TSLabIndicators;

int checks = 0;
void Check(bool ok, string where)
{
    if (!ok) throw new Exception(where);
    checks++;
}

var block = new AMkAUp();
Check(block.PeriodAMA == 9 && block.NFast == 2 && block.NSlow == 30 && block.Pow == 2 && block.dK == 1, "defaults");
Check(typeof(AMkAUp).GetProperties().Where(p => p.IsDefined(typeof(HandlerParameter)))
    .Select(p => p.Name).Order(StringComparer.Ordinal).SequenceEqual(["NFast", "NSlow", "PeriodAMA", "Pow", "dK"]), "five effective inputs");
Check(block.Execute(Array.Empty<double>()).Count == 0, "empty");

double[] path = Enumerable.Range(0, 256).Select(i => 60 + i * .07 + 8 * Math.Sin(i * .15)).ToArray();
var fixedGain = new AMkAUp { PeriodAMA=2, NFast=5, NSlow=5, Pow=1 };
Check(fixedGain.Execute([30,30,30,30,45,35,35.3])[6] == 0, "zero slot replaced before oldest");
Check(fixedGain.Execute([15,15,15,15,-30,-33]).SequenceEqual([0d,0,0,0,0,0]), "zero and negative averages");
Check(fixedGain.Execute([-30,-30,-30,-30,-15,-10,-20,-80,-70])
    .SequenceEqual([0d,0,0,0,-25,-20,0,0,0]), "negative average increases");
Check(fixedGain.Execute([30,30,30,30,15,10,20,80,70])
    .SequenceEqual([0d,0,0,0,0,0,0,40,50]), "positive average declines and rises");
Check(fixedGain.Execute([-15,-15,-15,-15,30,33])[4] == 0, "rise to zero");
// The last two changes are +1 and -1. Their threshold equals one.
var edge = new AMkAUp { PeriodAMA=2, NFast=5, NSlow=5, Pow=1, dK=2/Math.Sqrt(2) };
Check(edge.Execute([6,6,6,6,9,4])[^1] == 0, "strict boundary");
Check(edge.Execute([6,6,6,6,3,8])[^1] == 0, "strict rising boundary");
edge.dK = Math.BitDecrement(edge.dK);
Check(edge.Execute([6,6,6,6,9,4])[^1] == 0, "ignore decline past threshold");
Check(edge.Execute([6,6,6,6,3,8])[^1] == 6, "just below rising boundary");
foreach (int p in new[] {2,9,20})
{
    var a = new AMkA { PeriodAMA=p }.Execute(path);
    var original = path.ToArray();
    foreach (double factor in new[] { 1, 1.5, 3, 5 })
    {
        var h = new AMkAUp { PeriodAMA=p, dK=factor };
        var y = h.Execute(path);
        var down = new AMkADown { PeriodAMA=p, dK=factor }.Execute(path);
        var signed = new AMkASignal { PeriodAMA=p, dK=factor }.Execute(path);
        Check(signed.SequenceEqual(y.Zip(down, (rise, fall) => rise - fall)), "positive prices, signed signal");
        Check(!y.Where((v,i) => v != 0 && down[i] != 0).Any(), "mutually exclusive");
        Check(path.SequenceEqual(original), "source unchanged");
        Check(y.Take(p+2).All(v=>v==0), "warmup");
        var window = new List<double>();
        for (int i=p+2; i<path.Length; i++)
        {
            double delta = a[i] - a[i-1];
            if (window.Count == p) window.RemoveAt(0);
            window.Add(delta);
            var values = window.Concat(Enumerable.Repeat(0d, p-window.Count)).ToArray();
            double mean = values.Average();
            double threshold = factor * Math.Sqrt(values.Sum(v => (v-mean)*(v-mean))) / p;
            Check(y[i] == (delta > threshold ? a[i] : 0), "independent threshold");
        }
        for (int n=1; n<=path.Length; n++)
        {
            Check(h.Execute(path[..n]).SequenceEqual(y.Take(n)), "unchanged prefix");
            var changed = path[..n];
            changed[^1] -= 40;
            Check(h.Execute(changed).Take(n-1).SequenceEqual(y.Take(n-1)), "changed current");
        }
        Check(h.Execute(Enumerable.Repeat(-8.5, 400).ToArray()).All(v=>v==0), "flat");
    }
}
foreach (var invalid in new AMkAUp[] { new() { PeriodAMA=1 }, new() { PeriodAMA=21 }, new() { NFast=double.NaN },
    new() { NSlow=double.PositiveInfinity }, new() { Pow=.5 }, new() { Pow=5.1 }, new() { dK=.5 }, new() { dK=5.5 }, new() { dK=double.NaN } })
{
    try { invalid.Execute(path); Check(false, "invalid setting accepted"); }
    catch (ArgumentOutOfRangeException) { checks++; }
}
if (args.Length != 0)
{
    var samples = JsonSerializer.Deserialize<Sample[]>(File.ReadAllText(args[0]),
        new JsonSerializerOptions { PropertyNameCaseInsensitive = true })!;
    int shortRows = 0, points = 0;
    foreach (var s in samples)
    {
        var h = new AMkAUp { PeriodAMA=s.Period, NFast=s.Fast, NSlow=s.Slow, Pow=s.Pow, dK=s.Factor };
        var y = h.Execute(s.X);
        if (s.Y == null)
        {
            Check(s.Error == "ArgumentOutOfRangeException" && s.X.Length > 0 && s.X.Length < s.Period + 2, s.Key);
            Check(y.All(v=>v==0), "truncated warmup");
            shortRows++;
            continue;
        }
        Check(y.SequenceEqual(s.Y), s.Key);
        points += y.Count;
    }
    Console.WriteLine($"{samples.Length} original cases, {points} exact values, {shortRows} short histories repaired");
}
Console.WriteLine($"PASS: {checks} checks");

record Sample(string Key, int Period, double Fast, double Slow, double Pow, double Factor, double[] X, double[]? Y, string? Error);
