using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Fractal Simple Moving Average (FRASMA)", "Фрактальная средняя FRASMA")]
[HelperName("Fractal Simple Moving Average (FRASMA)", Language = Constants.En)]
[HelperName("Фрактальная средняя FRASMA", Language = Constants.Ru)]
[BlockDescription(nameof(FractalAdaptiveSma))]
[BlockHelperDescription(nameof(FractalAdaptiveSma), Constants.Ru)]
[BlockHelperDescription(nameof(FractalAdaptiveSma), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FractalAdaptiveSma : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Base period", Constants.En)]
    [HelperName("Базовый период", Constants.Ru)]
    [BlockDescription(nameof(FractalAdaptiveSma) + "." + nameof(normal_speed))]
    [BlockHelperDescription(nameof(FractalAdaptiveSma) + "." + nameof(normal_speed), Constants.Ru)]
    [BlockHelperDescription(nameof(FractalAdaptiveSma) + "." + nameof(normal_speed), Constants.En)]
    [HandlerParameter(true, "20", Min = "10", Max = "30", Step = "1", Name = "normal_speed", NotOptimized = false)]
    public int normal_speed { get; set; } = 20;

    [HelperName("Lookback period", Constants.En)]
    [HelperName("Период оценки", Constants.Ru)]
    [BlockDescription(nameof(FractalAdaptiveSma) + "." + nameof(SMAperiod))]
    [BlockHelperDescription(nameof(FractalAdaptiveSma) + "." + nameof(SMAperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(FractalAdaptiveSma) + "." + nameof(SMAperiod), Constants.En)]
    [HandlerParameter(true, "30", Min = "10", Max = "50", Step = "1", Name = "SMAperiod", NotOptimized = false)]
    public int SMAperiod { get; set; } = 30;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Math.Clamp(SMAperiod, 10, 50);
        int speed = Math.Clamp(normal_speed, 10, 30);
        int count = source.Count;
        var periods = new double[count];
        if (count <= n) return periods;

        double dxSquared = 1.0 / (n * n);
        double denominator = Math.Log(2 * (n - 1));
        ReadOnlySpan<double> prices = source as double[] ?? source.ToArray();
        int lastGap = -1;
        for (int i = 0; i < count; i++)
        {
            if (!double.IsFinite(prices[i])) lastGap = i;
            // Keep the original N leading zeros. The first window is [1..N].
            if (i < n) continue;
            if (i - lastGap < n)
            {
                periods[i] = double.NaN;
                continue;
            }

            var window = prices.Slice(i + 1 - n, n);
            double low = window[0], high = low;
            foreach (double value in window)
            {
                low = Math.Min(low, value);
                high = Math.Max(high, value);
            }

            // Scale before subtracting opposite extremes if the range overflows.
            double scale = double.IsFinite(high - low) ? 1 : 0.5;
            double range = high * scale - low * scale;
            double dimension = 0;
            if (range > 0)
            {
                double path = 0;
                double last = (window[^1] * scale - low * scale) / range;
                for (int j = n - 2; j >= 0; j--)
                {
                    double current = (window[j] * scale - low * scale) / range;
                    double delta = current - last;
                    path += Math.Sqrt(delta * delta + dxSquared);
                    last = current;
                }
                dimension = 1 + (Math.Log(path) + Math.Log(2)) / denominator;
            }

            // Alternation between two prices can put D above 2. There is
            // no meaningful period in that case. Never plot a false zero.
            if (dimension >= 2)
            {
                periods[i] = double.NaN;
                continue;
            }

            // The original moving average omits bar zero. Limit the length
            // before converting it to an integer, even when D approaches 2.
            double length = Math.Round(speed * (0.5 / (2 - dimension)), MidpointRounding.ToEven);
            periods[i] = Math.Min(i, length);
            if (periods[i] > i - lastGap) periods[i] = double.NaN;
        }

        // Reuse compensated prefix sums. Very long adaptive windows then
        // cost no more to average than short ones, even on a noisy series.
        var average = new global::KaufmanAdaptiveSMA().Execute(source, periods);
        for (int i = 0; i < count; i++)
        {
            if (i < n) average[i] = 0;
            else if (double.IsNaN(periods[i])) average[i] = double.NaN;
        }
        return average;
    }
}
