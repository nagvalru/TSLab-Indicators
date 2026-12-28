using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("DeMarker Oscillator", "Осциллятор Демарка (DeMarker)")]
[HelperName("DeMarker Oscillator", Language = Constants.En)]
[HelperName("Осциллятор Демарка (DeMarker)", Language = Constants.Ru)]
[BlockDescription(nameof(DeMarker))]
[BlockHelperDescription(nameof(DeMarker), Constants.Ru)]
[BlockHelperDescription(nameof(DeMarker), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class DeMarker : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(DeMarker) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(DeMarker) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(DeMarker) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "15", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20")]
    public int Period { get; set; } = 15;

    [HelperName("JMA smoothing", Constants.En)]
    [HelperName("Сглаживание JMA", Constants.Ru)]
    [BlockDescription(nameof(DeMarker) + "." + nameof(postSmooth))]
    [BlockHelperDescription(nameof(DeMarker) + "." + nameof(postSmooth), Constants.Ru)]
    [BlockHelperDescription(nameof(DeMarker) + "." + nameof(postSmooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "20", Step = "1", EditorMin = "0", EditorMax = "20")]
    public int postSmooth { get; set; } = 0;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Period, smooth = postSmooth;
        if (period is < 1 or > 20) throw new ArgumentOutOfRangeException(nameof(Period));
        if (smooth is < 0 or > 20) throw new ArgumentOutOfRangeException(nameof(postSmooth));

        var bars = source.Bars;
        if (bars.Count == 0) return Array.Empty<double>();
        var output = new double[bars.Count];
        Array.Fill(output, double.NaN);
        Span<double> rise = stackalloc double[period];
        Span<double> fall = stackalloc double[period];
        double high = 0, low = 0;
        int start = 0;
        for (int i = 0; i < output.Length; ++i)
        {
            var bar = bars[i];
            double h = bar.High, l = bar.Low;
            if (!double.IsFinite(h) || !double.IsFinite(l) || h < l)
            {
                Smooth(output, start + period, i, smooth);
                start = i + 1;
                continue;
            }

            // N comparisons require N+1 consecutive valid bars. Both extremes
            // may extend on the same bar, so these changes are independent.
            int age = i - start;
            if (age > 0)
            {
                int slot = (age - 1) % period;
                rise[slot] = Math.Max(0, h - high);
                fall[slot] = Math.Max(0, low - l);
            }
            high = h;
            low = l;
            if (age < period) continue;

            // Re-sum at most 20 pairs. A rolling sum can retain a small residue
            // after the last move leaves the window and turn 0/0 into a signal.
            double up = 0, down = 0;
            for (int j = 0; j < period; ++j)
            {
                up += rise[j];
                down += fall[j];
            }
            if (double.IsInfinity(up + down))
            {
                // Scale before subtracting opposite extremes near double.MaxValue.
                up = down = 0;
                for (int j = i - period + 1; j <= i; ++j)
                {
                    up += Math.Max(0, bars[j].High / 64 - bars[j - 1].High / 64);
                    down += Math.Max(0, bars[j - 1].Low / 64 - bars[j].Low / 64);
                }
            }
            output[i] = up + down == 0 ? 0.5 : up / (up + down);
        }
        Smooth(output, start + period, output.Length, smooth);
        return output;
    }

    private static void Smooth(double[] values, int first, int end, int length)
    {
        // Zero bypasses JMA exactly. Train only on complete ratios, with the
        // fixed phase of 100. Clipping the output would change the smoother.
        if (length > 0 && end - first > length + 60)
            PhaseSmoother.Apply(values.AsSpan(first, end - first), length, 100, seedBars: 0);
    }
}
