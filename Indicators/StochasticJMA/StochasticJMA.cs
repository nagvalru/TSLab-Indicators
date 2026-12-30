using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Stochastic with JMA Smoothing", "Стохастик со сглаживанием JMA")]
[HelperName("Stochastic with JMA Smoothing", Language = Constants.En)]
[HelperName("Стохастик со сглаживанием JMA", Language = Constants.Ru)]
[BlockDescription(nameof(StochasticJMA))]
[BlockHelperDescription(nameof(StochasticJMA), Constants.Ru)]
[BlockHelperDescription(nameof(StochasticJMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class StochasticJMA : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(StochasticJMA) + "." + nameof(Kperiod))]
    [BlockHelperDescription(nameof(StochasticJMA) + "." + nameof(Kperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(StochasticJMA) + "." + nameof(Kperiod), Constants.En)]
    [HandlerParameter(true, "14", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20", Name = "Kperiod")]
    public int Kperiod { get; set; } = 14;

    [HelperName("%D line", Constants.En)]
    [HelperName("Линия %D", Constants.Ru)]
    [BlockDescription(nameof(StochasticJMA) + "." + nameof(D))]
    [BlockHelperDescription(nameof(StochasticJMA) + "." + nameof(D), Constants.Ru)]
    [BlockHelperDescription(nameof(StochasticJMA) + "." + nameof(D), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "D")]
    public bool D { get; set; } = false;

    [HelperName("JMA period", Constants.En)]
    [HelperName("Период JMA", Constants.Ru)]
    [BlockDescription(nameof(StochasticJMA) + "." + nameof(postSmooth))]
    [BlockHelperDescription(nameof(StochasticJMA) + "." + nameof(postSmooth), Constants.Ru)]
    [BlockHelperDescription(nameof(StochasticJMA) + "." + nameof(postSmooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "20", Step = "1", EditorMin = "0", EditorMax = "20", Name = "postSmooth")]
    public int postSmooth { get; set; } = 0;

    [HelperName("JMA phase", Constants.En)]
    [HelperName("Фаза JMA", Constants.Ru)]
    [BlockDescription(nameof(StochasticJMA) + "." + nameof(SmoothPhase))]
    [BlockHelperDescription(nameof(StochasticJMA) + "." + nameof(SmoothPhase), Constants.Ru)]
    [BlockHelperDescription(nameof(StochasticJMA) + "." + nameof(SmoothPhase), Constants.En)]
    [HandlerParameter(true, "100", Min = "-100", Max = "100", Step = "20", EditorMin = "-100", EditorMax = "100", Name = "SmoothPhase")]
    public int SmoothPhase { get; set; } = 100;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(postSmooth, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(postSmooth, 20);
        ArgumentOutOfRangeException.ThrowIfLessThan(SmoothPhase, -100);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(SmoothPhase, 100);

        // Fast %D is slow %K. Choose the line first, then smooth only that line.
        var output = SlowStochastic.Calculate(source.HighPrices, source.LowPrices,
            source.ClosePrices, Kperiod, signal: false, fastK: !D);
        if (postSmooth == 0) return output;

        // Restart JMA after a gap. It passes through its first length + 60 samples.
        int start = 0;
        for (int i = 0; i <= output.Length; i++)
        {
            if (i < output.Length && double.IsFinite(output[i])) continue;
            if (i - start > postSmooth + 60)
                PhaseSmoother.Apply(output.AsSpan(start, i - start), postSmooth, SmoothPhase, seedBars: 0);
            start = i + 1;
        }
        return output;
    }
}
