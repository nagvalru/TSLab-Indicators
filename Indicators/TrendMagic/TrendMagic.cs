using System.Numerics;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("TrendMagic Line", "Линия TrendMagic")]
[HelperName("TrendMagic Line", Language = Constants.En)]
[HelperName("Линия TrendMagic", Language = Constants.Ru)]
[BlockDescription(nameof(TrendMagic))]
[BlockHelperDescription(nameof(TrendMagic), Constants.Ru)]
[BlockHelperDescription(nameof(TrendMagic), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TrendMagic : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("ATR period", Constants.En)]
    [HelperName("Период ATR", Constants.Ru)]
    [BlockDescription(nameof(TrendMagic) + "." + nameof(PeriodATR))]
    [BlockHelperDescription(nameof(TrendMagic) + "." + nameof(PeriodATR), Constants.Ru)]
    [BlockHelperDescription(nameof(TrendMagic) + "." + nameof(PeriodATR), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "30", Step = "1", EditorMin = "1", EditorMax = "30", Name = "PeriodATR", NotOptimized = false)]
    public int PeriodATR { get; set; } = 5;

    [HelperName("CCI period", Constants.En)]
    [HelperName("Период CCI", Constants.Ru)]
    [BlockDescription(nameof(TrendMagic) + "." + nameof(PeriodCCI))]
    [BlockHelperDescription(nameof(TrendMagic) + "." + nameof(PeriodCCI), Constants.Ru)]
    [BlockHelperDescription(nameof(TrendMagic) + "." + nameof(PeriodCCI), Constants.En)]
    [HandlerParameter(true, "50", Min = "5", Max = "100", Step = "1", EditorMin = "5", EditorMax = "100", Name = "PeriodCCI", NotOptimized = false)]
    public int PeriodCCI { get; set; } = 50;

    public IList<double> Execute(ISecurity source)
    {
        var close = source?.ClosePrices;
        if (close is null || close.Count == 0) return Array.Empty<double>();
        var high = source!.HighPrices;
        var low = source.LowPrices;
        int a = Math.Clamp(PeriodATR, 1, 30), n = Math.Clamp(PeriodCCI, 5, 100);
        var result = new double[close.Count];
        Span<double> window = stackalloc double[n];
        double sum = 0, magnitude = 0, atr = 0, unit = 1;
        int start = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            double h = high[i], l = low[i], c = close[i];
            if (!double.IsFinite(h) || !double.IsFinite(l) || !double.IsFinite(c))
            {
                result[i] = double.NaN;
                start = i + 1;
                continue;
            }

            // Only the sign of CCI matters. The divisor 3 in typical price
            // and the positive mean deviation cancel in this comparison.
            int offset = i - start, count = Math.Min(offset + 1, n), slot = offset % n;
            double price = h + l + c;
            if (offset >= n) sum -= window[slot];
            window[slot] = price;
            if (slot == 0)
            {
                // Rebase once per window so the error bound never depends
                // on the total length of the history.
                sum = magnitude = 0;
                for (int j = i + 1 - count; j <= i; ++j)
                {
                    sum += window[i - j];
                    magnitude += Math.Abs(high[j]) + Math.Abs(low[j]) + Math.Abs(close[j]);
                }
            }
            else
            {
                sum += price;
                magnitude += Math.Abs(h) + Math.Abs(l) + Math.Abs(c);
            }

            // Scale only when a finite bar could overflow a true range.
            if (offset == 0) unit = 1;
            if (unit == 1 && Math.Max(Math.Abs(h), Math.Abs(l)) > double.MaxValue / 4)
            {
                unit = 0.25;
                atr *= unit;
            }
            double tr = offset == 0 ? h * unit - l * unit
                : Math.Max(h, close[i - 1]) * unit - Math.Min(l, close[i - 1]) * unit;
            int length = Math.Min(offset + 1, a);
            atr = length == 1 ? tr : atr + (tr - atr) / length;
            if (offset == 0)
            {
                result[i] = double.IsFinite(h + l) ? (h + l) / 2 : h / 2 + l / 2;
                continue;
            }

            double diff = count * price - sum;
            // A near tie is recomputed exactly, never rounded into equality.
            bool up = Math.Abs(diff) > 1e-12 * magnitude + 4096 * double.Epsilon && double.IsFinite(diff)
                ? diff > 0
                : AtOrAboveMean(high, low, close, i, count);
            result[i] = up ? Math.Max(result[i - 1], (l * unit - atr) / unit)
                           : Math.Min(result[i - 1], (h * unit + atr) / unit);
        }
        return result;
    }

    private static bool AtOrAboveMean(IList<double> high, IList<double> low, IList<double> close, int end, int n)
    {
        int first = end + 1 - n;
        // Work in integer quote units if all prices round-trip. At most
        // 300 terms of magnitude 2e15, including the current observation.
        for (double scale = 1; scale <= 1e12; scale *= 10)
        {
            long sum = 0;
            for (int j = end; j >= first; --j)
            {
                double h = Math.Round(high[j] * scale), l = Math.Round(low[j] * scale), c = Math.Round(close[j] * scale);
                if (Math.Max(Math.Abs(h), Math.Max(Math.Abs(l), Math.Abs(c))) > 2e15) break;
                if (h / scale != high[j] || l / scale != low[j] || c / scale != close[j]) break;
                long price = (long)h + (long)l + (long)c;
                sum += j == end ? (n - 1) * price : -price;
                if (j == first) return sum >= 0;
            }
        }

        // Non-quoted data can differ by one representable double. Compare
        // their exact binary values in units of the smallest subnormal.
        static BigInteger Units(double x)
        {
            long bits = BitConverter.DoubleToInt64Bits(x);
            int exp = (int)(bits >> 52) & 2047;
            long fraction = bits & ((1L << 52) - 1);
            if (exp != 0) fraction |= 1L << 52;
            return new BigInteger(bits < 0 ? -fraction : fraction) << Math.Max(0, exp - 1);
        }
        BigInteger delta = 0;
        for (int j = first; j <= end; ++j)
            delta += (j == end ? n - 1 : -1) * (Units(high[j]) + Units(low[j]) + Units(close[j]));
        return delta.Sign >= 0;
    }
}
