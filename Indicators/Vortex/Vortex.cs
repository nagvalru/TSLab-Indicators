using System.Globalization;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Vortex Indicator", "Индикатор Vortex")]
[HelperName("Vortex Indicator", Language = Constants.En)]
[HelperName("Индикатор Vortex", Language = Constants.Ru)]
[BlockDescription(nameof(Vortex))]
[BlockHelperDescription(nameof(Vortex), Constants.Ru)]
[BlockHelperDescription(nameof(Vortex), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class Vortex : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(Vortex) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(Vortex) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(Vortex) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "14", Min = "3", Max = "60", Step = "1", EditorMin = "3", EditorMax = "60", Name = "Period", NotOptimized = false)]
    public int Period { get; set; } = 14;

    [HelperName("Close smoothing", Constants.En)]
    [HelperName("Сглаживание закрытия", Constants.Ru)]
    [BlockDescription(nameof(Vortex) + "." + nameof(preSmooth))]
    [BlockHelperDescription(nameof(Vortex) + "." + nameof(preSmooth), Constants.Ru)]
    [BlockHelperDescription(nameof(Vortex) + "." + nameof(preSmooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "20", Step = "1", EditorMin = "0", EditorMax = "20", Name = "preSmooth", NotOptimized = false)]
    public int preSmooth { get; set; } = 0;

    [HelperName("Line smoothing", Constants.En)]
    [HelperName("Сглаживание линий", Constants.Ru)]
    [BlockDescription(nameof(Vortex) + "." + nameof(postSmooth))]
    [BlockHelperDescription(nameof(Vortex) + "." + nameof(postSmooth), Constants.Ru)]
    [BlockHelperDescription(nameof(Vortex) + "." + nameof(postSmooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "20", Step = "1", EditorMin = "0", EditorMax = "20", Name = "postSmooth", NotOptimized = false)]
    public int postSmooth { get; set; } = 0;

    [HelperName("Output", Constants.En)]
    [HelperName("Выход", Constants.Ru)]
    [BlockDescription(nameof(Vortex) + "." + nameof(Output))]
    [BlockHelperDescription(nameof(Vortex) + "." + nameof(Output), Constants.Ru)]
    [BlockHelperDescription(nameof(Vortex) + "." + nameof(Output), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "2", Step = "1", EditorMin = "0", EditorMax = "2", Name = "Output", NotOptimized = true)]
    public int Output { get; set; } = 0;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Period, prior = preSmooth, after = postSmooth, output = Output;
        if (n is < 3 or > 60) throw new ArgumentOutOfRangeException(nameof(Period));
        if (prior is < 0 or > 20) throw new ArgumentOutOfRangeException(nameof(preSmooth));
        if (after is < 0 or > 20) throw new ArgumentOutOfRangeException(nameof(postSmooth));
        if (output is < 0 or > 2) throw new ArgumentOutOfRangeException(nameof(Output));

        var bars = source.Bars;
        int count = bars.Count;
        var result = new double[count];
        Array.Fill(result, double.NaN);
        if (count <= n) return result;

        // Only a smoothed direction needs both complete lines at once.
        double[]? second = output == 2 && after > 0 ? new double[count] : null;
        double[]? closes = prior > 0 ? new double[count] : null;
        Span<Pair> window = stackalloc Pair[2 * n];
        int start = 0;
        while (start < count)
        {
            int end = start;
            while (end < count)
            {
                var bar = bars[end];
                if (!double.IsFinite(bar.High) || !double.IsFinite(bar.Low) ||
                    !double.IsFinite(bar.Close) || bar.High < bar.Low) break;
                if (closes != null) closes[end] = bar.Close;
                ++end;
            }
            if (end - start > n)
            {
                if (closes != null) Smooth(closes.AsSpan(start, end - start), prior);
                int slot = 0;
                var prev = bars[start];
                for (int i = start + 1; i < end; ++i)
                {
                    var current = bars[i];
                    double h = current.High, l = current.Low;
                    double c = closes == null ? prev.Close : closes[i - 1];
                    // Distances are absolute, even across a gap between bar ranges.
                    window[slot] = window[slot + n] = new Pair(
                        Math.Abs(h - prev.Low), Math.Abs(l - prev.High),
                        Math.Max(h, c) - Math.Min(l, c), Math.Max(Math.Abs(h), Math.Abs(l)));
                    prev = current;
                    if (++slot == n) slot = 0;
                    if (i - start < n) continue;

                    // N pairs require N+1 bars. Sum the short window in time order
                    // so old rounding errors disappear as soon as the pair leaves.
                    double up = 0, down = 0, range = 0, scale = 0;
                    foreach (ref readonly var p in window.Slice(slot, n))
                    {
                        up += p.Up;
                        down += p.Down;
                        range += p.Range;
                        scale = Math.Max(scale, p.Scale);
                    }
                    var first = bars[i - n];
                    scale = Math.Max(scale, Math.Max(Math.Abs(first.High), Math.Abs(first.Low)));
                    // Only use the error bound to select an exact decimal recheck.
                    // It is not a threshold for classifying a move as neutral.
                    if (up != down && Math.Abs(up - down) <= 2e-14 * n * scale)
                        Resolve(source, i - n, i, ref up, ref down);
                    double plus = range > 0 ? up / range : 0;
                    double minus = range > 0 ? down / range : 0;
                    result[i] = output == 1 ? minus : output == 2 && after == 0
                        ? plus.CompareTo(minus) : plus;
                    if (second != null) second[i] = minus;
                }

                // JMA receives only valid samples. Discard its history at gaps.
                if (after > 0)
                {
                    int from = start + n;
                    Smooth(result.AsSpan(from, end - from), after);
                    if (second != null)
                    {
                        Smooth(second.AsSpan(from, end - from), after);
                        for (int i = from; i < end; ++i)
                            result[i] = result[i].CompareTo(second[i]);
                    }
                }
            }
            start = end + 1;
        }
        return result;
    }

    private readonly record struct Pair(double Up, double Down, double Range, double Scale);

    private static void Smooth(Span<double> data, int length)
    {
        if (data.Length > length + 60)
            PhaseSmoother.Apply(data, length, phase: 100, seedBars: 0);
    }

    private static void Resolve(ISecurity source, int first, int last, ref double up, ref double down)
    {
        var bars = source.Bars;
        decimal a = 0, b = 0;
        if (!Quote(bars[first].Low, out var low) || !Quote(bars[first].High, out var high)) return;
        for (int j = first + 1; j <= last; ++j)
        {
            if (!Quote(bars[j].High, out var h) || !Quote(bars[j].Low, out var l)) return;
            a += Math.Abs(h - low);
            b += Math.Abs(l - high);
            low = l;
            high = h;
        }
        up = (double)a;
        down = (double)b;
    }

    private static bool Quote(double price, out decimal value)
    {
        value = 0;
        if (Math.Abs(price) > 1e26) return false;
        value = (decimal)price;
        if ((double)value == price) return true;
        return decimal.TryParse(price.ToString("R", CultureInfo.InvariantCulture),
            NumberStyles.Float, CultureInfo.InvariantCulture, out value) && (double)value == price;
    }
}
