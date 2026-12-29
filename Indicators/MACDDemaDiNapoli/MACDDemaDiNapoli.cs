using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("DiNapoli MACD", "MACD ДиНаполи")]
[HelperName("DiNapoli MACD", Language = Constants.En)]
[HelperName("MACD ДиНаполи", Language = Constants.Ru)]
[BlockDescription(nameof(MACDDemaDiNapoli))]
[BlockHelperDescription(nameof(MACDDemaDiNapoli), Constants.Ru)]
[BlockHelperDescription(nameof(MACDDemaDiNapoli), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class MACDDemaDiNapoli : IStreamHandler
{
    [HelperName("Fast EMA period", Constants.En)]
    [HelperName("Период быстрой EMA", Constants.Ru)]
    [BlockDescription(nameof(MACDDemaDiNapoli) + "." + nameof(FastEMA))]
    [BlockHelperDescription(nameof(MACDDemaDiNapoli) + "." + nameof(FastEMA), Constants.Ru)]
    [BlockHelperDescription(nameof(MACDDemaDiNapoli) + "." + nameof(FastEMA), Constants.En)]
    [HandlerParameter(true, "8.3896", Min = "3", Max = "20", Step = "1", EditorMin = "1", NumberDecimalDigits = 4, Name = "FastEMA")]
    public double FastEMA { get; set; } = 8.3896;

    [HelperName("Slow EMA period", Constants.En)]
    [HelperName("Период медленной EMA", Constants.Ru)]
    [BlockDescription(nameof(MACDDemaDiNapoli) + "." + nameof(SlowEMA))]
    [BlockHelperDescription(nameof(MACDDemaDiNapoli) + "." + nameof(SlowEMA), Constants.Ru)]
    [BlockHelperDescription(nameof(MACDDemaDiNapoli) + "." + nameof(SlowEMA), Constants.En)]
    [HandlerParameter(true, "17.5185", Min = "3", Max = "20", Step = "1", EditorMin = "1", NumberDecimalDigits = 4, Name = "SlowEMA")]
    public double SlowEMA { get; set; } = 17.5185;

    [HelperName("Signal period", Constants.En)]
    [HelperName("Период сигнальной линии", Constants.Ru)]
    [BlockDescription(nameof(MACDDemaDiNapoli) + "." + nameof(SignalEMA))]
    [BlockHelperDescription(nameof(MACDDemaDiNapoli) + "." + nameof(SignalEMA), Constants.Ru)]
    [BlockHelperDescription(nameof(MACDDemaDiNapoli) + "." + nameof(SignalEMA), Constants.En)]
    [HandlerParameter(true, "9.0503", Min = "3", Max = "20", Step = "1", EditorMin = "1", NumberDecimalDigits = 4, Name = "SignalEMA")]
    public double SignalEMA { get; set; } = 9.0503;

    [HelperName("Output", Constants.En)]
    [HelperName("Выход", Constants.Ru)]
    [BlockDescription(nameof(MACDDemaDiNapoli) + "." + nameof(Output))]
    [BlockHelperDescription(nameof(MACDDemaDiNapoli) + "." + nameof(Output), Constants.Ru)]
    [BlockHelperDescription(nameof(MACDDemaDiNapoli) + "." + nameof(Output), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "4", Step = "1", EditorMin = "0", EditorMax = "4", NotOptimized = true, Name = "Output")]
    public int Output { get; set; }

    private static double Period(double n, string name)
    {
        if (!double.IsFinite(n) || n < 1) throw new ArgumentOutOfRangeException(name);
        // Keep the editor's four digits when a control changes by a whole step.
        double rounded = Math.Round(n, 4);
        return Math.Abs(rounded - n) <= 8e-15 * n ? rounded : n;
    }

    private struct Filter(double n)
    {
        private readonly double weight = 2 / (n + 1);
        private readonly double decay = (n - 1) / (n + 1);
        private double value;

        public double Next(double x)
        {
            value = weight * x + decay * value;
            return value;
        }
    }

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        double fast = Period(FastEMA, nameof(FastEMA));
        double slow = Period(SlowEMA, nameof(SlowEMA));
        double period = Period(SignalEMA, nameof(SignalEMA));
        int mode = Output;
        if (mode is < 0 or > 4) throw new ArgumentOutOfRangeException(nameof(Output));

        var result = new double[source.Count];
        if (mode is 2 or 3)
        {
            double alpha = 2 / ((mode == 2 ? fast : slow) + 1);
            double average = double.NaN;
            for (int i = 0; i < result.Length; i++)
            {
                double x = source[i];
                if (!double.IsFinite(x)) average = double.NaN;
                else if (double.IsNaN(average) || alpha == 1) average = x;
                else if (double.IsFinite(x - average)) average += alpha * (x - average);
                else average = alpha * x + (1 - alpha) * average;
                result[i] = average;
            }
            return result;
        }

        // For EMAs seeded at the first price, MACD equals (slow-fast)/2
        // times the two EMAs in series applied to changes in price.
        // MACD minus its signal has one more difference and one more EMA,
        // with a positive factor (period-1)/2 for period > 1. This keeps
        // the sign even when subtracting the rounded lines would lose it.
        double first = Math.Min(fast, slow), second = Math.Max(fast, slow);
        var a = new Filter(first);
        var b = new Filter(second);
        var signal = new Filter(period);
        var scaleA = new Filter(first);
        var scaleB = new Filter(second);
        var scaleSignal = new Filter(period);
        double previous = double.NaN, slope = 0;
        for (int i = 0; i < result.Length; i++)
        {
            double price = source[i] * 0.125; // Leave room for two differences.
            if (!double.IsFinite(price))
            {
                result[i] = previous = double.NaN;
                continue;
            }
            if (double.IsNaN(previous))
            {
                a = scaleA = new Filter(first);
                b = scaleB = new Filter(second);
                signal = scaleSignal = new Filter(period);
                previous = price;
                slope = 0;
                continue;
            }
            double delta = price - previous;
            previous = price;
            if (mode == 4)
            {
                if (period == 1 || fast == slow) continue;
                double change = delta - slope;
                slope = delta;
                double gap = signal.Next(b.Next(a.Next(change)));
                // Bound roundoff at cancellation relative to the filtered
                // magnitudes, without imposing a fixed price threshold.
                double scale = scaleSignal.Next(scaleB.Next(scaleA.Next(Math.Abs(change))));
                const double tolerance = 64 * 2.2204460492503131e-16;
                if (Math.Abs(gap) > tolerance * scale)
                    result[i] = Math.Sign(slow - fast) * Math.Sign(gap);
                continue;
            }
            double diff = b.Next(a.Next(delta));
            result[i] = (mode == 0 ? diff : signal.Next(diff)) * ((slow - fast) * 0.5) * 8;
        }
        return result;
    }
}
