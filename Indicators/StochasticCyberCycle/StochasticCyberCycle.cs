using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Stochastic Cyber Cycle", "Стохастик киберцикла")]
[HelperName("Stochastic Cyber Cycle", Language = Constants.En)]
[HelperName("Стохастик киберцикла", Language = Constants.Ru)]
[BlockDescription(nameof(StochasticCyberCycle))]
[BlockHelperDescription(nameof(StochasticCyberCycle), Constants.Ru)]
[BlockHelperDescription(nameof(StochasticCyberCycle), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class StochasticCyberCycle : IStreamHandler
{
    [HelperName("Filter coefficient", Constants.En)]
    [HelperName("Коэффициент фильтра", Constants.Ru)]
    [BlockDescription(nameof(StochasticCyberCycle) + "." + nameof(Alpha))]
    [BlockHelperDescription(nameof(StochasticCyberCycle) + "." + nameof(Alpha), Constants.Ru)]
    [BlockHelperDescription(nameof(StochasticCyberCycle) + "." + nameof(Alpha), Constants.En)]
    [HandlerParameter(true, "0.07", Min = "0", Max = "1", Step = "0.01", EditorMin = "0", EditorMax = "1", Name = "Alpha")]
    public double Alpha { get; set; } = 0.07;

    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(StochasticCyberCycle) + "." + nameof(Length))]
    [BlockHelperDescription(nameof(StochasticCyberCycle) + "." + nameof(Length), Constants.Ru)]
    [BlockHelperDescription(nameof(StochasticCyberCycle) + "." + nameof(Length), Constants.En)]
    [HandlerParameter(true, "8", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20", Name = "Length")]
    public int Length { get; set; } = 8;

    [HelperName("Signal line", Constants.En)]
    [HelperName("Сигнальная линия", Constants.Ru)]
    [BlockDescription(nameof(StochasticCyberCycle) + "." + nameof(Trigger))]
    [BlockHelperDescription(nameof(StochasticCyberCycle) + "." + nameof(Trigger), Constants.Ru)]
    [BlockHelperDescription(nameof(StochasticCyberCycle) + "." + nameof(Trigger), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "Trigger")]
    public bool Trigger { get; set; } = false;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Length;
        if (n is < 1 or > 20) throw new ArgumentOutOfRangeException(nameof(Length));

        // The panel steps by 0.01. Keep intermediate values supplied in code.
        double a = Alpha;
        double tick = Math.Round(a * 100) / 100;
        if (Math.Abs(a - tick) <= 2e-15) a = tick;
        if (!double.IsFinite(a) || a < 0 || a > 1)
            throw new ArgumentOutOfRangeException(nameof(Alpha));

        double r = 1 - a, gain = 2 * (1 - a / 2) * (1 - a / 2);
        var output = new double[source.Count];
        Span<double> window = stackalloc double[n];
        double scale = 1;
        int valid = 0, slot = 0;
        double p1 = 0, p2 = 0, p3 = 0, p4 = 0, p5 = 0;
        double cycle = 0, residual = 0, z1 = 0, z2 = 0, z3 = 0, last = double.NaN;
        for (int i = 0; i < output.Length; i++)
        {
            double price = source[i];
            output[i] = double.NaN;
            if (!double.IsFinite(price))
            {
                scale = 1;
                valid = slot = 0;
                cycle = residual = z1 = z2 = z3 = 0;
                last = double.NaN;
                continue;
            }

            // A common binary scale leaves headroom even at alpha zero.
            // Scaling the cycle by 12 cancels both divisors (4 and 6) before ranking.
            if (scale == 1 && Math.Abs(price) > 1e270)
            {
                scale = 1.0 / (1L << 40);
                p1 *= scale; p2 *= scale; p3 *= scale; p4 *= scale; p5 *= scale;
                cycle *= scale; residual *= scale;
                for (int j = 0; j < Math.Min(n, valid - 2); j++) window[j] *= scale;
            }
            double p = price * scale;
            ++valid;
            if (valid >= 3)
            {
                if (valid <= 6)
                {
                    double seed = 3 * ((p - p1) - (p1 - p2));
                    residual = seed - r * cycle;
                    cycle = seed;
                }
                else
                {
                    // The second difference of the 1-2-2-1 mean is
                    // ((p - p2) - (p3 - p5)) / 6. Update C[i] - r*C[i-1]
                    // first to avoid subtracting two large feedback terms.
                    double change = (p - p2) - (p3 - p5);
                    residual = Math.FusedMultiplyAdd(r, residual, gain * change);
                    cycle = Math.FusedMultiplyAdd(r, cycle, residual);
                }

                window[slot] = cycle;
                if (++slot == n) slot = 0;
                if (valid >= n + 2)
                {
                    double lo = cycle, hi = cycle;
                    for (int j = 0; j < n; j++)
                    {
                        lo = double.MinNative(lo, window[j]);
                        hi = double.MaxNative(hi, window[j]);
                    }
                    double z = hi == lo ? 0.5 : (cycle - lo) / (hi - lo);
                    if (valid >= n + 5)
                    {
                        double main = (4 * z + 3 * z1 + 2 * z2 + z3) / 5 - 1;
                        output[i] = Trigger ? 0.96 * (last + 0.02) : main;
                        last = main;
                    }
                    z3 = z2;
                    z2 = z1;
                    z1 = z;
                }
            }
            p5 = p4;
            p4 = p3;
            p3 = p2;
            p2 = p1;
            p1 = p;
        }
        return output;
    }
}
