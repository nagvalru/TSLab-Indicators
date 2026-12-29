using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("RSI-weighted EMA change", "Изменение EMA с весом RSI")]
[HelperName("RSI-weighted EMA change", Language = Constants.En)]
[HelperName("Изменение EMA с весом RSI", Language = Constants.Ru)]
[BlockDescription(nameof(RSIonEMA))]
[BlockHelperDescription(nameof(RSIonEMA), Constants.Ru)]
[BlockHelperDescription(nameof(RSIonEMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class RSIonEMA : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("RSI and EMA period", Constants.En)]
    [HelperName("Период RSI и EMA", Constants.Ru)]
    [BlockDescription(nameof(RSIonEMA) + "." + nameof(RSIperiod))]
    [BlockHelperDescription(nameof(RSIonEMA) + "." + nameof(RSIperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(RSIonEMA) + "." + nameof(RSIperiod), Constants.En)]
    [HandlerParameter(true, "14", Min = "6", Max = "30", Step = "1", EditorMin = "6", EditorMax = "30", Name = "RSIperiod")]
    public int RSIperiod { get; set; } = 14;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(RSIonEMA) + "." + nameof(Filter))]
    [BlockHelperDescription(nameof(RSIonEMA) + "." + nameof(Filter), Constants.Ru)]
    [BlockHelperDescription(nameof(RSIonEMA) + "." + nameof(Filter), Constants.En)]
    [HandlerParameter(true, "3", Min = "1", Max = "30", Step = "1", EditorMin = "1", EditorMax = "30", Name = "Filter")]
    public int Filter { get; set; } = 3;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = RSIperiod, length = Filter;
        if (n is < 6 or > 30) throw new ArgumentOutOfRangeException(nameof(RSIperiod));
        if (length is < 1 or > 30) throw new ArgumentOutOfRangeException(nameof(Filter));

        int count = source.Bars.Count;
        var result = new double[count];
        Array.Fill(result, double.NaN);
        if (count <= n) return result;
        double tick = source.Tick;
        if (!double.IsFinite(tick) || tick <= 0) return result;

        var close = source.ClosePrices;
        var weighted = new WeightedClose().Execute(source);
        int first = 0;
        while (first < count)
        {
            // Neither Wilder's averages nor the phase filter may span a gap.
            if (!double.IsFinite(weighted[first])) { first++; continue; }
            int end = first + 1;
            while (end < count && double.IsFinite(weighted[end])) end++;
            if (end - first > n)
            {
                double up = 0, down = 0, slope = 0;
                for (int i = first + 1; i < end; i++)
                {
                    // EMA starts at the first weighted close. Recursing on its
                    // change avoids subtracting two almost equal price levels.
                    double move = weighted[i] - weighted[i - 1];
                    slope = ((n - 1) * slope + 2 * move) / (n + 1);
                    double change = close[i] - close[i - 1];
                    double gain = Math.Max(change, 0), loss = Math.Max(-change, 0);
                    if (i <= first + n)
                    {
                        up += gain;
                        down += loss;
                        if (i < first + n) continue;
                        up /= n;
                        down /= n;
                    }
                    else
                    {
                        up = ((n - 1) * up + gain) / n;
                        down = ((n - 1) * down + loss) / n;
                    }

                    // No gains: zero weight, including unchanged closes.
                    // Gains without losses: full weight, not a division by zero.
                    double rsi = up == 0 ? 0 : down == 0 ? 100 : 100 * (up / (up + down));
                    result[i] = rsi * (slope / tick);
                }

                // JMA trains on the unbounded product. Clamp after filtering
                // so a decline can offset a positive move in the next bars.
                var values = result.AsSpan(first + n, end - first - n);
                if (values.Length > length + 60)
                    PhaseSmoother.Apply(values, length, phase: 100, seedBars: 0);
                for (int j = 0; j < values.Length; j++)
                    values[j] = Math.Clamp(values[j], 0, 100);
            }
            first = end;
        }
        return result;
    }
}
