using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("EMA Slope", "Наклон EMA")]
[HelperName("EMA Slope", Language = Constants.En)]
[HelperName("Наклон EMA", Language = Constants.Ru)]
[BlockDescription(nameof(ExponentialAverageSlope))]
[BlockHelperDescription(nameof(ExponentialAverageSlope), Constants.Ru)]
[BlockHelperDescription(nameof(ExponentialAverageSlope), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ExponentialAverageSlope : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("Bars back", Constants.En)]
    [HelperName("Число баров", Constants.Ru)]
    [BlockDescription(nameof(ExponentialAverageSlope) + "." + nameof(BarsNumber))]
    [BlockHelperDescription(nameof(ExponentialAverageSlope) + "." + nameof(BarsNumber), Constants.Ru)]
    [BlockHelperDescription(nameof(ExponentialAverageSlope) + "." + nameof(BarsNumber), Constants.En)]
    [HandlerParameter(true, "2", Min = "1", Max = "20", Step = "1", Name = "BarsNumber", NotOptimized = false)]
    public int BarsNumber { get; set; } = 2;

    [HelperName("EMA period", Constants.En)]
    [HelperName("Период EMA", Constants.Ru)]
    [BlockDescription(nameof(ExponentialAverageSlope) + "." + nameof(EMAperiod))]
    [BlockHelperDescription(nameof(ExponentialAverageSlope) + "." + nameof(EMAperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(ExponentialAverageSlope) + "." + nameof(EMAperiod), Constants.En)]
    [HandlerParameter(true, "15", Min = "1", Max = "50", Step = "1", Name = "EMAperiod", NotOptimized = false)]
    public int EMAperiod { get; set; } = 15;

    [HelperName("Threshold", Constants.En)]
    [HelperName("Порог", Constants.Ru)]
    [BlockDescription(nameof(ExponentialAverageSlope) + "." + nameof(Sense))]
    [BlockHelperDescription(nameof(ExponentialAverageSlope) + "." + nameof(Sense), Constants.Ru)]
    [BlockHelperDescription(nameof(ExponentialAverageSlope) + "." + nameof(Sense), Constants.En)]
    [HandlerParameter(true, "3", Min = "0", Max = "20", Step = "0.1", Name = "Sense", NotOptimized = false)]
    public double Sense { get; set; } = 3;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bars = source.Bars;
        var result = new double[bars.Count];
        int period = Math.Clamp(EMAperiod, 1, 50);
        int lag = Math.Clamp(BarsNumber, 1, 20);
        int warmup = Math.Max(period, lag);
        double threshold = double.IsFinite(Sense) ? Math.Clamp(Sense, 0, 20) : 3;
        double weight = 2.0 / (period + 1);

        // The ring holds only past EMA levels for this instrument and run.
        // We always fill every slot before reading any of them.
        Span<double> past = stackalloc double[lag];
        double level = 0;
        int age = 0;
        for (int i = 0; i < result.Length; i++)
        {
            var bar = bars[i];
            double midpoint = (bar.High + bar.Low) * 0.5;
            // Each uninterrupted run starts at its first high-low midpoint.
            level = age == 0 ? midpoint : level + weight * (midpoint - level);
            if (!double.IsFinite(level))
            {
                result[i] = double.NaN;
                age = 0;
                continue;
            }

            int slot = age % lag;
            if (age >= warmup)
            {
                // Keep the full signed price change. Equality is inside the band.
                double change = level - past[slot];
                if (!double.IsFinite(change))
                {
                    result[i] = double.NaN;
                    age = 0;
                    continue;
                }
                if (Math.Abs(change) > threshold)
                    result[i] = change;
            }
            past[slot] = level;
            age++;
        }
        return result;
    }
}
