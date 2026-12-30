using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Williams Accumulation/Distribution", "Накопление и распределение Вильямса")]
[HelperName("Williams Accumulation/Distribution", Language = Constants.En)]
[HelperName("Накопление и распределение Вильямса", Language = Constants.Ru)]
[BlockDescription(nameof(WilliamsAccumulationDistribution))]
[BlockHelperDescription(nameof(WilliamsAccumulationDistribution), Constants.Ru)]
[BlockHelperDescription(nameof(WilliamsAccumulationDistribution), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class WilliamsAccumulationDistribution : IStreamHandler
{
    [HelperName("Smoothing", Constants.En)]
    [HelperName("Сглаживание", Constants.Ru)]
    [BlockDescription(nameof(WilliamsAccumulationDistribution) + "." + nameof(Smooth))]
    [BlockHelperDescription(nameof(WilliamsAccumulationDistribution) + "." + nameof(Smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(WilliamsAccumulationDistribution) + "." + nameof(Smooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "20", Step = "1", EditorMin = "0", EditorMax = "20", Name = "Smooth")]
    public int Smooth { get; set; } = 0;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(Smooth, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(Smooth, 20);
        var highs = source.HighPrices;
        var lows = source.LowPrices;
        var closes = source.ClosePrices;
        if (highs.Count != closes.Count || lows.Count != closes.Count)
            throw new ArgumentException("Price series must have the same length.", nameof(source));

        var result = new double[closes.Count];
        int start = 0;
        double total = 0, correction = 0;
        for (int i = 0; i < result.Length; i++)
        {
            double h = highs[i], l = lows[i], c = closes[i];
            if (!double.IsFinite(h) || !double.IsFinite(l) || !double.IsFinite(c) || c < l || c > h)
            {
                Filter(result.AsSpan(start, i - start), Smooth);
                result[i] = double.NaN;
                start = i + 1;
                total = correction = 0;
                continue;
            }

            // Anchor each run at zero. Compare closes directly, before any arithmetic.
            if (i == start) continue;
            double previous = closes[i - 1];
            if (c == previous)
            {
                result[i] = result[i - 1];
                continue;
            }

            // Williams A/D without volume. Include the previous close in the range.
            double move = c > previous ? c - Math.Min(l, previous) : c - Math.Max(h, previous);
            // Retain small increments when a much larger move is later cancelled.
            double sum = total + move;
            correction += Math.Abs(total) >= Math.Abs(move)
                ? (total - sum) + move
                : (move - sum) + total;
            total = sum;
            result[i] = total + correction;
            if (!double.IsFinite(result[i]))
            {
                Filter(result.AsSpan(start, i - start), Smooth);
                result[i] = double.NaN;
                start = i + 1;
                total = correction = 0;
            }
        }
        Filter(result.AsSpan(start), Smooth);
        return result;
    }

    private static void Filter(Span<double> series, int length)
    {
        // Zero means no filter. Running JMA at length zero would move the
        // line slightly even on bars with exactly equal closing prices.
        if (length > 0 && series.Length > length + 60)
            PhaseSmoother.Apply(series, length, phase: 100, seedBars: 0);
    }
}
