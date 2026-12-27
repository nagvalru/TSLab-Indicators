using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Volatility Reset Moving Average", "Скользящая средняя со сбросом периода по волатильности")]
[HelperName("Volatility Reset Moving Average", Language = Constants.En)]
[HelperName("Скользящая средняя со сбросом периода по волатильности", Language = Constants.Ru)]
[BlockDescription(nameof(VolatilityMA))]
[BlockHelperDescription(nameof(VolatilityMA), Constants.Ru)]
[BlockHelperDescription(nameof(VolatilityMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class VolatilityMA : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Volatility period", Constants.En)]
    [HelperName("Период оценки волатильности", Constants.Ru)]
    [BlockDescription(nameof(VolatilityMA) + "." + nameof(Lookback))]
    [BlockHelperDescription(nameof(VolatilityMA) + "." + nameof(Lookback), Constants.Ru)]
    [BlockHelperDescription(nameof(VolatilityMA) + "." + nameof(Lookback), Constants.En)]
    [HandlerParameter(true, "100", Min = "10", Max = "200", Step = "5", EditorMin = "10", EditorMax = "200", Name = "Lookback", NotOptimized = false)]
    public int Lookback { get; set; } = 100;

    [HelperName("Period after reset", Constants.En)]
    [HelperName("Период после сброса", Constants.Ru)]
    [BlockDescription(nameof(VolatilityMA) + "." + nameof(InitialPeriod))]
    [BlockHelperDescription(nameof(VolatilityMA) + "." + nameof(InitialPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(VolatilityMA) + "." + nameof(InitialPeriod), Constants.En)]
    [HandlerParameter(true, "1", Min = "1", Max = "15", Step = "1", EditorMin = "1", EditorMax = "15", Name = "InitialPeriod", NotOptimized = false)]
    public int InitialPeriod { get; set; } = 1;

    [HelperName("Threshold", Constants.En)]
    [HelperName("Порог", Constants.Ru)]
    [BlockDescription(nameof(VolatilityMA) + "." + nameof(Barrier))]
    [BlockHelperDescription(nameof(VolatilityMA) + "." + nameof(Barrier), Constants.Ru)]
    [BlockHelperDescription(nameof(VolatilityMA) + "." + nameof(Barrier), Constants.En)]
    [HandlerParameter(true, "2", Min = "1", Max = "3", Step = "0.5", EditorMin = "1", EditorMax = "3", Name = "Barrier", NotOptimized = false)]
    public double Barrier { get; set; } = 2;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Count == 0) return Array.Empty<double>();
        int window = Math.Clamp(Lookback, 10, 200);
        int initial = Math.Clamp(InitialPeriod, 1, 15);
        double threshold = double.IsFinite(Barrier) ? Math.Clamp(Barrier, 1, 3) : 2;
        var output = new double[source.Count];
        var changes = new double[window];
        int start = 0, index = 0, used = 0, count = 0;
        double average = 0, error = 0;

        for (int i = 0; i < source.Count; i++)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                output[i] = double.NaN;
                start = i + 1;
                index = used = count = 0;
                continue;
            }

            if (i == start)
            {
                Include(price);
                output[i] = average;
                continue;
            }

            // The original uses the current price in the denominator.
            // A zero price still belongs in the average, but the change
            // ending there cannot be used to measure volatility.
            double change = price == 0 ? double.NaN : (price - source[i - 1]) / price;
            if (price != 0 && !double.IsFinite(change)) change = 1 - source[i - 1] / price;
            changes[index] = change;
            if (++index == window) index = 0;
            if (used < window) used++;

            if (double.IsFinite(change) && change != 0 && Exceeds(changes, used, change, threshold))
            {
                count = 0;
                for (int j = Math.Max(start, i - initial + 1); j < i; j++) Include(source[j]);
            }
            Include(price);
            output[i] = average;
        }
        return output;

        // Between resets the window grows by one. Do not rescan the entire trend.
        void Include(double value)
        {
            if (++count == 1)
            {
                average = value;
                error = 0;
                return;
            }
            double delta = value - average;
            double offset = (double.IsFinite(delta) ? delta / count : value / count - average / count) - error;
            double next = average + offset;
            error = (next - average) - offset;
            average = next;
        }
    }

    private static bool Exceeds(double[] changes, int used, double current, double threshold)
    {
        // Population deviation of the last changes, including this bar.
        // Scale the window before squaring to handle very small or large inputs.
        double scale = 0;
        for (int j = 0; j < used; j++)
            if (double.IsFinite(changes[j])) scale = Math.Max(scale, Math.Abs(changes[j]));
        double sum = 0;
        int n = 0;
        for (int j = 0; j < used; j++)
        {
            if (!double.IsFinite(changes[j])) continue;
            sum += changes[j] / scale;
            n++;
        }
        double mean = sum / n;
        double squares = 0;
        for (int j = 0; j < used; j++)
        {
            if (!double.IsFinite(changes[j])) continue;
            double d = changes[j] / scale - mean;
            squares += d * d;
        }
        // Strict comparison also covers zero deviation without dividing by it.
        double value = Math.Abs(current) / scale;
        double limit = threshold * Math.Sqrt(squares / n);
        if (Math.Abs(value - limit) > 1e-13) return value > limit;

        // A rounding error at equality would change the entire run until the
        // next reset. Resolve close calls by comparing squared quantities.
        decimal total = 0, sumOfSquares = 0;
        for (int j = 0; j < used; j++)
        {
            if (!double.IsFinite(changes[j])) continue;
            decimal r = (decimal)(changes[j] / scale);
            total += r;
            sumOfSquares += r * r;
        }
        decimal lhs = (decimal)value * n;
        decimal barrier = (decimal)threshold;
        return lhs * lhs > barrier * barrier * (n * sumOfSquares - total * total);
    }
}
