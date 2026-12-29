using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("RSI-Adaptive Moving Average", "Средняя с адаптацией по RSI")]
[HelperName("RSI-Adaptive Moving Average", Language = Constants.En)]
[HelperName("Средняя с адаптацией по RSI", Language = Constants.Ru)]
[BlockDescription(nameof(RsiAdaptiveAverage))]
[BlockHelperDescription(nameof(RsiAdaptiveAverage), Constants.Ru)]
[BlockHelperDescription(nameof(RsiAdaptiveAverage), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class RsiAdaptiveAverage : IStreamHandler
{
    [HelperName("RSI period", Constants.En)]
    [HelperName("Период RSI", Constants.Ru)]
    [BlockDescription(nameof(RsiAdaptiveAverage) + "." + nameof(RSIperiod))]
    [BlockHelperDescription(nameof(RsiAdaptiveAverage) + "." + nameof(RSIperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(RsiAdaptiveAverage) + "." + nameof(RSIperiod), Constants.En)]
    [HandlerParameter(true, "14", Min = "2", Max = "30", Step = "1", EditorMin = "2", EditorMax = "30", Name = "RSIperiod")]
    public int RSIperiod { get; set; } = 14;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = RSIperiod;
        if (period is < 2 or > 30) throw new ArgumentOutOfRangeException(nameof(RSIperiod));

        var result = new double[source.Count];
        double decay = (period - 1.0) / (period + 1.0);
        double previous = 0, net = 0, total = 0, weight = 0;
        int age = 0, power = 0;
        for (int i = 0; i < result.Length; i++)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                result[i] = double.NaN;
                age = power = 0;
                net = total = weight = 0;
                continue;
            }

            // Start the gain and loss EMAs at zero. Their common input
            // multiplier 2/(N+1) cancels from the ratio used below.
            double delta = age == 0 ? 0 : price - previous;
            net *= decay;
            total *= decay;
            if (age != 0 && (power != 0 || !double.IsFinite(delta) ||
                Math.Abs(delta) > 1e150 || (delta != 0 && Math.Abs(delta) < 1e-150) ||
                total is > 0 and < 1e-150))
                delta = Align(price, previous, ref net, ref total, ref power);
            previous = price;
            net += delta;
            total += Math.Abs(delta);

            // |RSI - 50|/50 = |gain - loss|/(gain + loss). A flat bar
            // decays both sums in proportion, leaving their ratio unchanged.
            if (delta != 0) weight = Math.Min(1, Math.Abs(net) / total);

            // The input itself seeds the first N+1 outputs of each segment.
            if (age++ <= period || weight == 1) result[i] = price;
            else
            {
                double last = result[i - 1];
                if (weight == 0 || price == last) result[i] = last;
                else if ((last < 0) != (price < 0))
                    result[i] = (1 - weight) * last + weight * price;
                else result[i] = last + weight * (price - last);
            }
        }
        return result;
    }

    // One binary scale keeps both sums finite for extreme moves and prevents
    // underflow from freezing their decay on long runs of equal values.
    private static double Align(double current, double previous, ref double net, ref double total, ref int power)
    {
        double delta = current - previous;
        int offset = 0;
        if (!double.IsFinite(delta))
        {
            delta = current * 0.5 - previous * 0.5;
            offset = 1;
        }
        if (delta == 0 && total == 0) return 0;
        int next = Math.Max(total == 0 ? int.MinValue : Math.ILogB(total) + power,
                            delta == 0 ? int.MinValue : Math.ILogB(Math.Abs(delta)) + offset);
        if (next is >= -400 and <= 400) next = 0;
        // Beyond this point a new nonzero double dominates either sum.
        next = Math.Max(next, -2400);
        total = Math.ScaleB(total, power - next);
        net = Math.ScaleB(net, power - next);
        power = next;
        return Math.ScaleB(delta, offset - next);
    }
}
