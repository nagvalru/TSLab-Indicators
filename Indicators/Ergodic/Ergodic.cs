using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ergodic Oscillator (±500 scale)", "Осциллятор Ergodic (шкала ±500)")]
[HelperName("Ergodic Oscillator (±500 scale)", Language = Constants.En)]
[HelperName("Осциллятор Ergodic (шкала ±500)", Language = Constants.Ru)]
[BlockDescription(nameof(Ergodic))]
[BlockHelperDescription(nameof(Ergodic), Constants.Ru)]
[BlockHelperDescription(nameof(Ergodic), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class Ergodic : IStreamHandler
{
    [HelperName("Output", Constants.En)]
    [HelperName("Результат", Constants.Ru)]
    [BlockDescription(nameof(Ergodic) + "." + nameof(output))]
    [BlockHelperDescription(nameof(Ergodic) + "." + nameof(output), Constants.Ru)]
    [BlockHelperDescription(nameof(Ergodic) + "." + nameof(output), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "2", Step = "1", EditorMin = "0", EditorMax = "2", NotOptimized = true)]
    public int output { get; set; } = 0;

    [HelperName("First EMA period", Constants.En)]
    [HelperName("Период первой EMA", Constants.Ru)]
    [BlockDescription(nameof(Ergodic) + "." + nameof(pq))]
    [BlockHelperDescription(nameof(Ergodic) + "." + nameof(pq), Constants.Ru)]
    [BlockHelperDescription(nameof(Ergodic) + "." + nameof(pq), Constants.En)]
    [HandlerParameter(true, "2", Min = "1", Max = "10", Step = "1", EditorMin = "1", EditorMax = "10")]
    public int pq { get; set; } = 2;

    [HelperName("Second EMA period", Constants.En)]
    [HelperName("Период второй EMA", Constants.Ru)]
    [BlockDescription(nameof(Ergodic) + "." + nameof(pr))]
    [BlockHelperDescription(nameof(Ergodic) + "." + nameof(pr), Constants.Ru)]
    [BlockHelperDescription(nameof(Ergodic) + "." + nameof(pr), Constants.En)]
    [HandlerParameter(true, "10", Min = "1", Max = "10", Step = "1", EditorMin = "1", EditorMax = "10")]
    public int pr { get; set; } = 10;

    [HelperName("Third EMA period", Constants.En)]
    [HelperName("Период третьей EMA", Constants.Ru)]
    [BlockDescription(nameof(Ergodic) + "." + nameof(ps))]
    [BlockHelperDescription(nameof(Ergodic) + "." + nameof(ps), Constants.Ru)]
    [BlockHelperDescription(nameof(Ergodic) + "." + nameof(ps), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "10", Step = "1", EditorMin = "1", EditorMax = "10")]
    public int ps { get; set; } = 5;

    [HelperName("Signal EMA period", Constants.En)]
    [HelperName("Период сигнальной EMA", Constants.Ru)]
    [BlockDescription(nameof(Ergodic) + "." + nameof(trigger))]
    [BlockHelperDescription(nameof(Ergodic) + "." + nameof(trigger), Constants.Ru)]
    [BlockHelperDescription(nameof(Ergodic) + "." + nameof(trigger), Constants.En)]
    [HandlerParameter(true, "3", Min = "1", Max = "10", Step = "1", EditorMin = "1", EditorMax = "10")]
    public int trigger { get; set; } = 3;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int mode = output;
        if (mode is < 0 or > 2) throw new ArgumentOutOfRangeException(nameof(output));
        double a = Alpha(pq, nameof(pq)), b = Alpha(pr, nameof(pr));
        double c = Alpha(ps, nameof(ps)), signalAlpha = Alpha(trigger, nameof(trigger));
        if (source.Count == 0) return Array.Empty<double>();
        var result = new double[source.Count];
        double previous = double.NaN, main = 0, signal = 0;
        Cascade signed = default, magnitude = default;
        int scale = 0;

        for (int i = 0; i < result.Length; ++i)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                result[i] = previous = double.NaN;
                continue;
            }
            if (!double.IsFinite(previous))
            {
                // Start each contiguous run with zero change and equal lines.
                previous = price;
                signed = magnitude = default;
                scale = 0;
                main = signal = 0;
                continue;
            }

            double change = price - previous;
            int units = 0;
            if (!double.IsFinite(change))
            {
                change = price * 0.5 - previous * 0.5;
                units = 1;
            }
            previous = price;

            // Both filters are linear. Common powers of two cancel in the
            // ratio and keep the tails of long flat runs away from underflow.
            if (change != 0 && (scale != 0 || Math.Abs(change) > 1e200 || Math.Abs(change) < 1e-200))
            {
                int power = Math.ILogB(Math.Abs(change)) + units;
                if (power - scale > 800 || (power - scale < -800 && (magnitude.Last == 0 || (a == 1 && b == 1 && c == 1))))
                {
                    signed.Rescale(scale - power);
                    magnitude.Rescale(scale - power);
                    scale = power;
                }
                change = Math.ScaleB(change, units - scale);
            }
            if (magnitude.Last is > 0 and < 1e-200 && Math.Abs(change) < 1e-200)
            {
                signed.Rescale(512);
                magnitude.Rescale(512);
                change = Math.ScaleB(change, 512);
                scale -= 512;
            }

            int before = main.CompareTo(signal);
            double net = signed.Push(change, a, b, c);
            double total = magnitude.Push(Math.Abs(change), a, b, c);
            // FX Sniper uses 500, not the 100 of the classic TSI.
            main = total == 0 ? 0 : 500 * Math.Clamp(net / total, -1, 1);
            signal = Ema(signal, main, signalAlpha);
            int after = main.CompareTo(signal);
            result[i] = mode switch
            {
                0 => main,
                1 => signal,
                _ => before * after < 0 ? after : 0
            };
        }
        return result;
    }

    private static double Alpha(int length, string parameter)
    {
        if (length is < 1 or > 10) throw new ArgumentOutOfRangeException(parameter);
        return 2.0 / (length + 1);
    }

    // EMA(1) must be an exact identity. Even one rounding bit between equal
    // lines can otherwise create a crossover on the next bar.
    private static double Ema(double last, double sample, double alpha) =>
        alpha == 1 ? sample : last + alpha * (sample - last);

    private struct Cascade
    {
        private double first, second;
        public double Last { get; private set; }

        public double Push(double value, double a, double b, double c)
        {
            first = Ema(first, value, a);
            second = Ema(second, first, b);
            Last = Ema(Last, second, c);
            return Last;
        }

        public void Rescale(int power)
        {
            first = Math.ScaleB(first, power);
            second = Math.ScaleB(second, power);
            Last = Math.ScaleB(Last, power);
        }
    }
}
