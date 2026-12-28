using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Fisher RVI", "Преобразование Фишера для RVI")]
[HelperName("Fisher RVI", Language = Constants.En)]
[HelperName("Преобразование Фишера для RVI", Language = Constants.Ru)]
[BlockDescription(nameof(FisherRVI))]
[BlockHelperDescription(nameof(FisherRVI), Constants.Ru)]
[BlockHelperDescription(nameof(FisherRVI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FisherRVI : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(FisherRVI) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(FisherRVI) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(FisherRVI) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "8", Min = "4", Max = "50", Step = "1", EditorMin = "4")]
    public int Period { get; set; } = 8;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Period;
        if (n < 4) throw new ArgumentOutOfRangeException(nameof(Period));
        var bars = source.Bars;
        if (bars.Count == 0) return Array.Empty<double>();
        var output = new double[bars.Count];
        // Four bars for smoothing, two windows of n and four positions.
        if (2L * n + 5 > output.Length)
        {
            Array.Fill(output, double.NaN);
            return output;
        }

        // Sum the suffix of the previous group of n pairs and the prefix of
        // the current one. Expired values leave no floating-point residue.
        Span<Pair> sums = n <= 256 ? stackalloc Pair[n] : new Pair[n];
        Pair prefix = default, p1 = default, p2 = default, p3 = default;
        int offset = 0, valid = 0;
        // The queues hold indices of candidate RVI highs and lows.
        int capacity = checked((int)System.Numerics.BitOperations.RoundUpToPowerOf2((uint)n));
        int mask = capacity - 1;
        Span<double> window = n <= 256 ? stackalloc double[capacity] : new double[capacity];
        Span<int> highs = n <= 256 ? stackalloc int[capacity] : new int[capacity];
        Span<int> lows = n <= 256 ? stackalloc int[capacity] : new int[capacity];
        int hi = 0, hiEnd = 0, lo = 0, loEnd = 0;
        double z1 = 0, z2 = 0, z3 = 0;
        for (int i = 0; i < output.Length; ++i)
        {
            var bar = bars[i];
            output[i] = double.NaN;
            if (bar == null || !double.IsFinite(bar.Open) || !double.IsFinite(bar.Close)
                || !double.IsFinite(bar.High) || !double.IsFinite(bar.Low))
            {
                offset = valid = hi = hiEnd = lo = loEnd = 0;
                prefix = p1 = p2 = p3 = default;
                z1 = z2 = z3 = 0;
                continue;
            }

            // Common scale and the 1-2-2-1 filter divisor cancel in RVI.
            // Scaling first also keeps the sums finite at very high prices.
            const double scale = 1.0 / (1L << 36);
            var pair = new Pair(bar.Close * scale - bar.Open * scale, bar.High * scale - bar.Low * scale);
            var middle = p1 + p2;
            var smooth = (pair + p3) + (middle + middle);
            p3 = p2;
            p2 = p1;
            p1 = pair;
            if (++valid < 4) continue;
            prefix += smooth;
            sums[offset++] = smooth;
            if (valid < n + 3) continue;
            Pair total = prefix;
            if (offset == n)
            {
                for (int j = n - 2; j > 0; --j) sums[j] += sums[j + 1];
                prefix = default;
                offset = 0;
            }
            else total += sums[offset];

            double rvi = total.Range == 0 ? 0 : total.Body / total.Range;
            if (hi < hiEnd && highs[hi & mask] <= i - n) ++hi;
            if (lo < loEnd && lows[lo & mask] <= i - n) ++lo;
            while (hi < hiEnd && window[highs[(hiEnd - 1) & mask] & mask] <= rvi) --hiEnd;
            while (lo < loEnd && window[lows[(loEnd - 1) & mask] & mask] >= rvi) --loEnd;
            highs[hiEnd++ & mask] = lows[loEnd++ & mask] = i;
            window[i & mask] = rvi;
            if (valid < 2 * n + 2) continue;
            double high = window[highs[hi & mask] & mask], low = window[lows[lo & mask] & mask];
            // Equal ratios can differ by a few rounding units. Do not turn
            // this noise into a swing across the entire normalized range.
            double width = high - low;
            double z = width <= 2e-15 * Math.Max(Math.Abs(high), Math.Abs(low))
                ? 0.5 : (rvi - low) / width;
            if (valid >= 2 * n + 5)
            {
                double mean = (4 * z + 3 * z1 + 2 * z2 + z3) / 10;
                double x = 1.98 * (mean - 0.5);
                output[i] = Math.Abs(x) < 1e-8 ? Math.Atanh(x) : 0.5 * Math.Log((1 + x) / (1 - x));
            }
            z3 = z2;
            z2 = z1;
            z1 = z;
        }
        return output;
    }

    private readonly record struct Pair(double Body, double Range)
    {
        public static Pair operator +(Pair a, Pair b) => new(a.Body + b.Body, a.Range + b.Range);
    }
}
