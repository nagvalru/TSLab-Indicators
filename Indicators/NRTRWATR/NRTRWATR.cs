using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("ATR Reversal Level (NRTR)", "Уровень разворота по ATR (NRTR)")]
[HelperName("ATR Reversal Level (NRTR)", Language = Constants.En)]
[HelperName("Уровень разворота по ATR (NRTR)", Language = Constants.Ru)]
[BlockDescription(nameof(NRTRWATR))]
[BlockHelperDescription(nameof(NRTRWATR), Constants.Ru)]
[BlockHelperDescription(nameof(NRTRWATR), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class NRTRWATR : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("ATR period", Constants.En)]
    [HelperName("Период ATR", Constants.Ru)]
    [BlockDescription(nameof(NRTRWATR) + "." + nameof(AtrPeriod))]
    [BlockHelperDescription(nameof(NRTRWATR) + "." + nameof(AtrPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(NRTRWATR) + "." + nameof(AtrPeriod), Constants.En)]
    [HandlerParameter(true, "10", Min = "2", Max = "20", Step = "1", EditorMin = "2", EditorMax = "20", Name = "AtrPeriod", NotOptimized = false)]
    public int AtrPeriod { get; set; } = 10;

    [HelperName("ATR multiplier", Constants.En)]
    [HelperName("Множитель ATR", Constants.Ru)]
    [BlockDescription(nameof(NRTRWATR) + "." + nameof(Coeff))]
    [BlockHelperDescription(nameof(NRTRWATR) + "." + nameof(Coeff), Constants.Ru)]
    [BlockHelperDescription(nameof(NRTRWATR) + "." + nameof(Coeff), Constants.En)]
    [HandlerParameter(true, "1", Min = "0.1", Max = "10", Step = "0.1", EditorMin = "0.1", EditorMax = "10", Name = "Coeff", NotOptimized = false)]
    public double Coeff { get; set; } = 1;

    [HelperName("Weighted ATR", Constants.En)]
    [HelperName("Взвешенный ATR", Constants.Ru)]
    [BlockDescription(nameof(NRTRWATR) + "." + nameof(WATR))]
    [BlockHelperDescription(nameof(NRTRWATR) + "." + nameof(WATR), Constants.Ru)]
    [BlockHelperDescription(nameof(NRTRWATR) + "." + nameof(WATR), Constants.En)]
    [HandlerParameter(true, "false", Name = "WATR", NotOptimized = true)]
    public bool WATR { get; set; } = false;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bars = source.Bars;
        var result = new double[bars.Count];
        int period = Math.Clamp(AtrPeriod, 2, 20);
        double factor = double.IsFinite(Coeff) ? Math.Clamp(Coeff, 0.1, 10) : 1;
        bool weighted = WATR;
        Span<double> window = stackalloc double[period];
        int count = 0;
        double previous = 0, atr = 0, level = 0, tolerance = 0;
        bool rising = false, started = false;

        for (int i = 0; i < result.Length; ++i)
        {
            var bar = bars[i];
            double close = bar.Close, high = bar.High, low = bar.Low;
            double range = count == 0 ? high - low : Math.Max(high, previous) - Math.Min(low, previous);
            if (!double.IsFinite(range) || high < low || !double.IsFinite(close))
            {
                result[i] = double.NaN;
                count = 0;
                started = false;
                atr = 0;
                continue;
            }

            previous = close;
            int slot = count++ % period;
            if (weighted)
            {
                window[slot] = range;
                if (count < period)
                {
                    result[i] = double.NaN;
                    continue;
                }

                // Recompute the short window so an expired range leaves no residue.
                double total = 0;
                int index = slot;
                for (int weight = 1; weight <= period; ++weight)
                {
                    if (++index == period) index = 0;
                    total += weight * window[index];
                }
                atr = total / (period * (period + 1) / 2);
            }
            else
            {
                // TSLab ATR (old) includes the first range and averages through index N.
                int n = count <= period + 1 ? count : period;
                atr += (range - atr) / n;
            }

            double offset = factor * atr;
            if (!double.IsFinite(offset) || (!started && !double.IsFinite(bar.Open)))
            {
                result[i] = double.NaN;
                started = false;
                continue;
            }

            // Compare with the previous level before updating it. A decimal quote
            // touching the level must not reverse the line due to double roundoff.
            double distance = rising ? level - close : close - level;
            bool reset = !started || distance > tolerance;
            if (reset) rising = started ? !rising : close > bar.Open;
            double candidate = rising ? close - offset : close + offset;
            if (reset || (rising ? candidate > level : candidate < level))
            {
                level = candidate;
                tolerance = 2e-15 * Math.Max(Math.Abs(close), offset);
            }
            started = double.IsFinite(level);
            result[i] = started ? level : double.NaN;
        }
        return result;
    }
}
