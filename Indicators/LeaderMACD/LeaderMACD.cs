using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("MACD Leader", "Опережающая линия MACD")]
[HelperName("MACD Leader", Language = Constants.En)]
[HelperName("Опережающая линия MACD", Language = Constants.Ru)]
[BlockDescription(nameof(LeaderMACD))]
[BlockHelperDescription(nameof(LeaderMACD), Constants.Ru)]
[BlockHelperDescription(nameof(LeaderMACD), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class LeaderMACD : IStreamHandler
{
    [HelperName("Fast DEMA period", Constants.En)]
    [HelperName("Период быстрой DEMA", Constants.Ru)]
    [BlockDescription(nameof(LeaderMACD) + "." + nameof(FastEMA))]
    [BlockHelperDescription(nameof(LeaderMACD) + "." + nameof(FastEMA), Constants.Ru)]
    [BlockHelperDescription(nameof(LeaderMACD) + "." + nameof(FastEMA), Constants.En)]
    [HandlerParameter(true, "12", Min = "3", Max = "20", Step = "1", EditorMin = "1", Name = "FastEMA")]
    public int FastEMA { get; set; } = 12;

    [HelperName("Slow DEMA period", Constants.En)]
    [HelperName("Период медленной DEMA", Constants.Ru)]
    [BlockDescription(nameof(LeaderMACD) + "." + nameof(SlowEMA))]
    [BlockHelperDescription(nameof(LeaderMACD) + "." + nameof(SlowEMA), Constants.Ru)]
    [BlockHelperDescription(nameof(LeaderMACD) + "." + nameof(SlowEMA), Constants.En)]
    [HandlerParameter(true, "26", Min = "3", Max = "26", Step = "1", EditorMin = "1", Name = "SlowEMA")]
    public int SlowEMA { get; set; } = 26;

    [HelperName("Signal period", Constants.En)]
    [HelperName("Период сигнальной линии", Constants.Ru)]
    [BlockDescription(nameof(LeaderMACD) + "." + nameof(SignalEMA))]
    [BlockHelperDescription(nameof(LeaderMACD) + "." + nameof(SignalEMA), Constants.Ru)]
    [BlockHelperDescription(nameof(LeaderMACD) + "." + nameof(SignalEMA), Constants.En)]
    [HandlerParameter(true, "9", Min = "3", Max = "20", Step = "1", EditorMin = "1", Name = "SignalEMA")]
    public int SignalEMA { get; set; } = 9;

    [HelperName("Output", Constants.En)]
    [HelperName("Выход", Constants.Ru)]
    [BlockDescription(nameof(LeaderMACD) + "." + nameof(Output))]
    [BlockHelperDescription(nameof(LeaderMACD) + "." + nameof(Output), Constants.Ru)]
    [BlockHelperDescription(nameof(LeaderMACD) + "." + nameof(Output), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "2", Step = "1", EditorMin = "0", EditorMax = "2", NotOptimized = true, Name = "Output")]
    public int Output { get; set; }

    // If E is an EMA, price - DEMA(price) = (1 - E)^2 applied to price.
    // Each (1 - E) is a first difference followed by a decaying sum.
    // Take both differences first. This avoids subtracting two large, nearly
    // equal prices and creating false crossings on a constant slope.
    private struct Lag(int period)
    {
        private readonly double decay = (period - 1.0) / (period + 1.0);
        private double first;
        private double second;

        public double Next(double changeOfSlope)
        {
            first = decay * (first + changeOfSlope);
            second = decay * (second + first);
            return second;
        }
    }

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int fast = FastEMA, slow = SlowEMA, period = SignalEMA, mode = Output;
        if (fast < 1) throw new ArgumentOutOfRangeException(nameof(FastEMA));
        if (slow < 1) throw new ArgumentOutOfRangeException(nameof(SlowEMA));
        if (period < 1) throw new ArgumentOutOfRangeException(nameof(SignalEMA));
        if (mode is < 0 or > 2) throw new ArgumentOutOfRangeException(nameof(Output));

        var result = new double[source.Count];
        var shortLag = new Lag(fast);
        var longLag = new Lag(slow);
        double previous = double.NaN, slope = 0, signal = 0, scale = 0;
        int lastSign = 0;
        double alpha = 2.0 / (period + 1.0);
        for (int i = 0; i < result.Length; i++)
        {
            // Reserve headroom for differences even at the ends of the double range.
            double price = source[i] * 0.0625;
            if (!double.IsFinite(price))
            {
                result[i] = previous = double.NaN;
                continue;
            }
            if (double.IsNaN(previous))
            {
                // Both EMAs start at the first valid price of each segment.
                shortLag = new Lag(fast);
                longLag = new Lag(slow);
                slope = signal = scale = 0;
                lastSign = 0;
                previous = price;
                continue;
            }
            double delta = price - previous;
            double change = delta - slope;
            slope = delta;
            previous = price;
            double a = longLag.Next(change), b = shortLag.Next(change);
            double leader = a - b;
            double prior = signal;
            signal = period == 1 ? leader : alpha * leader + (1 - alpha) * prior;
            if (mode != 2)
            {
                result[i] = 16 * (mode == 0 ? leader : leader - signal);
                continue;
            }

            // Leader minus the histogram is the signal EMA. At an exact touch
            // cancellation can leave a few rounding bits. Compare only the sign
            // against a relative error allowance based on the two filtered lags.
            // Never round the line or histogram, or impose a fixed price cutoff.
            scale = alpha * (Math.Abs(a) + Math.Abs(b)) + (1 - alpha) * scale;
            const double tolerance = 64 * 2.2204460492503131e-16;
            int sign = Math.Abs(signal) <= tolerance * scale ? 0 : Math.Sign(signal);
            result[i] = lastSign * sign < 0 ? sign : 0;
            lastSign = sign;
        }
        return result;
    }
}
