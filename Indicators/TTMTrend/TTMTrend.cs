using System.Globalization;
using System.Numerics;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("TTM Trend Candles with EMA", "Свечи TTM Trend по EMA")]
[HelperName("TTM Trend Candles with EMA", Language = Constants.En)]
[HelperName("Свечи TTM Trend по EMA", Language = Constants.Ru)]
[BlockDescription(nameof(TTMTrend))]
[BlockHelperDescription(nameof(TTMTrend), Constants.Ru)]
[BlockHelperDescription(nameof(TTMTrend), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.SECURITY)]
public sealed class TTMTrend : IBar2BarHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(TTMTrend) + "." + nameof(TTMperiod))]
    [BlockHelperDescription(nameof(TTMTrend) + "." + nameof(TTMperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(TTMTrend) + "." + nameof(TTMperiod), Constants.En)]
    [HandlerParameter(true, "10", Min = "6", Max = "100", Step = "1", EditorMin = "6", EditorMax = "100", Name = "TTMperiod", NotOptimized = false)]
    public int TTMperiod { get; set; } = 10;

    public ISecurity Execute(ISecurity source)
    {
        var bars = source.Bars;
        var result = new IDataBar[bars.Count];
        int period = Math.Clamp(TTMperiod, 6, 100);
        int start = 0;
        double level = 0, scale = 0;
        int lastCheck = -1;
        bool constant = true, lastBelow = false;

        for (int i = 0; i < bars.Count; ++i)
        {
            var bar = bars[i];
            double low = bar.Low, high = bar.High, close = bar.Close;
            bool valid = double.IsFinite(low) && double.IsFinite(high) && low <= high
                && double.IsFinite(close);
            if (!valid)
            {
                result[i] = Candle(bar, double.NaN, double.NaN);
                start = i + 1;
                level = scale = 0;
                constant = true;
                continue;
            }

            // EMA is linear. Smooth the one-third point directly. The first
            // period uses expanding arithmetic means, including the first bar.
            int count = i - start + 1;
            double alpha = count <= period ? 1.0 / count : 2.0 / (period + 1);
            double point = low * (2.0 / 3) + high / 3;
            level = (1 - alpha) * level + alpha * point;
            scale = Math.Max(scale, Math.Max(Math.Abs(high), Math.Abs(low)));
            constant &= low == bars[start].Low && high == bars[start].High;

            // This band selects the comparison algorithm. It is not a tolerance
            // on price. One representable step below the boundary still counts.
            bool down;
            if (low == high) down = false;
            else if (double.IsFinite(level) && Math.Abs(close - level) > 1e-12 * scale + 1e-320)
                down = close < level;
            else if (constant)
                down = 3 * Units(close) < 2 * Units(low) + Units(high);
            else
            {
                down = Below(bars, start, i, period, scale, lastCheck, lastBelow);
                lastCheck = i;
                lastBelow = down;
            }

            result[i] = Candle(bar, down ? high : low, down ? low : high);
        }
        try
        {
            return source.CloneAndReplaceBars(result);
        }
        catch (NotSupportedException)
        {
            // The built-in Bars Constructor exposes ISecurity but does not
            // implement CloneAndReplaceBars. Keep its own dates and interval.
            return SyntheticBars.Create(result, source, period);
        }
    }

    private abstract class SyntheticBars : BarsConstructorBase
    {
        public static ISecurity Create(IReadOnlyList<IDataBar> bars, ISecurity source, int period)
            => new Security(bars, $"{source.Symbol}.TTMTrend({period})", source);
    }

    private static IDataBar Candle(IDataBar bar, double open, double close)
    {
        // Preserve the actual range, time, open interest and any bid/ask data.
        // Clone resets source indices and flags in the current SDK.
        if (bar.Clone() is not DataBar copy || ReferenceEquals(copy, bar))
            copy = new DataBar(bar.Date, bar.Open, bar.High, bar.Low, bar.Close,
                bar.Volume, bar.Interest, bar.FirstTradeId);
        copy.IsReadonly = false;
        copy.Open = open;
        copy.Close = close;
        copy.OriginalFirstIndex = bar.OriginalFirstIndex;
        copy.OriginalLastIndex = bar.OriginalLastIndex;
        copy.IsAdditional = bar.IsAdditional;
        copy.IsReadonly = bar.IsReadonly;
        return copy;
    }

    // Only needed near equality. Use the round-trip decimal representation
    // of a quote. 10^-324 spans the entire range of finite double quotes.
    private static BigInteger Units(double price)
    {
        if (price == 0) return 0;
        Span<char> buffer = stackalloc char[32];
        Math.Abs(price).TryFormat(buffer, out int length, "R", CultureInfo.InvariantCulture);
        var digits = buffer[..length];
        int power = 324, e = digits.IndexOf('E');
        if (e >= 0)
        {
            power += int.Parse(digits[(e + 1)..], CultureInfo.InvariantCulture);
            digits = digits[..e];
        }
        long value = 0;
        int dot = digits.IndexOf('.');
        if (dot >= 0) power -= digits.Length - dot - 1;
        foreach (char ch in digits)
            if (ch != '.') value = value * 10 + ch - '0';
        return (price < 0 ? -value : value) * BigInteger.Pow(10, power);
    }

    private static bool Below(IReadOnlyList<IDataBar> bars, int start, int end,
                              int n, double scale, int lastCheck, bool lastBelow)
    {
        // Solve the strict comparison backwards. For a smoothed value above
        // target, the preceding mean must exceed ((n+1)*target - 2*x)/(n-1).
        // Keep this target as an exact fraction and stop once it lies outside
        // the range of all possible earlier means. All prices are tripled.
        BigInteger target = 3 * Units(bars[end].Close);
        BigInteger divisor = 1, bound = 3 * Units(scale);
        int i = end;
        for (; i >= start + n; --i)
        {
            var bar = bars[i];
            // If the previous exact comparison had this same target, its
            // result still applies. Never reuse it across a gap (i >= start).
            if (i == lastCheck && target == 3 * Units(bar.Close) * divisor)
                return lastBelow;
            var x = (2 * Units(bar.Low) + Units(bar.High)) * divisor;
            // An update toward the target preserves the sign of the difference.
            if (x == target) continue;
            target = (n + 1) * target - 2 * x;
            divisor *= n - 1;
            if (BigInteger.Abs(target) > bound * divisor) return target.Sign < 0;
        }
        BigInteger sum = 0;
        for (int j = start; j <= i; ++j)
            sum += 2 * Units(bars[j].Low) + Units(bars[j].High);
        return sum * divisor > target * (i - start + 1);
    }
}
