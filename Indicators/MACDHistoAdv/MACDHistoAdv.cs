using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("DEMA MACD Histogram", "Гистограмма MACD на DEMA")]
[HelperName("DEMA MACD Histogram", Language = Constants.En)]
[HelperName("Гистограмма MACD на DEMA", Language = Constants.Ru)]
[BlockDescription(nameof(MACDHistoAdv))]
[BlockHelperDescription(nameof(MACDHistoAdv), Constants.Ru)]
[BlockHelperDescription(nameof(MACDHistoAdv), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class MACDHistoAdv : IStreamHandler
{
    [HelperName("Fast DEMA period", Constants.En)]
    [HelperName("Период быстрой DEMA", Constants.Ru)]
    [BlockDescription(nameof(MACDHistoAdv) + "." + nameof(EMAfp))]
    [BlockHelperDescription(nameof(MACDHistoAdv) + "." + nameof(EMAfp), Constants.Ru)]
    [BlockHelperDescription(nameof(MACDHistoAdv) + "." + nameof(EMAfp), Constants.En)]
    [HandlerParameter(true, "12", Min = "5", Max = "120", Step = "1", EditorMin = "1", Name = "EMAfp")]
    public int EMAfp { get; set; } = 12;

    [HelperName("Slow DEMA period", Constants.En)]
    [HelperName("Период медленной DEMA", Constants.Ru)]
    [BlockDescription(nameof(MACDHistoAdv) + "." + nameof(EMAsp))]
    [BlockHelperDescription(nameof(MACDHistoAdv) + "." + nameof(EMAsp), Constants.Ru)]
    [BlockHelperDescription(nameof(MACDHistoAdv) + "." + nameof(EMAsp), Constants.En)]
    [HandlerParameter(true, "26", Min = "20", Max = "200", Step = "1", EditorMin = "1", Name = "EMAsp")]
    public int EMAsp { get; set; } = 26;

    [HelperName("Signal period", Constants.En)]
    [HelperName("Период сигнальной линии", Constants.Ru)]
    [BlockDescription(nameof(MACDHistoAdv) + "." + nameof(EMAsignal))]
    [BlockHelperDescription(nameof(MACDHistoAdv) + "." + nameof(EMAsignal), Constants.Ru)]
    [BlockHelperDescription(nameof(MACDHistoAdv) + "." + nameof(EMAsignal), Constants.En)]
    [HandlerParameter(true, "9", Min = "5", Max = "100", Step = "1", EditorMin = "1", Name = "EMAsignal")]
    public int EMAsignal { get; set; } = 9;

    [HelperName("Filter period", Constants.En)]
    [HelperName("Период фильтра", Constants.Ru)]
    [BlockDescription(nameof(MACDHistoAdv) + "." + nameof(EMANoiseFilter))]
    [BlockHelperDescription(nameof(MACDHistoAdv) + "." + nameof(EMANoiseFilter), Constants.Ru)]
    [BlockHelperDescription(nameof(MACDHistoAdv) + "." + nameof(EMANoiseFilter), Constants.En)]
    [HandlerParameter(true, "5", Min = "5", Max = "100", Step = "1", EditorMin = "1", Name = "EMANoiseFilter")]
    public int EMANoiseFilter { get; set; } = 5;

    [HelperName("Red bars", Constants.En)]
    [HelperName("Красные столбцы", Constants.Ru)]
    [BlockDescription(nameof(MACDHistoAdv) + "." + nameof(RedHistogram))]
    [BlockHelperDescription(nameof(MACDHistoAdv) + "." + nameof(RedHistogram), Constants.Ru)]
    [BlockHelperDescription(nameof(MACDHistoAdv) + "." + nameof(RedHistogram), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "RedHistogram")]
    public bool RedHistogram { get; set; }

    // Price - DEMA(price) = (1 - EMA)^2 applied to price. Each factor is
    // a first difference followed by a decaying sum. Taking the two
    // differences first avoids cancellation of almost equal prices on ramps.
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

    // Subtracting the signal DEMA is another pair of (1 - EMA)
    // operations, this time on the small difference between the two lags.
    private struct Residual(int period)
    {
        private readonly double alpha = 2.0 / (period + 1.0);
        private readonly double decay = (period - 1.0) / (period + 1.0);
        private double mean;

        public double Next(double x)
        {
            double residual = decay * (x - mean);
            mean = alpha * x + decay * mean;
            return residual;
        }
    }

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int fast = EMAfp, slow = EMAsp, signal = EMAsignal, filter = EMANoiseFilter;
        if (fast < 1) throw new ArgumentOutOfRangeException(nameof(EMAfp));
        if (slow < 1) throw new ArgumentOutOfRangeException(nameof(EMAsp));
        if (signal < 1) throw new ArgumentOutOfRangeException(nameof(EMAsignal));
        if (filter < 1) throw new ArgumentOutOfRangeException(nameof(EMANoiseFilter));

        bool red = RedHistogram;
        double alpha = 2.0 / (filter + 1.0);
        double decay = (filter - 1.0) / (filter + 1.0);
        var result = new double[source.Count];
        var shortLag = new Lag(fast);
        var longLag = new Lag(slow);
        var first = new Residual(signal);
        var second = new Residual(signal);
        double previous = double.NaN, slope = 0, average = 0;
        for (int i = 0; i < result.Length; i++)
        {
            double price = source[i] * 0.03125; // Headroom for intermediate differences.
            if (!double.IsFinite(price))
            {
                result[i] = previous = double.NaN;
                continue;
            }
            if (double.IsNaN(previous))
            {
                // Both price EMAs start at this price, with zero initial
                // slope. The MACD, signal, histogram and filter start at zero.
                previous = price;
                slope = average = 0;
                shortLag = new Lag(fast);
                longLag = new Lag(slow);
                first = new Residual(signal);
                second = new Residual(signal);
                continue;
            }

            double delta = price - previous;
            double change = delta - slope;
            slope = delta;
            previous = price;
            double line = longLag.Next(change) - shortLag.Next(change);
            double histogram = second.Next(first.Next(line));

            // For a period > 1, H - EMA(H) has the sign of H - prior EMA(H).
            // Equal values belong to the non-red output. Allow a few rounding
            // bits at a touch without changing the height or rounding tiny bars.
            const double tolerance = 64 * 2.2204460492503131e-16;
            double scale = Math.Max(Math.Abs(average), Math.Abs(histogram));
            bool below = filter != 1 && average - histogram > tolerance * scale;
            average = alpha * histogram + decay * average;
            if (red == below) result[i] = 32 * histogram;
        }
        return result;
    }
}
