using System.Globalization;
using System.Numerics;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("IBS Channel", "Канал IBS")]
[HelperName("IBS Channel", Language = Constants.En)]
[HelperName("Канал IBS", Language = Constants.Ru)]
[BlockDescription(nameof(VKWBandsIBS))]
[BlockHelperDescription(nameof(VKWBandsIBS), Constants.Ru)]
[BlockHelperDescription(nameof(VKWBandsIBS), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class VKWBandsIBS : IStreamHandler
{
    [HelperName("IBS period", Constants.En)]
    [HelperName("Период IBS", Constants.Ru)]
    [BlockDescription(nameof(VKWBandsIBS) + "." + nameof(Per))]
    [BlockHelperDescription(nameof(VKWBandsIBS) + "." + nameof(Per), Constants.Ru)]
    [BlockHelperDescription(nameof(VKWBandsIBS) + "." + nameof(Per), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "10", Step = "1", EditorMin = "1", EditorMax = "10", Name = "Per", NotOptimized = false)]
    public int Per { get; set; } = 5;

    [HelperName("Channel lookback", Constants.En)]
    [HelperName("Период канала", Constants.Ru)]
    [BlockDescription(nameof(VKWBandsIBS) + "." + nameof(RangePeriod))]
    [BlockHelperDescription(nameof(VKWBandsIBS) + "." + nameof(RangePeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(VKWBandsIBS) + "." + nameof(RangePeriod), Constants.En)]
    [HandlerParameter(true, "25", Min = "5", Max = "50", Step = "1", EditorMin = "5", EditorMax = "50", Name = "RangePeriod", NotOptimized = false)]
    public int RangePeriod { get; set; } = 25;

    [HelperName("Band smoothing", Constants.En)]
    [HelperName("Сглаживание границ", Constants.Ru)]
    [BlockDescription(nameof(VKWBandsIBS) + "." + nameof(SmoothPeriod))]
    [BlockHelperDescription(nameof(VKWBandsIBS) + "." + nameof(SmoothPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(VKWBandsIBS) + "." + nameof(SmoothPeriod), Constants.En)]
    [HandlerParameter(true, "3", Min = "1", Max = "10", Step = "1", EditorMin = "1", EditorMax = "10", Name = "SmoothPeriod", NotOptimized = false)]
    public int SmoothPeriod { get; set; } = 3;

    [HelperName("Output", Constants.En)]
    [HelperName("Выход", Constants.Ru)]
    [BlockDescription(nameof(VKWBandsIBS) + "." + nameof(Output))]
    [BlockHelperDescription(nameof(VKWBandsIBS) + "." + nameof(Output), Constants.Ru)]
    [BlockHelperDescription(nameof(VKWBandsIBS) + "." + nameof(Output), Constants.En)]
    [HandlerParameter(true, "3", Min = "0", Max = "3", Step = "1", EditorMin = "0", EditorMax = "3", Name = "Output", NotOptimized = true)]
    public int Output { get; set; } = 3;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Per, range = RangePeriod, m = SmoothPeriod, output = Output;
        if (n is < 1 or > 10) throw new ArgumentOutOfRangeException(nameof(Per));
        if (range is < 5 or > 50) throw new ArgumentOutOfRangeException(nameof(RangePeriod));
        if (m is < 1 or > 10) throw new ArgumentOutOfRangeException(nameof(SmoothPeriod));
        if (output is < 0 or > 3) throw new ArgumentOutOfRangeException(nameof(Output));

        // Use the same bar weighting, single-price value (50) and start as standalone IBS.
        var ibs = new IBS { Length = n }.Execute(source);
        if (output == 0 || ibs.Count == 0) return ibs;
        var result = new double[ibs.Count];
        Span<double> highs = stackalloc double[m];
        Span<double> lows = stackalloc double[m];
        int start = 0, hi = -1, lo = -1, prevHigh = 0, prevLow = 0;
        for (int i = 0; i < result.Length; i++)
        {
            double x = ibs[i];
            if (double.IsNaN(x))
            {
                result[i] = double.NaN;
                start = i + 1;
                hi = lo = -1;
                prevHigh = prevLow = 0;
                continue;
            }

            // Rescan only when an extremum leaves the window. Keep the latest equal bar.
            int first = Math.Max(start, i - range + 1);
            if (hi < first)
            {
                hi = i;
                for (int j = i - 1; j >= first; j--)
                    if (ibs[j] > ibs[hi]) hi = j;
            }
            else if (x >= ibs[hi]) hi = i;
            if (lo < first)
            {
                lo = i;
                for (int j = i - 1; j >= first; j--)
                    if (ibs[j] < ibs[lo]) lo = j;
            }
            else if (x <= ibs[lo]) lo = i;

            int slot = (i - start) % m;
            highs[slot] = ibs[hi];
            lows[slot] = ibs[lo];
            int count = Math.Min(i - start + 1, m);
            double upper = Mean(highs, count, slot);
            double lower = Mean(lows, count, slot);
            // Different fractions can represent the same level. Resolve a close
            // comparison from the original quotes instead of rounding the series.
            if (x != upper && Math.Abs(x - upper) < 1e-8)
                upper = Resolve(source, start, i, count, n, range, true, x, upper);
            if (x != lower && Math.Abs(x - lower) < 1e-8)
                lower = Resolve(source, start, i, count, n, range, false, x, lower);
            if (output != 3)
            {
                result[i] = output == 1 ? upper : lower;
                continue;
            }

            // Strict on BOTH bars. A touch or a gap breaks the crossing.
            int high = x.CompareTo(upper);
            int low = x.CompareTo(lower);
            result[i] = prevLow < 0 && low > 0 ? 2 : prevHigh > 0 && high < 0 ? -2 : 0;
            prevHigh = high;
            prevLow = low;
        }
        return result;
    }

    // Rebuild these short means in a fixed order. Averaging deviations keeps a
    // repeated level bit-for-bit unchanged, even after a long run of other levels.
    private static double Mean(ReadOnlySpan<double> window, int count, int last)
    {
        double anchor = window[last], delta = 0;
        for (int k = 1; k < count; ++k)
        {
            if (--last < 0) last = count - 1;
            delta += window[last] - anchor;
        }
        return Math.Clamp(anchor + delta / count, 0, 100);
    }

    // This path is only needed near a boundary. Re-evaluate the short window
    // using the decimal quotes that round-trip to the input doubles. A common
    // denominator lets us compare all window means before the final division.
    private static double Resolve(ISecurity source, int start, int i, int count,
        int n, int range, bool upper, double x, double bound)
    {
        int first = Math.Max(start, i - count - range - n + 3);
        int size = i - first + 1;
        Span<decimal> numer = stackalloc decimal[size], denom = stackalloc decimal[size];
        var bars = source.Bars;
        BigInteger scale = 1;
        for (int j = 0; j < size; j++)
        {
            var b = bars[first + j];
            if (b.High == b.Low) { numer[j] = 1; denom[j] = 2; continue; }
            if (!Quote(b.High, out decimal h) || !Quote(b.Low, out decimal l) ||
                !Quote(b.Close, out decimal c) || h <= l) return bound;
            numer[j] = c - l; denom[j] = h - l;
            // Shift the decimal point without changing the ratio.
            while (decimal.Truncate(numer[j]) != numer[j] || decimal.Truncate(denom[j]) != denom[j])
            {
                if (denom[j] > 1e27m) return bound;
                numer[j] *= 10;
                denom[j] *= 10;
            }
            BigInteger d = (BigInteger)denom[j];
            scale *= d / BigInteger.GreatestCommonDivisor(scale, d);
        }

        var sums = new BigInteger[size + 1];
        for (int j = 0; j < size; j++)
            sums[j + 1] = sums[j] + (BigInteger)numer[j] * (scale / (BigInteger)denom[j]);

        BigInteger Average(int end)
        {
            int length = Math.Min(end, n);
            // 2520 is divisible by every allowed window size from 1 to 10.
            return (sums[end] - sums[end - length]) * (2520 / length);
        }

        BigInteger total = 0;
        for (int end = size - count + 1; end <= size; ++end)
        {
            var best = Average(end);
            for (int k = end - 1; k > 0 && k > end - range; k--)
            {
                var value = Average(k);
                best = upper ? BigInteger.Max(best, value) : BigInteger.Min(best, value);
            }
            total += best;
        }
        int side = total.CompareTo(Average(size) * count);
        if (side == 0) return x;
        if (side == bound.CompareTo(x)) return bound;
        double actual = (double)(100 * total) / (double)(scale * 2520 * count);
        return double.IsFinite(actual) ? Math.Clamp(actual, 0, 100) : bound;
    }

    private static bool Quote(double value, out decimal number)
    {
        number = 0;
        return Math.Abs(value) <= 1e26 &&
            decimal.TryParse(value.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float,
                CultureInfo.InvariantCulture, out number) && (double)number == value;
    }
}
