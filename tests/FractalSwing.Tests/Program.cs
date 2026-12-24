using System.Diagnostics;
using System.Globalization;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;
using TSLabIndicators;

const double Gap = double.NaN;
int checks = 0;
var mark = new FractalSwing();
var shelf = new FractalSwingShelf();
if (mark.LeftBars != 2 || mark.RightBars != 2 || mark.SwingMode != "Auto" ||
    shelf.LeftBars != 2 || shelf.RightBars != 2 || shelf.SwingMode != "Auto")
    throw new Exception("Incorrect defaults");

var resources = new System.Resources.ResourceManager("TSLabIndicators.Properties.Resources", typeof(FractalSwing).Assembly);
foreach (var type in new[] { typeof(FractalSwing), typeof(FractalSwingShelf) })
{
    if (type.FullName != "TSLabIndicators." + type.Name || type.Assembly.GetName().Name != "TSLabIndicators")
        throw new Exception($"Unexpected script identity for {type.Name}");
    // A translated caption must not change the type saved in a .tscript.
    var expected = type == typeof(FractalSwing)
        ? (Ru: "Фрактал", En: "FractalSwing. Swing points")
        : (Ru: "Фрактал с подтверждением", En: "FractalSwingShelf. Confirmed level");
    var diagramName = type.CustomAttributes.Single(a => a.AttributeType.Name == "LocalizedHandlerNameAttribute");
    var actualName = type.GetCustomAttributes(diagramName.AttributeType, false).Single();
    if (!Equals(diagramName.ConstructorArguments[0].Value, type.Name) ||
        !Equals(diagramName.ConstructorArguments[1].Value, expected.Ru) ||
        !Equals(diagramName.AttributeType.GetProperty("Name")?.GetValue(actualName),
            TSLab.Utils.RM.CurrentCulture.TwoLetterISOLanguageName == "ru" ? expected.Ru : type.Name))
        throw new Exception($"Unexpected diagram caption for {type.Name}");
    foreach (var (language, locale, caption) in new[] { ("ru", Constants.Ru, expected.Ru), ("en", Constants.En, expected.En) })
    {
        var helper = type.CustomAttributes.Single(a => a.AttributeType == typeof(HelperNameAttribute) &&
            a.NamedArguments.Any(p => p.MemberName == nameof(HelperNameAttribute.Language) &&
                Equals(p.TypedValue.Value, locale)));
        if (!Equals(helper.ConstructorArguments[0].Value, caption) ||
            resources.GetString($"{type.Name}.Name.{language}", CultureInfo.InvariantCulture) != caption)
            throw new Exception($"Unexpected {language} caption for {type.Name}");
    }
    var keys = new List<string> { "Name", "Description", "Formula", "Meaning", "Plot" };
    foreach (string param in new[] { "LeftBars", "RightBars", "SwingMode" })
        keys.AddRange(new[] { param + ".Name", param + ".Description", param + ".Effect" });
    foreach (string key in keys)
    {
        string Read(string suffix) => resources.GetString(type.Name + "." + key + suffix, CultureInfo.InvariantCulture) ?? "";
        if (string.IsNullOrWhiteSpace(Read("")) || Read("") != Read(".en") || string.IsNullOrWhiteSpace(Read(".ru")))
            throw new Exception($"Invalid resources for {type.Name}.{key}");
    }
}
Console.WriteLine("Handler identities and bilingual resources OK");

void SelectMode(int l, int r, string mode)
{
    mark.LeftBars = shelf.LeftBars = l;
    mark.RightBars = shelf.RightBars = r;
    mark.SwingMode = shelf.SwingMode = mode;
}

void Equal(IList<double> got, IList<double> expected, string context)
{
    if (got.Count != expected.Count) throw new Exception(context + " length");
    for (int j = 0; j < got.Count; j++)
        if (!got[j].Equals(expected[j]))
            throw new Exception($"{context} [{j}] expected {expected[j]}, got {got[j]}");
    checks++;
}

// Independent oracle: find the last occurrence of the window maximum/minimum.
// No pairwise left/right comparisons from the implementation are reused.
void Check(double[] x, int l, int r, string mode)
{
    SelectMode(l, r, mode);
    l = Math.Clamp(l, 1, 50);
    r = Math.Clamp(r, 1, 50);
    var points = Enumerable.Repeat(Gap, x.Length).ToArray();
    var levels = new double[x.Length];
    double held = Gap;
    for (int k = 0; k < x.Length; k++)
    {
        if (k >= l + r)
        {
            var w = x[(k - l - r)..(k + 1)];
            if (w.All(double.IsFinite) &&
                ((mode != "Low" && Array.LastIndexOf(w, w.Max()) == l) ||
                 (mode != "High" && Array.LastIndexOf(w, w.Min()) == l)))
                held = points[k - r] = w[l];
        }
        levels[k] = held;
    }
    Equal(mark.Execute(x), points, $"mark {mode} {l}/{r}");
    Equal(shelf.Execute(x), levels, $"shelf {mode} {l}/{r}");
}

