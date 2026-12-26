using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("FIR Moving Average", "Скользящая средняя FIR")]
[HelperName("FIR Moving Average", Language = Constants.En)]
[HelperName("Скользящая средняя FIR", Language = Constants.Ru)]
[BlockDescription(nameof(FirMovingAverage))]
[BlockHelperDescription(nameof(FirMovingAverage), Constants.Ru)]
[BlockHelperDescription(nameof(FirMovingAverage), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FirMovingAverage : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Filter period", Constants.En)]
    [HelperName("Период фильтра", Constants.Ru)]
    [BlockDescription(nameof(FirMovingAverage) + "." + nameof(Periods))]
    [BlockHelperDescription(nameof(FirMovingAverage) + "." + nameof(Periods), Constants.Ru)]
    [BlockHelperDescription(nameof(FirMovingAverage) + "." + nameof(Periods), Constants.En)]
    [HandlerParameter(true, "7", Min = "3", Max = "15", Step = "1", Name = "Periods", NotOptimized = false)]
    public int Periods { get; set; } = 7;

    [HelperName("Filter length", Constants.En)]
    [HelperName("Длина фильтра", Constants.Ru)]
    [BlockDescription(nameof(FirMovingAverage) + "." + nameof(Taps))]
    [BlockHelperDescription(nameof(FirMovingAverage) + "." + nameof(Taps), Constants.Ru)]
    [BlockHelperDescription(nameof(FirMovingAverage) + "." + nameof(Taps), Constants.En)]
    [HandlerParameter(true, "15", Min = "7", Max = "25", Step = "2", Name = "Taps", NotOptimized = false)]
    public int Taps { get; set; } = 15;

    [HelperName("Window type", Constants.En)]
    [HelperName("Тип окна", Constants.Ru)]
    [BlockDescription(nameof(FirMovingAverage) + "." + nameof(Window))]
    [BlockHelperDescription(nameof(FirMovingAverage) + "." + nameof(Window), Constants.Ru)]
    [BlockHelperDescription(nameof(FirMovingAverage) + "." + nameof(Window), Constants.En)]
    [HandlerParameter(true, "4", Min = "1", Max = "5", Step = "1", Name = "Window", NotOptimized = false)]
    public int Window { get; set; } = 4;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Math.Clamp(Periods, 3, 15);
        int length = Math.Clamp(Taps, 7, 25) | 1;
        Span<double> weights = stackalloc double[length];

        // The source uses periodic windows with a half-bar centre. Replacing
        // N/2 by (N-1)/2 would change the timing even on a steady ramp.
        double total = 0;
        for (int lag = 0; lag < length; lag++)
        {
            double phase = 2 * Math.PI * lag / length;
            double window = Window switch
            {
                2 => 0.5 - 0.5 * Math.Cos(phase),
                3 => 0.54 - 0.46 * Math.Cos(phase),
                4 => 0.42 - 0.5 * Math.Cos(phase) + 0.08 * Math.Cos(2 * phase),
                5 => 0.35875 - 0.48829 * Math.Cos(phase)
                    + 0.14128 * Math.Cos(2 * phase) - 0.01168 * Math.Cos(3 * phase),
                _ => 1.0,
            };

            // Odd length keeps the argument nonzero. The common scale
            // cancels on normalization, giving unit gain at constant input.
            double argument = Math.PI * (lag - length / 2.0) / period;
            weights[lag] = window * Math.Sin(argument) / argument;
            total += weights[lag];
        }

        for (int lag = 0; lag < length; lag++)
            weights[lag] /= total;

        // The shared FIR loop keeps bars 1..N and starts filtering on N+1.
        return FastAdaptiveTrendLine.Apply(source, weights);
    }
}
