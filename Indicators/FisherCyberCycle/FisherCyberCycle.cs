using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Fisher Cyber Cycle", "Преобразование Фишера для киберцикла")]
[HelperName("Fisher Cyber Cycle", Language = Constants.En)]
[HelperName("Преобразование Фишера для киберцикла", Language = Constants.Ru)]
[BlockDescription(nameof(FisherCyberCycle))]
[BlockHelperDescription(nameof(FisherCyberCycle), Constants.Ru)]
[BlockHelperDescription(nameof(FisherCyberCycle), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FisherCyberCycle : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(FisherCyberCycle) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(FisherCyberCycle) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(FisherCyberCycle) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "8", Min = "4", Max = "50", Step = "1", EditorMin = "4")]
    public int Period { get; set; } = 8;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Period;
        if (n < 4) throw new ArgumentOutOfRangeException(nameof(Period));
        if (source.Count == 0) return Array.Empty<double>();
        var output = new double[source.Count];
        if (n > output.Length - 5)
        {
            Array.Fill(output, double.NaN);
            return output;
        }

        // Two queues index the rolling extrema of the cycle, not of price.
        // Queue storage is rounded up for a wrap-around mask. The extrema
        // still expire at exactly n bars. No buffers survive this call.
        int capacity = checked((int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)n));
        int mask = capacity - 1;
        Span<double> window = n <= 256 ? stackalloc double[capacity] : new double[capacity];
        Span<int> highs = n <= 256 ? stackalloc int[capacity] : new int[capacity];
        Span<int> lows = n <= 256 ? stackalloc int[capacity] : new int[capacity];
        int hi = 0, hiEnd = 0, lo = 0, loEnd = 0, valid = 0;
        double p1 = 0, p2 = 0, p3 = 0, p4 = 0, p5 = 0;
        double c1 = 0, c2 = 0, z1 = 0, z2 = 0, z3 = 0;
        const double alpha = 0.07;
        const double gain = (1 - alpha / 2) * (1 - alpha / 2);
        const double decay = 1 - alpha;
        for (int i = 0; i < output.Length; ++i)
        {
            double price = source[i];
            output[i] = double.NaN;
            if (!double.IsFinite(price))
            {
                hi = hiEnd = lo = loEnd = valid = 0;
                p1 = p2 = p3 = p4 = p5 = c1 = c2 = z1 = z2 = z3 = 0;
                continue;
            }

            // A common power-of-two scale cancels in normalization and leaves
            // headroom for the differences and recursive terms at extreme prices.
            double p = price / 64;
            ++valid;
            if (valid >= 3)
            {
                // For bars 3..6 use the initial curvature. From bar 7 the
                // second difference of the 1-2-2-1 smoother simplifies to
                // ((p - p2) - (p3 - p5)) / 6, without large price-level sums.
                double cycle = valid < 7
                    ? ((p - p1) - (p1 - p2)) / 4
                    : gain * (((p - p2) - (p3 - p5)) / 6)
                      + 2 * decay * c1 - decay * decay * c2;
                c2 = c1;
                c1 = cycle;
                if (hi < hiEnd && highs[hi & mask] <= i - n) ++hi;
                if (lo < loEnd && lows[lo & mask] <= i - n) ++lo;
                while (hi < hiEnd && window[highs[(hiEnd - 1) & mask] & mask] <= cycle) --hiEnd;
                while (lo < loEnd && window[lows[(loEnd - 1) & mask] & mask] >= cycle) --loEnd;
                highs[hiEnd++ & mask] = lows[loEnd++ & mask] = i;
                window[i & mask] = cycle;

                if (valid >= n + 2)
                {
                    double high = window[highs[hi & mask] & mask], low = window[lows[lo & mask] & mask];
                    double z = high == low ? 0.5 : (cycle - low) / (high - low);
                    if (valid >= n + 5)
                    {
                        double mean = (4 * z + 3 * z1 + 2 * z2 + z3) / 10;
                        double x = 1.98 * (mean - 0.5);
                        output[i] = Math.Abs(x) < 1e-8 ? Math.Atanh(x) : 0.5 * Math.Log((1 + x) / (1 - x));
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
