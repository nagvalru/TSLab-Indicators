using System.Numerics;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Open-to-Close Momentum", "Импульс от цены открытия")]
[HelperName("Open-to-Close Momentum", Language = Constants.En)]
[HelperName("Импульс от цены открытия", Language = Constants.Ru)]
[BlockDescription(nameof(VininImpulse))]
[BlockHelperDescription(nameof(VininImpulse), Constants.Ru)]
[BlockHelperDescription(nameof(VininImpulse), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class VininImpulse : IStreamHandler
{
    [HelperName("Lookback", Constants.En)]
    [HelperName("Смещение", Constants.Ru)]
    [BlockDescription(nameof(VininImpulse) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(VininImpulse) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(VininImpulse) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "30", Min = "30", Max = "180", Step = "10", EditorMin = "30", EditorMax = "180", Name = "Period", NotOptimized = false)]
    public int Period { get; set; } = 30;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(VininImpulse) + "." + nameof(MaPeriod))]
    [BlockHelperDescription(nameof(VininImpulse) + "." + nameof(MaPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(VininImpulse) + "." + nameof(MaPeriod), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "30", Step = "1", EditorMin = "1", EditorMax = "30", Name = "MaPeriod", NotOptimized = false)]
    public int MaPeriod { get; set; } = 5;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Period, m = MaPeriod;
        ArgumentOutOfRangeException.ThrowIfLessThan(n, 30, nameof(Period));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(n, 180, nameof(Period));
        ArgumentOutOfRangeException.ThrowIfLessThan(m, 1, nameof(MaPeriod));
        ArgumentOutOfRangeException.ThrowIfGreaterThan(m, 30, nameof(MaPeriod));

        var bars = source.Bars;
        var result = new double[bars.Count];
        Array.Fill(result, double.NaN, 0, Math.Min(result.Length, n));
        // Mirror the ring so a full window is contiguous, even across its boundary.
        Span<double> changes = stackalloc double[m * 2];
        Span<double> prices = stackalloc double[m * 2];
        int valid = 0, slot = 0;
        for (int i = n; i < result.Length; i++)
        {
            double c = bars[i].Close, o = bars[i - n].Open;
            if (!double.IsFinite(c) || !double.IsFinite(o))
            {
                valid = slot = 0;
                result[i] = double.NaN;
                continue;
            }

            // Only the chosen lag matters. The first complete mean is on bar n + m (1-based).
            changes[slot + m] = changes[slot] = c - o;
            prices[slot + m] = prices[slot] = c == o ? 0 : Math.Max(Math.Abs(c), Math.Abs(o));
            if (++slot == m) slot = 0;
            if (++valid < m)
            {
                result[i] = double.NaN;
                continue;
            }

            // Recompute the short window in date order. No accumulated error or dependence
            // on the first loaded bar once both windows are full.
            double sum = 0, magnitude = 0;
            int k = slot, end = k + m;
            if (m >= 2 * Vector<double>.Count && Vector.IsHardwareAccelerated)
            {
                var totals = Vector<double>.Zero;
                var scales = Vector<double>.Zero;
                for (; k <= end - Vector<double>.Count; k += Vector<double>.Count)
                {
                    totals += new Vector<double>(changes[k..]);
                    scales = Vector.Max(scales, new Vector<double>(prices[k..]));
                }
                sum = Vector.Sum(totals);
                for (int j = 0; j < Vector<double>.Count; j++)
                    magnitude = Math.Max(magnitude, scales[j]);
            }
            for (; k < end; k++)
            {
                sum += changes[k];
                magnitude = Math.Max(magnitude, prices[k]);
            }
            if (!double.IsFinite(sum))
            {
                // Extreme finite prices can overflow a difference even when the result fits.
                sum = 0;
                for (int j = i - m + 1; j <= i; j++)
                    sum += (bars[j].Close / 128 - bars[j - n].Open / 128);
                result[i] = sum / (n * m) * 128;
            }
            else if (m > 1 && magnitude > 0 && Math.Abs(sum) <= 2e-14 * m * magnitude)
            {
                // A tiny binary residual can turn an exact decimal tie into a zero crossing.
                // This bound selects a more precise calculation. It never rounds a move to zero.
                decimal exact = 0;
                bool ok = true;
                for (int j = i - m + 1; j <= i; j++)
                {
                    if (!Quote(bars[j].Close, out decimal close) ||
                        !Quote(bars[j - n].Open, out decimal open))
                    {
                        ok = false;
                        break;
                    }
                    exact += close - open;
                }
                result[i] = (ok ? (double)exact : sum) / (n * m);
            }
            else
                result[i] = sum / (n * m);
        }
        return result;
    }

    private static bool Quote(double value, out decimal price)
    {
        // Parse the shortest round-trip price, preserving more than 15 significant digits.
        // Leave headroom for 30 differences. Fall back for values outside decimal range.
        price = 0;
        if (Math.Abs(value) > 1e26) return false;
        Span<char> buffer = stackalloc char[32];
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        return value.TryFormat(buffer, out int used, "R", culture) &&
               decimal.TryParse(buffer[..used], System.Globalization.NumberStyles.Float, culture, out price) &&
               (double)price == value;
    }
}
