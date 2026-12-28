using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Smoothed RSI with Signal Line (QQE)", "Сглаженный RSI с сигнальной линией (QQE)")]
[HelperName("Smoothed RSI with Signal Line (QQE)", Language = Constants.En)]
[HelperName("Сглаженный RSI с сигнальной линией (QQE)", Language = Constants.Ru)]
[BlockDescription(nameof(QQE))]
[BlockHelperDescription(nameof(QQE), Constants.Ru)]
[BlockHelperDescription(nameof(QQE), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class QQE : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("RSI period", Constants.En)]
    [HelperName("Период RSI", Constants.Ru)]
    [BlockDescription(nameof(QQE) + "." + nameof(RSIperiod))]
    [BlockHelperDescription(nameof(QQE) + "." + nameof(RSIperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(QQE) + "." + nameof(RSIperiod), Constants.En)]
    [HandlerParameter(true, "14", Min = "10", Max = "30", Step = "1", EditorMin = "10", EditorMax = "30", Name = "RSIperiod", NotOptimized = false)]
    public int RSIperiod { get; set; } = 14;

    [HelperName("RSI smoothing", Constants.En)]
    [HelperName("Сглаживание RSI", Constants.Ru)]
    [BlockDescription(nameof(QQE) + "." + nameof(SF))]
    [BlockHelperDescription(nameof(QQE) + "." + nameof(SF), Constants.Ru)]
    [BlockHelperDescription(nameof(QQE) + "." + nameof(SF), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "60", Step = "1", EditorMin = "1", EditorMax = "60", Name = "SF", NotOptimized = false)]
    public int SF { get; set; } = 5;

    [HelperName("Signal line", Constants.En)]
    [HelperName("Сигнальная линия", Constants.Ru)]
    [BlockDescription(nameof(QQE) + "." + nameof(DrawSignalLine))]
    [BlockHelperDescription(nameof(QQE) + "." + nameof(DrawSignalLine), Constants.Ru)]
    [BlockHelperDescription(nameof(QQE) + "." + nameof(DrawSignalLine), Constants.En)]
    [HandlerParameter(true, "false", Name = "DrawSignalLine", NotOptimized = true)]
    public bool DrawSignalLine { get; set; }

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Math.Clamp(RSIperiod, 10, 30);
        double alpha = 2.0 / (1 + Math.Clamp(SF, 1, 60));
        bool signal = DrawSignalLine;
        var result = new double[source.Count];
        int changes = 0;
        double previous = double.NaN, gains = 0, losses = 0, rsi = 50;
        double main = 0, trail = 0, movement = 0, width = 0;
        int scale = 0;

        for (int i = 0; i < result.Length; i++)
        {
            double current = source[i];
            if (!double.IsFinite(current) || !double.IsFinite(previous))
            {
                previous = current;
                changes = scale = 0;
                gains = losses = 0;
                rsi = 50;
                result[i] = double.NaN;
                continue;
            }

            // Gains and losses share a power-of-two scale. Rescale only near
            // the limits of double, including after a long stretch of flat bars.
            double delta = current - previous;
            if (!double.IsFinite(delta))
            {
                gains = Math.ScaleB(gains, scale - 512);
                losses = Math.ScaleB(losses, scale - 512);
                scale = 512;
                delta = Math.ScaleB(current, -scale) - Math.ScaleB(previous, -scale);
            }
            else
            {
                if (delta != 0 && (scale != 0 || Math.Abs(delta) > 1e290 || Math.Abs(delta) < 1e-290))
                {
                    int power = Math.Max(Math.ILogB(Math.Abs(delta)),
                        gains + losses > 0 ? Math.ILogB(gains + losses) + scale : int.MinValue);
                    int next = power > 960 || power < -960 ? power : 0;
                    gains = Math.ScaleB(gains, scale - next);
                    losses = Math.ScaleB(losses, scale - next);
                    scale = next;
                }
                if (scale != 0) delta = Math.ScaleB(delta, -scale);
            }
            previous = current;

            // Sum the first N changes. Thereafter keep N times each Wilder
            // average. The common factor cancels when computing RSI.
            if (changes >= period)
            {
                // Keep both accumulators out of the subnormal range during
                // a long pause. Otherwise their decay eventually stalls.
                if (gains + losses is > 0 and < 1e-260 && scale > -2200)
                {
                    gains = Math.ScaleB(gains, 600);
                    losses = Math.ScaleB(losses, 600);
                    scale -= 600;
                }
                gains -= gains / period;
                losses -= losses / period;
            }
            if (delta > 0) gains += delta;
            else losses -= delta;
            if (++changes < period)
            {
                result[i] = double.NaN;
                continue;
            }
            if (changes == period || delta != 0)
                rsi = gains + losses == 0 ? 50 : 100 * (gains / (gains + losses));
            if (changes == period)
            {
                main = trail = rsi;
                result[i] = rsi;
                continue;
            }

            double prior = main;
            main = alpha == 1 ? rsi : main + alpha * (rsi - main);
            if (signal)
            {
                // Both EMAs have period 2*N - 1, hence weight 1/N.
                double step = Math.Abs(main - prior);
                if (changes == period + 1)
                    movement = width = step;
                else
                {
                    movement += (step - movement) / period;
                    width += (movement - width) / period;
                }
                double offset = 4.236 * width;
                if (main > trail)
                    trail = prior > trail ? Math.Max(trail, main - offset) : main - offset;
                else if (main < trail)
                    trail = prior < trail ? Math.Min(trail, main + offset) : main + offset;
            }
            result[i] = signal ? trail : main;
        }
        return result;
    }
}
