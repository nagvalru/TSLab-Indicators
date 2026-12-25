using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Supertrend with Weighted ATR", "Супертренд со взвешенным ATR")]
[HelperName("Supertrend with Weighted ATR", Language = Constants.En)]
[HelperName("Супертренд со взвешенным ATR", Language = Constants.Ru)]
[BlockDescription(nameof(SuperTrend))]
[BlockHelperDescription(nameof(SuperTrend), Constants.Ru)]
[BlockHelperDescription(nameof(SuperTrend), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class SuperTrend : IStreamHandler
{
    [HelperName("ATR multiplier", Constants.En)]
    [HelperName("Множитель ATR", Constants.Ru)]
    [BlockDescription(nameof(SuperTrend) + "." + nameof(ATRmultiplier))]
    [BlockHelperDescription(nameof(SuperTrend) + "." + nameof(ATRmultiplier), Constants.Ru)]
    [BlockHelperDescription(nameof(SuperTrend) + "." + nameof(ATRmultiplier), Constants.En)]
    [HandlerParameter(true, "2", Min = "2", Max = "15", Step = "0.1")]
    public double ATRmultiplier { get; set; } = 2;

    [HelperName("ATR period", Constants.En)]
    [HelperName("Период ATR", Constants.Ru)]
    [BlockDescription(nameof(SuperTrend) + "." + nameof(ATRPeriod))]
    [BlockHelperDescription(nameof(SuperTrend) + "." + nameof(ATRPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(SuperTrend) + "." + nameof(ATRPeriod), Constants.En)]
    [HandlerParameter(true, "7", Min = "1", Max = "30", Step = "1")]
    public int ATRPeriod { get; set; } = 7;

    public IList<double> Execute(ISecurity source)
    {
        var bars = source?.Bars;
        if (bars is null || bars.Count == 0) return Array.Empty<double>();
        int period = ATRPeriod;
        double factor = ATRmultiplier;
        var line = new double[bars.Count];
        if (period < 1 || !double.IsFinite(factor) || factor < 0)
        {
            Array.Fill(line, double.NaN);
            return line;
        }

        // Two initial zeros are part of the numeric contract. The first
        // complete window uses bars 1..period, each with a previous close.
        // On shorter histories the offset is zero, even during a reversal.
        double[] ranges = period < line.Length ? new double[period] : Array.Empty<double>();
        double divisor = period * (period + 1.0) / 2;
        double priorClose = 0;
        int next = 0;
        for (int i = 0; i < line.Length; ++i)
        {
            var bar = bars[i];
            double high = bar.High, low = bar.Low, close = bar.Close;
            if (!double.IsFinite(high) || !double.IsFinite(low) || !double.IsFinite(close))
            {
                // A missing price breaks the recurrence. Do not invent a
                // starting level on the other side of a gap in the input.
                Array.Fill(line, double.NaN, i, line.Length - i);
                break;
            }
            if (i > 0 && ranges.Length != 0)
            {
                ranges[next] = Math.Max(high, priorClose) - Math.Min(low, priorClose);
                if (++next == period) next = 0;
            }
            if (i >= 2)
            {
                // Accumulate in chronological order. A running sum can drift
                // by one ulp and change which side wins on an exact touch.
                double total = 0;
                if (i >= period)
                {
                    int weight = 1;
                    for (int j = next; j < period; ++j) total += weight++ * ranges[j];
                    for (int j = 0; j < next; ++j) total += weight++ * ranges[j];
                }
                double offset = factor * (total / divisor);
                double previous = line[i - 1];
                bool above = close >= previous;
                double candidate = (high + low) * 0.5 + (above ? -offset : offset);

                // On crossing, restart at the new boundary. Otherwise the
                // level can only trail the price. A previous touch alone
                // does not trigger a restart, in either direction.
                bool crossed = above ? priorClose < previous : priorClose > previous;
                line[i] = crossed ? candidate : above
                    ? Math.Max(previous, candidate)
                    : Math.Min(previous, candidate);
            }
            priorClose = close;
        }
        return line;
    }
}
