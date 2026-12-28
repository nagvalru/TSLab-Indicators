using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Detrended Price Oscillator (DPO)", "Ценовой осциллятор без тренда (DPO)")]
[HelperName("Detrended Price Oscillator (DPO)", Language = Constants.En)]
[HelperName("Ценовой осциллятор без тренда (DPO)", Language = Constants.Ru)]
[BlockDescription(nameof(DetrendedPriceOscillator))]
[BlockHelperDescription(nameof(DetrendedPriceOscillator), Constants.Ru)]
[BlockHelperDescription(nameof(DetrendedPriceOscillator), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class DetrendedPriceOscillator : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(DetrendedPriceOscillator) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(DetrendedPriceOscillator) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(DetrendedPriceOscillator) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "14", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20")]
    public int Period { get; set; } = 14;

    [HelperName("JMA smoothing", Constants.En)]
    [HelperName("Сглаживание JMA", Constants.Ru)]
    [BlockDescription(nameof(DetrendedPriceOscillator) + "." + nameof(Smooth))]
    [BlockHelperDescription(nameof(DetrendedPriceOscillator) + "." + nameof(Smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(DetrendedPriceOscillator) + "." + nameof(Smooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "20", Step = "1", EditorMin = "0", EditorMax = "20")]
    public int Smooth { get; set; } = 0;

    [HelperName("JMA phase", Constants.En)]
    [HelperName("Фаза JMA", Constants.Ru)]
    [BlockDescription(nameof(DetrendedPriceOscillator) + "." + nameof(SmoothPhase))]
    [BlockHelperDescription(nameof(DetrendedPriceOscillator) + "." + nameof(SmoothPhase), Constants.Ru)]
    [BlockHelperDescription(nameof(DetrendedPriceOscillator) + "." + nameof(SmoothPhase), Constants.En)]
    [HandlerParameter(true, "0", Min = "-100", Max = "100", Step = "25", EditorMin = "-100", EditorMax = "100")]
    public int SmoothPhase { get; set; } = 0;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Period, smooth = Smooth, phase = SmoothPhase;
        if (period is < 1 or > 20) throw new ArgumentOutOfRangeException(nameof(Period));
        if (smooth is < 0 or > 20) throw new ArgumentOutOfRangeException(nameof(Smooth));
        if (phase is < -100 or > 100) throw new ArgumentOutOfRangeException(nameof(SmoothPhase));

        var bars = source.Bars;
        if (bars.Count == 0) return Array.Empty<double>();
        var output = new double[bars.Count];
        Array.Fill(output, double.NaN);

        // A reading belongs to the bar completing the SMA. For periods 1 and 2
        // the earlier close falls outside the averaging window.
        int lag = period / 2 + 1, first = Math.Max(lag, period - 1);
        Span<double> window = stackalloc double[first + 1];
        int start = 0;
        for (int i = 0; i < output.Length; ++i)
        {
            double close = bars[i].Close;
            if (!double.IsFinite(close))
            {
                Filter(output, start + first, i, smooth, phase);
                start = i + 1;
                continue;
            }

            window[i % window.Length] = close;
            if (i - start < first) continue;
            double past = window[(i - lag) % window.Length];
            // Average the differences directly. This preserves small swings
            // around a large price and gives exactly zero on a flat window.
            double sum = 0;
            for (int j = i - period + 1; j <= i; ++j)
                sum += past - window[j % window.Length];
            if (!double.IsFinite(sum))
            {
                sum = 0;
                for (int j = i - period + 1; j <= i; ++j)
                    sum += past / 64 - window[j % window.Length] / 64;
                output[i] = sum / period * 64;
            }
            else output[i] = sum / period;
        }
        Filter(output, start + first, output.Length, smooth, phase);
        return output;
    }

    private static void Filter(double[] values, int first, int end, int length, int phase)
    {
        if (length > 0 && end - first > length + 60)
            PhaseSmoother.Apply(values.AsSpan(first, end - first), length, phase, seedBars: 0);
    }
}
