using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Trend Strength in ATR Units", "Сила тренда по ATR")]
[HelperName("Trend Strength in ATR Units", Language = Constants.En)]
[HelperName("Сила тренда по ATR", Language = Constants.Ru)]
[BlockDescription(nameof(TSIndicator))]
[BlockHelperDescription(nameof(TSIndicator), Constants.Ru)]
[BlockHelperDescription(nameof(TSIndicator), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TSIndicator : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("Lookback period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(TSIndicator) + "." + nameof(LookBackPeriod))]
    [BlockHelperDescription(nameof(TSIndicator) + "." + nameof(LookBackPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(TSIndicator) + "." + nameof(LookBackPeriod), Constants.En)]
    [HandlerParameter(true, "10", Min = "1", Max = "100", Step = "5", EditorMin = "1", EditorMax = "100", Name = "LookBackPeriod", NotOptimized = false)]
    public int LookBackPeriod { get; set; } = 10;

    public IList<double> Execute(ISecurity source)
    {
        var bars = source.Bars;
        if (bars.Count == 0) return Array.Empty<double>();
        int period = Math.Clamp(LookBackPeriod, 1, 100);
        var result = new double[bars.Count];

        // Leaves hold the last 10 or 100 inputs. Rebuild only the path
        // from the replaced leaf. When a move leaves either window, no
        // rounding residue from subtracting an old value can remain.
        Span<double> first = stackalloc double[32];
        Span<double> second = stackalloc double[256];
        first.Clear();
        second.Clear();
        double atr = 0, previous = 0;
        int scale = 0, age = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            var bar = bars[i];
            double high = bar.High, low = bar.Low, close = bar.Close;
            if (!double.IsFinite(high) || !double.IsFinite(low) || !double.IsFinite(close) || low > high)
            {
                result[i] = double.NaN;
                age = scale = 0;
                atr = 0;
                first.Clear();
                second.Clear();
                continue;
            }

            // Match TSLab ATR (old). Include the first range and take the
            // expanding mean through index period, then use Wilder's update.
            double upper = age == 0 ? high : Math.Max(high, previous);
            double lower = age == 0 ? low : Math.Min(low, previous);
            previous = close;
            int n = age <= period ? age + 1 : period;
            double past = age < period ? close : bars[i - period].Close;
            double range = upper - lower, move = Math.Abs(close - past);
            if (n == 1) atr = 0;

            // Keep ATR and the distance in the same binary units. Scaling
            // before subtraction also covers opposite finite price extremes.
            double magnitude = Math.Max(Math.Max(range, move), scale == 0 ? atr : Math.ScaleB(atr, scale));
            int nextScale = magnitude > 1e295 ? 512 : magnitude < 1e-250 && (magnitude > 0 || atr > 0) ? -512 : 0;
            if (nextScale != scale)
            {
                atr = Math.ScaleB(atr, scale - nextScale);
                scale = nextScale;
            }
            if (scale != 0)
            {
                range = double.IsFinite(range) ? Math.ScaleB(range, -scale)
                    : Math.ScaleB(upper, -scale) - Math.ScaleB(lower, -scale);
                move = double.IsFinite(move) ? Math.ScaleB(move, -scale)
                    : Math.Abs(Math.ScaleB(close, -scale) - Math.ScaleB(past, -scale));
            }
            atr = (atr * (n - 1) + range) / n;

            // The original seeds the missing first period of changes with
            // zeros. A flat, zero-range market has no displacement either.
            double ratio = atr == 0 ? 0 : move / atr;
            double shortMean = Update(first, age, 10, ratio);
            result[i] = Update(second, age, 100, shortMean);
            ++age;
        }
        return result;
    }

    private static double Update(Span<double> tree, int age, int length, double sample)
    {
        int p = tree.Length / 2 + age % length;
        tree[p] = sample;
        while ((p >>= 1) != 0)
            tree[p] = tree[2 * p] + tree[2 * p + 1];
        return tree[1] / Math.Min(age + 1, length);
    }
}
