using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("EMA Balance of Bar Highs", "Баланс средних по максимумам")]
[HelperName("EMA Balance of Bar Highs", Language = Constants.En)]
[HelperName("Баланс средних по максимумам", Language = Constants.Ru)]
[BlockDescription(nameof(CandleAverage))]
[BlockHelperDescription(nameof(CandleAverage), Constants.Ru)]
[BlockHelperDescription(nameof(CandleAverage), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class CandleAverage : IStreamHandler
{
    [HelperName("EMA C period", Constants.En)]
    [HelperName("Период EMA C", Constants.Ru)]
    [BlockDescription(nameof(CandleAverage) + "." + nameof(C_period))]
    [BlockHelperDescription(nameof(CandleAverage) + "." + nameof(C_period), Constants.Ru)]
    [BlockHelperDescription(nameof(CandleAverage) + "." + nameof(C_period), Constants.En)]
    [HandlerParameter(true, "9", Min = "5", Max = "50", Step = "1", Name = "C_period", NotOptimized = false)]
    public int C_period { get; set; } = 9;

    [HelperName("EMA H period", Constants.En)]
    [HelperName("Период EMA H", Constants.Ru)]
    [BlockDescription(nameof(CandleAverage) + "." + nameof(H_period))]
    [BlockHelperDescription(nameof(CandleAverage) + "." + nameof(H_period), Constants.Ru)]
    [BlockHelperDescription(nameof(CandleAverage) + "." + nameof(H_period), Constants.En)]
    [HandlerParameter(true, "25", Min = "5", Max = "50", Step = "1", Name = "H_period", NotOptimized = false)]
    public int H_period { get; set; } = 25;

    [HelperName("EMA L period", Constants.En)]
    [HelperName("Период EMA L", Constants.Ru)]
    [BlockDescription(nameof(CandleAverage) + "." + nameof(L_period))]
    [BlockHelperDescription(nameof(CandleAverage) + "." + nameof(L_period), Constants.Ru)]
    [BlockHelperDescription(nameof(CandleAverage) + "." + nameof(L_period), Constants.En)]
    [HandlerParameter(true, "27", Min = "5", Max = "50", Step = "1", Name = "L_period", NotOptimized = false)]
    public int L_period { get; set; } = 27;

    [HelperName("Balance period", Constants.En)]
    [HelperName("Период баланса", Constants.Ru)]
    [BlockDescription(nameof(CandleAverage) + "." + nameof(Length))]
    [BlockHelperDescription(nameof(CandleAverage) + "." + nameof(Length), Constants.Ru)]
    [BlockHelperDescription(nameof(CandleAverage) + "." + nameof(Length), Constants.En)]
    [HandlerParameter(true, "31", Min = "5", Max = "50", Step = "1", Name = "Length", NotOptimized = false)]
    public int Length { get; set; } = 31;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int count = source.Bars.Count;
        if (count == 0) return Array.Empty<double>();

        // C, H and L identify the three periods. All three EMAs use High.
        var highs = source.HighPrices;
        double c = highs[0], h = c, l = c;
        double kc = Alpha(C_period), kh = Alpha(H_period), kl = Alpha(L_period);
        int length = Math.Clamp(Length, 1, count);
        var signs = new sbyte[length];
        var result = new double[count];
        int sum = 0;
        for (int i = 1; i < count; ++i)
        {
            double high = highs[i];
            c += kc * (high - c);
            h += kh * (high - h);
            l += kl * (high - l);

            // Compare the original differences. Computing the midpoint first
            // can flip a vote due to rounding. Ties and unordered pairs give 0.
            double upper = h - c, lower = c - l;
            sbyte sign = (sbyte)(upper < lower ? 1 : upper > lower ? -1 : 0);
            int slot = i % length;
            // The first bar contributes zero. Keep an integer sum so a tie
            // in a full window returns exactly zero after a long history.
            sum += sign - signs[slot];
            signs[slot] = sign;
            result[i] = (double)sum / Math.Min(i + 1, length);
        }
        return result;
    }

    private static double Alpha(int period) => 2.0 / (Math.Max(1, period) + 1.0);
}
