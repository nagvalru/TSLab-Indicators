using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Zero-Centered Wilder RSI", "RSI Уайлдера с центром в нуле")]
[HelperName("Zero-Centered Wilder RSI", Language = Constants.En)]
[HelperName("RSI Уайлдера с центром в нуле", Language = Constants.Ru)]
[BlockDescription(nameof(CenteredWilderRSI))]
[BlockHelperDescription(nameof(CenteredWilderRSI), Constants.Ru)]
[BlockHelperDescription(nameof(CenteredWilderRSI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class CenteredWilderRSI : IStreamHandler
{
    [HelperName("RSI period", Constants.En)]
    [HelperName("Период RSI", Constants.Ru)]
    [BlockDescription(nameof(CenteredWilderRSI) + "." + nameof(RSIperiod))]
    [BlockHelperDescription(nameof(CenteredWilderRSI) + "." + nameof(RSIperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(CenteredWilderRSI) + "." + nameof(RSIperiod), Constants.En)]
    [HandlerParameter(true, "5", Min = "5", Max = "30", Step = "1", EditorMin = "5", EditorMax = "30", Name = "RSIperiod")]
    public int RSIperiod { get; set; } = 5;

    [HelperName("Multiplier", Constants.En)]
    [HelperName("Множитель", Constants.Ru)]
    [BlockDescription(nameof(CenteredWilderRSI) + "." + nameof(RSIcaliber))]
    [BlockHelperDescription(nameof(CenteredWilderRSI) + "." + nameof(RSIcaliber), Constants.Ru)]
    [BlockHelperDescription(nameof(CenteredWilderRSI) + "." + nameof(RSIcaliber), Constants.En)]
    [HandlerParameter(true, "16", Min = "10", Max = "50", Step = "1", EditorMin = "10", EditorMax = "50", Name = "RSIcaliber")]
    public double RSIcaliber { get; set; } = 16;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = RSIperiod;
        double scale = RSIcaliber;
        if (period is < 5 or > 30) throw new ArgumentOutOfRangeException(nameof(RSIperiod));
        if (!double.IsFinite(scale) || scale is < 10 or > 50)
            throw new ArgumentOutOfRangeException(nameof(RSIcaliber));

        return Calculate(source, period, 50 * scale);
    }

    // Shared Wilder kernel. Public blocks validate their own parameter ranges.
    internal static double[] Calculate(IList<double> source, int period, double magnitude)
    {
        var result = new double[source.Count];
        double previous = double.NaN, net = 0, total = 0, value = 0;
        int count = 0, power = 0;
        for (int i = 0; i < result.Length; i++)
        {
            double current = source[i];
            if (!double.IsFinite(current) || !double.IsFinite(previous))
            {
                previous = current;
                count = power = 0;
                net = total = value = 0;
                result[i] = double.NaN;
                continue;
            }

            // Wilder's first averages use N actual changes. Subsequently
            // keep N times each average; their common factor cancels.
            if (count >= period)
            {
                net -= net / period;
                total -= total / period;
            }
            double delta = current - previous;
            if (power != 0 || !double.IsFinite(delta) ||
                Math.Abs(delta) > 1e150 || (delta != 0 && Math.Abs(delta) < 1e-150) ||
                total is > 0 and < 1e-150)
                delta = Align(current, previous, ref net, ref total, ref power);
            previous = current;
            net += delta;
            total += Math.Abs(delta);
            if (++count < period)
            {
                result[i] = double.NaN;
                continue;
            }

            // The first signed sum telescopes. Use the endpoints to keep a
            // round trip exactly neutral, including after a large excursion.
            if (count == period)
            {
                double start = source[i - period];
                double diff = current - start;
                net = double.IsFinite(diff) ? Math.ScaleB(diff, -power)
                    : Math.ScaleB(current * 0.5 - start * 0.5, 1 - power);
            }

            // RSI - 50 = 50 * (gains - losses) / (gains + losses).
            // A flat bar leaves the ratio unchanged. Before any move it is zero.
            if ((count == period || delta != 0) && total > 0)
                value = magnitude * Math.Clamp(net / total, -1, 1);
            result[i] = value;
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
