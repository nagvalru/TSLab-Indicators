using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers Stochastic RSI", "Стохастический RSI Элерса")]
[HelperName("Ehlers Stochastic RSI", Language = Constants.En)]
[HelperName("Стохастический RSI Элерса", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersStochRSI))]
[BlockHelperDescription(nameof(EhlersStochRSI), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersStochRSI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersStochRSI : IStreamHandler
{
    [HelperName("RSI period", Constants.En)]
    [HelperName("Период RSI", Constants.Ru)]
    [BlockDescription(nameof(EhlersStochRSI) + "." + nameof(RSIperiod))]
    [BlockHelperDescription(nameof(EhlersStochRSI) + "." + nameof(RSIperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersStochRSI) + "." + nameof(RSIperiod), Constants.En)]
    [HandlerParameter(true, "9", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20", Name = "RSIperiod")]
    public int RSIperiod { get; set; } = 9;

    [HelperName("Stochastic period", Constants.En)]
    [HelperName("Период стохастика", Constants.Ru)]
    [BlockDescription(nameof(EhlersStochRSI) + "." + nameof(Stochperiod))]
    [BlockHelperDescription(nameof(EhlersStochRSI) + "." + nameof(Stochperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersStochRSI) + "." + nameof(Stochperiod), Constants.En)]
    [HandlerParameter(true, "9", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20", Name = "Stochperiod")]
    public int Stochperiod { get; set; } = 9;

    [HelperName("WMA period", Constants.En)]
    [HelperName("Период взвешенной средней", Constants.Ru)]
    [BlockDescription(nameof(EhlersStochRSI) + "." + nameof(WMAlength))]
    [BlockHelperDescription(nameof(EhlersStochRSI) + "." + nameof(WMAlength), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersStochRSI) + "." + nameof(WMAlength), Constants.En)]
    [HandlerParameter(true, "9", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20", Name = "WMAlength")]
    public int WMAlength { get; set; } = 9;

    [HelperName("Signal line", Constants.En)]
    [HelperName("Сигнальная линия", Constants.Ru)]
    [BlockDescription(nameof(EhlersStochRSI) + "." + nameof(Trigger))]
    [BlockHelperDescription(nameof(EhlersStochRSI) + "." + nameof(Trigger), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersStochRSI) + "." + nameof(Trigger), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "Trigger")]
    public bool Trigger { get; set; } = false;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (RSIperiod is < 1 or > 20) throw new ArgumentOutOfRangeException(nameof(RSIperiod));
        if (Stochperiod is < 1 or > 20) throw new ArgumentOutOfRangeException(nameof(Stochperiod));
        if (WMAlength is < 1 or > 20) throw new ArgumentOutOfRangeException(nameof(WMAlength));
        if (source.Count == 0) return Array.Empty<double>();

        // Only differences in RSI matter. Keeping changes rather than subtracting
        // rounded RSI levels preserves small moves near 0 and 100. In particular
        // a flat input contributes exactly zero when both averages decay together.
        Span<double> changes = stackalloc double[Stochperiod];
        Span<double> ranks = stackalloc double[WMAlength];
        var output = new double[source.Count];
        double decay = (RSIperiod - 1.0) / (RSIperiod + 1.0);
        double up = 0, down = 0, last = double.NaN, prev = 0;
        int scale = 0, count = 0;
        for (int i = 0; i < output.Length; i++)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                output[i] = last = double.NaN;
                count = scale = 0;
                up = down = 0;
                continue;
            }

            // Before the first move both averages are zero and RSI is neutral.
            double move = count == 0 ? 0 : price - prev;
            double sum = up + down;
            double change;
            if (RSIperiod == 1)
            {
                double next = 0.5 * Math.Sign(move);
                change = next - up;
                up = next;
            }
            else
            {
                // For an up move d, RSI/100 increases by (old loss / old
                // total) * d / (decay * old total + d). Reverse for a loss.
                // The common EMA multiplier 2/(period+1) cancels in the ratio.
                double fraction = sum == 0 ? 0.5 : (move > 0 ? down : up) / sum;
                up *= decay;
                down *= decay;
                if (scale != 0 || !double.IsFinite(move) || Math.Abs(move) > 1e150 ||
                    (move != 0 && Math.Abs(move) < 1e-150) || sum is > 0 and < 1e-150)
                    move = Rescale(price, prev, ref up, ref down, ref scale);
                if (move > 0) up += move;
                else down -= move;
                change = move == 0 ? 0 : fraction * (move / (up + down));
            }
            prev = price;
            changes[count % Stochperiod] = change;

            // Reconstruct earlier RSI values relative to today's zero.
            double position = 0, low = 0, high = 0;
            int window = Math.Min(count + 1, Stochperiod);
            for (int j = 0; j < window - 1; j++)
            {
                position -= changes[(count - j) % Stochperiod];
                low = Math.Min(low, position);
                high = Math.Max(high, position);
            }
            double rank = high == low ? 50 : 100 * (-low / (high - low));
            ranks[count % WMAlength] = rank;

            // Use the available samples in a partial window, with no zero padding.
            int n = Math.Min(count + 1, WMAlength);
            double weighted = 0;
            for (int j = 0; j < n; j++)
                weighted += (n - j) * ranks[(count - j) % WMAlength];
            double main = weighted / (n * (n + 1) / 2);
            output[i] = Trigger ? last : main;
            last = main;
            count++;
        }
        return output;
    }

    // One binary scale keeps both averages and new changes in the same units
    // even if two finite prices have a difference outside the double range.
    private static double Rescale(double price, double prev, ref double up, ref double down, ref int scale)
    {
        double d = price - prev;
        int offset = 0;
        if (!double.IsFinite(d))
        {
            d = price * 0.5 - prev * 0.5;
            offset = 1;
        }
        double largest = Math.Max(up, down);
        if (largest == 0 && d == 0) return 0;
        int next = Math.Max(largest == 0 ? int.MinValue : Math.ILogB(largest) + scale,
                            d == 0 ? int.MinValue : Math.ILogB(Math.Abs(d)) + offset);
        next = next is >= -400 and <= 400 ? 0 : Math.Max(-2400, next);
        up = Math.ScaleB(up, scale - next);
        down = Math.ScaleB(down, scale - next);
        scale = next;
        return Math.ScaleB(d, offset - scale);
    }
}