SelectMode(2, 2, " hIgH ");
double[] sample = [1, 2, 5, 4, 3];
Equal(mark.Execute(sample[..4]), [Gap, Gap, Gap, Gap], "early mark");
Equal(shelf.Execute(sample[..4]), [Gap, Gap, Gap, Gap], "early level");
Equal(mark.Execute(sample), [Gap, Gap, 5, Gap, Gap], "delayed mark");
Equal(shelf.Execute(sample), [Gap, Gap, Gap, Gap, 5], "confirmation");
Equal(mark.Execute([1, 5, 5, 4, 3]), [Gap, Gap, 5, Gap, Gap], "left tie on bar 3");
Equal(shelf.Execute([1, 5, 5, 4, 3]), [Gap, Gap, Gap, Gap, 5], "left tie confirmed on bar 5");
sample[4] = 5; // a changing last bar can invalidate a provisional high
Equal(mark.Execute(sample), [Gap, Gap, Gap, Gap, Gap], "open bar");
SelectMode(1, 1, "High");
Equal(mark.Execute([1, 5, 5, 4]), [Gap, Gap, 5, Gap], "plateau");
Equal(mark.Execute([1, 5, Gap]), [Gap, Gap, Gap], "NaN neighbor");
Equal(shelf.Execute([1, 5, 3, 7, Gap]), [Gap, Gap, 5, 5, 5], "hold through gap");
Equal(shelf.Execute([1, 5, 3, 7, 6]), [Gap, Gap, 5, 5, 7], "corrected bar");
SelectMode(1, 1, "low");
Equal(mark.Execute([4, 2, 2, 4]), [Gap, Gap, 2, Gap], "equal lows");
foreach (string mode in new[] { "Auto", "Low", "High" })
{
    foreach (var (l, r) in new[] { (1, 1), (2, 2), (3, 1), (1, 7), (50, 50), (0, int.MaxValue) })
    {
        foreach (var x in new double[][] { [], [1], [1, 1], [1, 2, 3, 4],
            new double[128], [1, 2, double.PositiveInfinity, 4, double.NegativeInfinity, 5, 1],
            Enumerable.Range(0, 101).Select(j => j == 50 ? 1e99 : -1.0).ToArray() })
            Check(x, l, r, mode);
        var rnd = new Random(2345);
        var stream = Enumerable.Range(0, 156).Select(_ => (double)rnd.Next(-8, 9)).ToArray();
        stream[24] = Gap;
        for (int n = 1; n <= stream.Length; n++)
        {
            var cut = stream[..n];
            Check(cut, l, r, mode);
            Equal(shelf.Execute(stream).Take(n).ToArray(), shelf.Execute(cut), "causality");
        }
    }
}
Check([0, 3, 1, 4, 2], 1, 1, "unknown");
Check([0, 3, 1, 4, 2], 1, 1, "");
// Reuse the same instances across different source series and parameters.
foreach (string file in args)
{
    var values = File.ReadLines(file).Select(v => double.Parse(v, CultureInfo.InvariantCulture)).ToArray();
    foreach (var mode in new[] { "Auto", "High", "Low" })
        foreach (var (l, r) in new[] { (2, 2), (7, 3), (50, 50) })
            Check(values, l, r, mode);
    Console.WriteLine($"Reference OK: {Path.GetFileName(file)}, {values.Length} values");
}
Console.WriteLine($"Passed {checks} sequence comparisons.");

void Measure(string label, Func<IList<double>, IList<double>> run, double[] x)
{
    for (int i = 0; i < 15; i++) GC.KeepAlive(run(x));
    var times = new double[51];
    long start = GC.GetAllocatedBytesForCurrentThread();
    for (int j = 0; j < times.Length; j++)
    {
        long t = Stopwatch.GetTimestamp();
        GC.KeepAlive(run(x));
        times[j] = Stopwatch.GetElapsedTime(t).TotalMilliseconds;
    }
    long bytes = (GC.GetAllocatedBytesForCurrentThread() - start) / times.Length;
    Array.Sort(times);
    Console.WriteLine($"{label} n={x.Length} median={times[times.Length / 2]:F4} ms, {bytes} B/call");
}
var random = new Random(123);
var history = new double[100_001];
for (int j = 1; j < history.Length; j++)
    history[j] = history[j - 1] + random.Next(-8, 9);
SelectMode(2, 2, "High");
// IStreamHandler is called with the complete series also when one bar is appended.
foreach (var x in new[] { history[..^1], history })
{
    Measure("FractalSwing", mark.Execute, x);
    Measure("FractalSwingShelf", shelf.Execute, x);
}
