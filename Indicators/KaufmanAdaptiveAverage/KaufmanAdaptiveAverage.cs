using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("KAMA", "Адаптивная средняя Кауфмана")]
[HelperName("KAMA", Constants.En)]
[HelperName("Адаптивная средняя Кауфмана", Constants.Ru)]
[BlockDescription(nameof(KaufmanAdaptiveAverage))]
[BlockHelperDescription(nameof(KaufmanAdaptiveAverage), Constants.Ru)]
[BlockHelperDescription(nameof(KaufmanAdaptiveAverage), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY | TemplateTypes.DOUBLE, false, "Input")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class KaufmanAdaptiveAverage : IStreamHandler
{
    [HelperName("Efficiency period", Constants.En)]
    [HelperName("Период эффективности", Constants.Ru)]
    [BlockDescription(nameof(KaufmanAdaptiveAverage) + "." + nameof(EfficiencyPeriod))]
    [BlockHelperDescription(nameof(KaufmanAdaptiveAverage) + "." + nameof(EfficiencyPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(KaufmanAdaptiveAverage) + "." + nameof(EfficiencyPeriod), Constants.En)]
    [HandlerParameter(true, "10", Min = "2", Max = "100", EditorMin = "2", EditorMax = "500", Step = "1", Name = nameof(EfficiencyPeriod))]
    public int EfficiencyPeriod { get; set; } = 10;

    [HelperName("Fast period", Constants.En)]
    [HelperName("Быстрый период", Constants.Ru)]
    [BlockDescription(nameof(KaufmanAdaptiveAverage) + "." + nameof(FastPeriod))]
    [BlockHelperDescription(nameof(KaufmanAdaptiveAverage) + "." + nameof(FastPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(KaufmanAdaptiveAverage) + "." + nameof(FastPeriod), Constants.En)]
    [HandlerParameter(true, "2", Min = "1", Max = "20", EditorMin = "1", EditorMax = "100", Step = "1", Name = nameof(FastPeriod))]
    public int FastPeriod { get; set; } = 2;

    [HelperName("Slow period", Constants.En)]
    [HelperName("Медленный период", Constants.Ru)]
    [BlockDescription(nameof(KaufmanAdaptiveAverage) + "." + nameof(SlowPeriod))]
    [BlockHelperDescription(nameof(KaufmanAdaptiveAverage) + "." + nameof(SlowPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(KaufmanAdaptiveAverage) + "." + nameof(SlowPeriod), Constants.En)]
    [HandlerParameter(true, "30", Min = "2", Max = "200", EditorMin = "2", EditorMax = "500", Step = "1", Name = nameof(SlowPeriod))]
    public int SlowPeriod { get; set; } = 30;

    [HelperName("Price", Constants.En)]
    [HelperName("Цена", Constants.Ru)]
    [BlockDescription(nameof(KaufmanAdaptiveAverage) + "." + nameof(Source))]
    [BlockHelperDescription(nameof(KaufmanAdaptiveAverage) + "." + nameof(Source), Constants.Ru)]
    [BlockHelperDescription(nameof(KaufmanAdaptiveAverage) + "." + nameof(Source), Constants.En)]
    [HandlerParameter(true, "Close", NotOptimized = true, Name = nameof(Source))]
    public string Source { get; set; } = "Close";

    // One port, two stream signatures. A numeric input already represents
    // the values to smooth, so Source has no effect on that overload.
    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return (Source ?? "").Trim().ToUpperInvariant() switch
        {
            "OPEN" => Execute(source.OpenPrices),
            "HIGH" => Execute(source.HighPrices),
            "LOW" => Execute(source.LowPrices),
            "HL2" => Compute(new Prices(source.HighPrices, source.LowPrices, null, null)),
            "HLC3" => Compute(new Prices(source.HighPrices, source.LowPrices, source.ClosePrices, null)),
            "OHLC4" => Compute(new Prices(source.HighPrices, source.LowPrices, source.ClosePrices, source.OpenPrices)),
            _ => Execute(source.ClosePrices)
        };
    }

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return Compute(new Values(source));
    }

    // Value-type views avoid allocating another history for composite prices.
    private interface ISeries
    {
        int Count { get; }
        double this[int i] { get; }
    }

    private readonly struct Values(IList<double> values) : ISeries
    {
        public int Count => values.Count;
        public double this[int i] => values[i];
    }

    private readonly struct Prices(IList<double> high, IList<double> low,
        IList<double>? close, IList<double>? open) : ISeries
    {
        public int Count => high.Count;
        public double this[int i] => open != null ? (open[i] + high[i] + low[i] + close![i]) / 4
            : close != null ? (high[i] + low[i] + close[i]) / 3 : (high[i] + low[i]) / 2;
    }

    private double[] Compute<T>(T input) where T : struct, ISeries
    {
        int count = input.Count;
        if (count == 0) return [];
        int period = Math.Clamp(EfficiencyPeriod, 2, 500);
        int fast = Math.Clamp(FastPeriod, 1, 100);
        int slow = Math.Clamp(SlowPeriod, fast + 1, 500);
        double lower = 2.0 / (slow + 1);
        double span = 2.0 / (fast + 1) - lower;
        var result = new double[count];
        int start = 0;
        double path = 0, correction = 0, previous = 0;

        // Compensate for lost low bits when a large move leaves the window.
        // Rebase once per period to bound drift. Total work stays linear.
        void Add(double step)
        {
            double sum = path + step;
            correction += Math.Abs(path) >= Math.Abs(step)
                ? (path - sum) + step : (step - sum) + path;
            path = sum;
        }

        for (int i = 0; i < count; i++)
        {
            double x = input[i];
            if (!double.IsFinite(x))
            {
                result[i] = double.NaN;
                start = i + 1;
                continue;
            }

            // N differences require N + 1 finite samples. Seed with the last
            // unsmoothed value, including after a gap, never a synthetic zero.
            int offset = i - start;
            if (offset < period)
            {
                result[i] = previous = x;
                continue;
            }

            if (offset % period == 0)
            {
                path = correction = 0;
                for (int j = i - period + 1; j <= i; j++)
                    Add(Math.Abs(input[j] - input[j - 1]));
            }
            else
            {
                Add(-Math.Abs(input[i - period] - input[i - period - 1]));
                Add(Math.Abs(x - previous));
            }
            previous = x;
            double distance = path + correction;
            double er = distance > 0 ? Math.Min(1, Math.Abs(x - input[i - period]) / distance) : 0;
            double weight = lower + er * span;
            double last = result[i - 1];
            result[i] = last + weight * weight * (x - last);
        }
        return result;
    }
}
