using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("RSI Adaptive MACD", "Адаптивная MACD по RSI")]
[HelperName("RSI Adaptive MACD", Language = Constants.En)]
[HelperName("Адаптивная MACD по RSI", Language = Constants.Ru)]
[BlockDescription(nameof(MacdRsiAdaptive))]
[BlockHelperDescription(nameof(MacdRsiAdaptive), Constants.Ru)]
[BlockHelperDescription(nameof(MacdRsiAdaptive), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class MacdRsiAdaptive : IStreamHandler
{
    [HelperName("RSI period for the first average", Constants.En)]
    [HelperName("Период RSI первой средней", Constants.Ru)]
    [BlockDescription(nameof(MacdRsiAdaptive) + "." + nameof(RSIperiod1))]
    [BlockHelperDescription(nameof(MacdRsiAdaptive) + "." + nameof(RSIperiod1), Constants.Ru)]
    [BlockHelperDescription(nameof(MacdRsiAdaptive) + "." + nameof(RSIperiod1), Constants.En)]
    [HandlerParameter(true, "14", Min = "1", Max = "30", Step = "1", EditorMin = "1", Name = "RSIperiod1")]
    public int RSIperiod1 { get; set; } = 14;

    [HelperName("Speed of the first average", Constants.En)]
    [HelperName("Скорость первой средней", Constants.Ru)]
    [BlockDescription(nameof(MacdRsiAdaptive) + "." + nameof(Speed1))]
    [BlockHelperDescription(nameof(MacdRsiAdaptive) + "." + nameof(Speed1), Constants.Ru)]
    [BlockHelperDescription(nameof(MacdRsiAdaptive) + "." + nameof(Speed1), Constants.En)]
    [HandlerParameter(true, "1.2", Min = "0.1", Max = "5", Step = "0.1", EditorMin = "0.1", EditorMax = "5", NumberDecimalDigits = 1, Name = "Speed1")]
    public double Speed1 { get; set; } = 1.2;

    [HelperName("RSI period for the second average", Constants.En)]
    [HelperName("Период RSI второй средней", Constants.Ru)]
    [BlockDescription(nameof(MacdRsiAdaptive) + "." + nameof(RSIperiod2))]
    [BlockHelperDescription(nameof(MacdRsiAdaptive) + "." + nameof(RSIperiod2), Constants.Ru)]
    [BlockHelperDescription(nameof(MacdRsiAdaptive) + "." + nameof(RSIperiod2), Constants.En)]
    [HandlerParameter(true, "34", Min = "1", Max = "34", Step = "1", EditorMin = "1", Name = "RSIperiod2")]
    public int RSIperiod2 { get; set; } = 34;

    [HelperName("Speed of the second average", Constants.En)]
    [HelperName("Скорость второй средней", Constants.Ru)]
    [BlockDescription(nameof(MacdRsiAdaptive) + "." + nameof(Speed2))]
    [BlockHelperDescription(nameof(MacdRsiAdaptive) + "." + nameof(Speed2), Constants.Ru)]
    [BlockHelperDescription(nameof(MacdRsiAdaptive) + "." + nameof(Speed2), Constants.En)]
    [HandlerParameter(true, "0.8", Min = "0.1", Max = "5", Step = "0.1", EditorMin = "0.1", EditorMax = "5", NumberDecimalDigits = 1, Name = "Speed2")]
    public double Speed2 { get; set; } = 0.8;

    [HelperName("Signal period", Constants.En)]
    [HelperName("Период сигнальной линии", Constants.Ru)]
    [BlockDescription(nameof(MacdRsiAdaptive) + "." + nameof(SignalPeriod))]
    [BlockHelperDescription(nameof(MacdRsiAdaptive) + "." + nameof(SignalPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(MacdRsiAdaptive) + "." + nameof(SignalPeriod), Constants.En)]
    [HandlerParameter(true, "9", Min = "3", Max = "15", Step = "1", EditorMin = "1", Name = "SignalPeriod")]
    public int SignalPeriod { get; set; } = 9;

    [HelperName("Signal method", Constants.En)]
    [HelperName("Расчёт сигнальной линии", Constants.Ru)]
    [BlockDescription(nameof(MacdRsiAdaptive) + "." + nameof(SignalMethod))]
    [BlockHelperDescription(nameof(MacdRsiAdaptive) + "." + nameof(SignalMethod), Constants.Ru)]
    [BlockHelperDescription(nameof(MacdRsiAdaptive) + "." + nameof(SignalMethod), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "1", Step = "1", EditorMin = "0", EditorMax = "1", Name = "SignalMethod")]
    public int SignalMethod { get; set; }

    [HelperName("Output", Constants.En)]
    [HelperName("Выход", Constants.Ru)]
    [BlockDescription(nameof(MacdRsiAdaptive) + "." + nameof(Output))]
    [BlockHelperDescription(nameof(MacdRsiAdaptive) + "." + nameof(Output), Constants.Ru)]
    [BlockHelperDescription(nameof(MacdRsiAdaptive) + "." + nameof(Output), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "1", Step = "1", EditorMin = "0", EditorMax = "1", NotOptimized = true, Name = "Output")]
    public int Output { get; set; }

    // Store price - average. Subtracting the two lags removes the common
    // price level before rounding, even for prices with a large offset.
    private struct RsiLag(int period, double speed)
    {
        private readonly double alpha = 2.0 / (period + 1.0);
        private readonly double decay = (period - 1.0) / (period + 1.0);
        private double up, down, lag;

        public double Next(double change, int age)
        {
            // Series.RSI starts its two EMAs at zero. During warm-up the
            // price average follows the source, but RSI is already updating.
            up = decay * up + alpha * Math.Max(change, 0);
            down = decay * down + alpha * Math.Max(-change, 0);
            if (age < period) return 0;

            // |RSI/100 - 1/2| = |up - down| / (2 * (up + down)).
            // Equal gains and losses have zero weight, including a flat run.
            double total = up + down;
            double fraction = total == 0 ? 0 : Math.Abs(up - down) / total;
            double weight = Math.Min(1, (0.5 * speed) * fraction);
            lag = (1 - weight) * (lag + change);
            return lag;
        }
    }

    private static double Speed(double value, string name)
    {
        if (!double.IsFinite(value) || value < 0.1 - 1e-12 || value > 5 + 1e-12)
            throw new ArgumentOutOfRangeException(name);
        // Remove only the tiny drift caused by repeated 0.1 steps.
        double nearest = Math.Round(value, 1);
        return Math.Abs(nearest - value) < 1e-12 ? nearest : value;
    }

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n1 = RSIperiod1, n2 = RSIperiod2, period = SignalPeriod;
        if (n1 < 1) throw new ArgumentOutOfRangeException(nameof(RSIperiod1));
        if (n2 < 1) throw new ArgumentOutOfRangeException(nameof(RSIperiod2));
        if (period < 1) throw new ArgumentOutOfRangeException(nameof(SignalPeriod));
        if (SignalMethod is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(SignalMethod));
        if (Output is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(Output));
        double speed1 = Speed(Speed1, nameof(Speed1)), speed2 = Speed(Speed2, nameof(Speed2));
        bool signal = Output == 1;
        int delay = SignalMethod == 1 ? period : 0;
        var result = new double[source.Count];
        double[] window = signal ? new double[Math.Min(period, source.Count)] : [];
        var first = new RsiLag(n1, speed1);
        var second = new RsiLag(n2, speed2);
        double previous = 0, sum = 0, correction = 0;
        int age = 0, slot = 0;
        for (int i = 0; i < result.Length; i++)
        {
            double price = source[i] * 0.0625; // Headroom for opposite extremes.
            if (!double.IsFinite(price))
            {
                result[i] = double.NaN;
                age = slot = 0;
                first = new RsiLag(n1, speed1);
                second = new RsiLag(n2, speed2);
                sum = correction = 0;
                continue;
            }

            double change = age == 0 ? 0 : price - previous;
            previous = price;
            double macd = second.Next(change, age) - first.Next(change, age);
            if (signal)
            {
                // Add each sample divided by N to keep even long sums in range.
                // No value from before a gap can leave the window after a reset.
                if (age >= period) Add(-window[slot]);
                window[slot] = macd / period;
                Add(window[slot]);
                if (++slot == period) slot = 0;

                // Mode 1 delays the SMA by its period. Invalidate any pending
                // writes across gaps and never fill the prefix with later data.
                if (age < delay) result[i] = 0;
                if (delay < result.Length - i)
                    result[i + delay] = 16 * (sum + correction) * ((double)period / Math.Min(age + 1, period));
            }
            else result[i] = macd * 16;
            age++;
        }
        return result;

        void Add(double value)
        {
            double total = sum + value;
            correction += Math.Abs(sum) >= Math.Abs(value)
                ? (sum - total) + value
                : (value - total) + sum;
            sum = total;
        }
    }
}
