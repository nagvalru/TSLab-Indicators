using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("CRS Oscillator", "Осциллятор CRS")]
[HelperName("CRS Oscillator", Language = Constants.En)]
[HelperName("Осциллятор CRS", Language = Constants.Ru)]
[BlockDescription(nameof(CrsOscillator))]
[BlockHelperDescription(nameof(CrsOscillator), Constants.Ru)]
[BlockHelperDescription(nameof(CrsOscillator), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class CrsOscillator : IStreamHandler
{
    [HelperName("CCI period", Constants.En)]
    [HelperName("Период CCI", Constants.Ru)]
    [BlockDescription(nameof(CrsOscillator) + "." + nameof(CCIperiod))]
    [BlockHelperDescription(nameof(CrsOscillator) + "." + nameof(CCIperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(CrsOscillator) + "." + nameof(CCIperiod), Constants.En)]
    [HandlerParameter(true, "21", Min = "1", Max = "90", Step = "1", EditorMin = "1", EditorMax = "90")]
    public int CCIperiod { get; set; } = 21;

    [HelperName("RSI period", Constants.En)]
    [HelperName("Период RSI", Constants.Ru)]
    [BlockDescription(nameof(CrsOscillator) + "." + nameof(RSIperiod))]
    [BlockHelperDescription(nameof(CrsOscillator) + "." + nameof(RSIperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(CrsOscillator) + "." + nameof(RSIperiod), Constants.En)]
    [HandlerParameter(true, "21", Min = "1", Max = "30", Step = "1", EditorMin = "1", EditorMax = "30")]
    public int RSIperiod { get; set; } = 21;

    [HelperName("Stochastic period", Constants.En)]
    [HelperName("Период стохастика", Constants.Ru)]
    [BlockDescription(nameof(CrsOscillator) + "." + nameof(StochK_period))]
    [BlockHelperDescription(nameof(CrsOscillator) + "." + nameof(StochK_period), Constants.Ru)]
    [BlockHelperDescription(nameof(CrsOscillator) + "." + nameof(StochK_period), Constants.En)]
    [HandlerParameter(true, "24", Min = "1", Max = "50", Step = "1", EditorMin = "1", EditorMax = "50")]
    public int StochK_period { get; set; } = 24;

    [HelperName("CCI weight", Constants.En)]
    [HelperName("Вес CCI", Constants.Ru)]
    [BlockDescription(nameof(CrsOscillator) + "." + nameof(CCIweight))]
    [BlockHelperDescription(nameof(CrsOscillator) + "." + nameof(CCIweight), Constants.Ru)]
    [BlockHelperDescription(nameof(CrsOscillator) + "." + nameof(CCIweight), Constants.En)]
    [HandlerParameter(true, "0.1", Min = "0", Max = "1", Step = "0.1", EditorMin = "0", EditorMax = "1")]
    public double CCIweight { get; set; } = 0.1;

    [HelperName("RSI weight", Constants.En)]
    [HelperName("Вес RSI", Constants.Ru)]
    [BlockDescription(nameof(CrsOscillator) + "." + nameof(RSIweight))]
    [BlockHelperDescription(nameof(CrsOscillator) + "." + nameof(RSIweight), Constants.Ru)]
    [BlockHelperDescription(nameof(CrsOscillator) + "." + nameof(RSIweight), Constants.En)]
    [HandlerParameter(true, "0.1", Min = "0", Max = "1", Step = "0.1", EditorMin = "0", EditorMax = "1")]
    public double RSIweight { get; set; } = 0.1;

    [HelperName("Main line period", Constants.En)]
    [HelperName("Период основной линии", Constants.Ru)]
    [BlockDescription(nameof(CrsOscillator) + "." + nameof(FastMA))]
    [BlockHelperDescription(nameof(CrsOscillator) + "." + nameof(FastMA), Constants.Ru)]
    [BlockHelperDescription(nameof(CrsOscillator) + "." + nameof(FastMA), Constants.En)]
    [HandlerParameter(true, "10", Min = "1", Max = "50", Step = "1", EditorMin = "1", EditorMax = "50")]
    public int FastMA { get; set; } = 10;

    [HelperName("Signal line period", Constants.En)]
    [HelperName("Период сигнальной линии", Constants.Ru)]
    [BlockDescription(nameof(CrsOscillator) + "." + nameof(SlowMA))]
    [BlockHelperDescription(nameof(CrsOscillator) + "." + nameof(SlowMA), Constants.Ru)]
    [BlockHelperDescription(nameof(CrsOscillator) + "." + nameof(SlowMA), Constants.En)]
    [HandlerParameter(true, "7", Min = "1", Max = "50", Step = "1", EditorMin = "1", EditorMax = "50")]
    public int SlowMA { get; set; } = 7;

    [HelperName("Signal line", Constants.En)]
    [HelperName("Сигнальная линия", Constants.Ru)]
    [BlockDescription(nameof(CrsOscillator) + "." + nameof(SignalLine))]
    [BlockHelperDescription(nameof(CrsOscillator) + "." + nameof(SignalLine), Constants.Ru)]
    [BlockHelperDescription(nameof(CrsOscillator) + "." + nameof(SignalLine), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true)]
    public bool SignalLine { get; set; }

    // Adding the 0.1 panel step repeatedly can leave tiny nonzero weights.
    // Normalize only round-off near the grid, preserving other user values.
    private static double Weight(double value)
    {
        double nearest = Math.Round(value, 1);
        return Math.Abs(nearest - value) <= 1e-15 ? nearest : value;
    }

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int c = CCIperiod, r = RSIperiod, k = StochK_period, m = SignalLine ? SlowMA : FastMA;
        double wc = Weight(CCIweight), wr = Weight(RSIweight), wk = 1 - (wc + wr);
        if (c is < 1 or > 90) throw new ArgumentOutOfRangeException(nameof(CCIperiod));
        if (r is < 1 or > 30) throw new ArgumentOutOfRangeException(nameof(RSIperiod));
        if (k is < 1 or > 50) throw new ArgumentOutOfRangeException(nameof(StochK_period));
        if (FastMA is < 1 or > 50) throw new ArgumentOutOfRangeException(nameof(FastMA));
        if (SlowMA is < 1 or > 50) throw new ArgumentOutOfRangeException(nameof(SlowMA));
        if (!(wc >= 0 && wc <= 1)) throw new ArgumentOutOfRangeException(nameof(CCIweight));
        if (!(wr >= 0 && wr <= 1)) throw new ArgumentOutOfRangeException(nameof(RSIweight));

        var bars = source.Bars;
        if (bars.Count == 0) return Array.Empty<double>();
        var output = new double[bars.Count];
        Array.Fill(output, double.NaN);

        // Only active components need a complete window. RSI needs r price changes.
        int required = Math.Max(Math.Max(wc == 0 ? 0 : c, wk == 0 ? 0 : k), wr == 0 ? 0 : r + 1);
        Span<double> typical = stackalloc double[c], raw = stackalloc double[m];
        Span<double> highs = stackalloc double[k], lows = stackalloc double[k];
        double up = 0, down = 0, previous = 0;
        int valid = 0;
        for (int i = 0; i < bars.Count; ++i)
        {
            var bar = bars[i];
            double h = bar.High, l = bar.Low, close = bar.Close;
            if (!double.IsFinite(h) || !double.IsFinite(l) || !double.IsFinite(close)
                || close < l || close > h)
            {
                valid = 0;
                up = down = 0;
                continue;
            }

            // Match the TSLab RSI smoothing factor, starting both EMAs at zero.
            if (valid > 0 && wr != 0)
            {
                double delta = close - previous;
                up = ((r - 1) * up + 2 * Math.Max(0, delta)) / (r + 1);
                down = ((r - 1) * down + 2 * Math.Max(0, -delta)) / (r + 1);
            }
            previous = close;
            if (wc != 0) typical[valid % c] = (h + l + close) / 3;
            if (wk != 0)
            {
                highs[valid % k] = h;
                lows[valid % k] = l;
            }
            if (++valid < required) continue;

            // Equal gains and losses are neutral, including a constant price.
            double value = up == down ? 0 : wr * 50 * ((up - down) / (up + down));
            if (wk != 0)
            {
                double top = h, bottom = l;
                for (int j = 0; j < k; ++j)
                {
                    top = Math.Max(top, highs[j]);
                    bottom = Math.Min(bottom, lows[j]);
                }
                if (top > bottom) value += wk * (100 * ((close - bottom) / (top - bottom)) - 50);
            }
            if (wc != 0)
            {
                // All deviations use this window’s mean. Center on the latest price
                // first to preserve small differences and exact zero on flat data.
                double current = typical[(valid - 1) % c], mean = 0, deviation = 0;
                foreach (double price in typical) mean += price - current;
                mean /= c;
                foreach (double price in typical) deviation += Math.Abs((price - current) - mean);
                if (deviation > 0) value -= wc * mean / (0.015 * (deviation / c));
            }

            // Both lines use the same raw sum. Direct weights avoid rolling drift.
            int slot = (valid - required) % m;
            raw[slot] = value;
            if (valid - required + 1 < m) continue;
            double sum = 0;
            for (int weight = m; weight > 0; --weight)
            {
                sum += weight * raw[slot];
                if (--slot < 0) slot = m - 1;
            }
            output[i] = sum * 2 / (m * (m + 1));
        }
        return output;
    }
}
