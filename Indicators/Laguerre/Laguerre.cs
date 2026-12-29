using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Laguerre RSI", "RSI Лагерра")]
[HelperName("Laguerre RSI", Language = Constants.En)]
[HelperName("RSI Лагерра", Language = Constants.Ru)]
[BlockDescription(nameof(Laguerre))]
[BlockHelperDescription(nameof(Laguerre), Constants.Ru)]
[BlockHelperDescription(nameof(Laguerre), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class Laguerre : IStreamHandler
{
    [HelperName("Gamma", Constants.En)]
    [HelperName("Гамма", Constants.Ru)]
    [BlockDescription(nameof(Laguerre) + "." + nameof(Gamma))]
    [BlockHelperDescription(nameof(Laguerre) + "." + nameof(Gamma), Constants.Ru)]
    [BlockHelperDescription(nameof(Laguerre) + "." + nameof(Gamma), Constants.En)]
    [HandlerParameter(true, "0.7", Min = "0", Max = "1", Step = "0.1", EditorMin = "0", EditorMax = "1", Name = "Gamma")]
    public double Gamma { get; set; } = 0.7;

    [HelperName("Smoothing", Constants.En)]
    [HelperName("Сглаживание", Constants.Ru)]
    [BlockDescription(nameof(Laguerre) + "." + nameof(Smooth))]
    [BlockHelperDescription(nameof(Laguerre) + "." + nameof(Smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(Laguerre) + "." + nameof(Smooth), Constants.En)]
    [HandlerParameter(true, "1", Min = "0", Max = "25", Step = "1", EditorMin = "0", EditorMax = "25", Name = "Smooth")]
    public int Smooth { get; set; } = 1;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        double g = Gamma;
        int length = Smooth;
        if (!double.IsFinite(g) || g < 0 || g > 1)
            throw new ArgumentOutOfRangeException(nameof(Gamma));
        if (length is < 0 or > 25)
            throw new ArgumentOutOfRangeException(nameof(Smooth));

        // Restore the intended tenth after the panel adds 0.1 repeatedly.
        // In particular, 0.9999999999999999 must not turn a fixed filter
        // into one that reports movement. Preserve off-grid inputs.
        double tick = Math.Round(g, 1);
        if (Math.Abs(g - tick) <= 4 * (Math.BitIncrement(1d) - 1d)) g = tick;

        var result = new double[source.Count];
        int start = 0, power = 0;
        double previous = 0, rsi = 50;
        // Track the price minus L0 and the three adjacent stage differences.
        // This avoids subtracting two rounded price levels on a quiet market.
        double lag = 0, a = 0, b = 0, c = 0;
        for (int i = 0; i < result.Length; i++)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                Finish(result.AsSpan(start, i - start), length);
                result[i] = double.NaN;
                start = i + 1;
                continue;
            }

            // Seed all stages at the first valid price. At gamma = 1 they
            // never move, so a change of the price alone has no effect.
            if (i == start || g == 1)
            {
                previous = price;
                power = 0;
                lag = a = b = c = 0;
                result[i] = rsi = 50;
                continue;
            }
            double step = price - previous;
            if (power != 0 || !double.IsFinite(step) || Math.Abs(step) > 1e150 ||
                (step != 0 && Math.Abs(step) < 1e-150) ||
                (step == 0 && Math.Abs(lag) < 1e-150))
                step = Align(price, previous, ref power, ref lag, ref a, ref b, ref c);
            previous = price;

            // If L0 moves by v, new L0 - L1 = v + g * (old L0 - L1 + v).
            // L1 itself moves by (1 - g) * (old L0 - L1) - g * v.
            double v0 = (1 - g) * (lag + step);
            lag = g * (lag + step);
            double v1 = (1 - g) * a - g * v0;
            double v2 = (1 - g) * b - g * v1;
            a = v0 + g * (a + v0);
            b = v1 + g * (b + v1);
            c = v2 + g * (c + v2);
            double up = Math.Max(0, a) + Math.Max(0, b) + Math.Max(0, c);
            double down = Math.Max(0, -a) + Math.Max(0, -b) + Math.Max(0, -c);
            // Ehlers retains the last raw reading when all stages coincide.
            if (up + down > 0) rsi = 100 * (up / (up + down));
            result[i] = rsi;
        }
        Finish(result.AsSpan(start), length);
        return result;
    }

    private static void Finish(Span<double> data, int length)
    {
        // Phase +100 can overshoot. Preserve the actual smoothed series.
        if (length > 0 && data.Length > length + 60)
            PhaseSmoother.Apply(data, length, 100, seedBars: 0);
    }

    // All differences share a binary scale. Their ratio is unchanged even
    // when subtracting opposite extremes or tracking a long, decaying tail.
    private static double Align(double price, double previous, ref int power,
        ref double lag, ref double a, ref double b, ref double c)
    {
        double step = price - previous;
        int offset = 0;
        if (!double.IsFinite(step))
        {
            step = price * 0.5 - previous * 0.5;
            offset = 1;
        }
        double size = Math.Max(Math.Max(Math.Abs(a), Math.Abs(b)), Math.Max(Math.Abs(lag), Math.Abs(c)));
        if (step == 0 && size == 0) return 0;
        int target = Math.Max(step == 0 ? int.MinValue : Math.ILogB(Math.Abs(step)) + offset,
            size == 0 ? int.MinValue : Math.ILogB(size) + power);
        if (target is >= -400 and <= 400) target = 0;
        if (target != power)
        {
            lag = Math.ScaleB(lag, power - target);
            a = Math.ScaleB(a, power - target);
            b = Math.ScaleB(b, power - target);
            c = Math.ScaleB(c, power - target);
            power = target;
        }
        return Math.ScaleB(step, offset - target);
    }
}
