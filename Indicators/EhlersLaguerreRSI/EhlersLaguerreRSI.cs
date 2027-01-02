using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Laguerre RSI with Two Smoothing Stages", "RSI Лагерра с двумя этапами сглаживания")]
[HelperName("Laguerre RSI with Two Smoothing Stages", Language = Constants.En)]
[HelperName("RSI Лагерра с двумя этапами сглаживания", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersLaguerreRSI))]
[BlockHelperDescription(nameof(EhlersLaguerreRSI), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersLaguerreRSI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersLaguerreRSI : IStreamHandler
{
    [HelperName("Gamma", Constants.En)]
    [HelperName("Гамма", Constants.Ru)]
    [BlockDescription(nameof(EhlersLaguerreRSI) + "." + nameof(Gamma))]
    [BlockHelperDescription(nameof(EhlersLaguerreRSI) + "." + nameof(Gamma), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersLaguerreRSI) + "." + nameof(Gamma), Constants.En)]
    [HandlerParameter(true, "0.8", Min = "0", Max = "1", Step = "0.1", EditorMin = "0", EditorMax = "1", Name = "Gamma")]
    public double Gamma { get; set; } = 0.8;

    [HelperName("Input smoothing", Constants.En)]
    [HelperName("Сглаживание входа", Constants.Ru)]
    [BlockDescription(nameof(EhlersLaguerreRSI) + "." + nameof(PreSmooth))]
    [BlockHelperDescription(nameof(EhlersLaguerreRSI) + "." + nameof(PreSmooth), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersLaguerreRSI) + "." + nameof(PreSmooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "20", Step = "1", EditorMin = "0", EditorMax = "20", Name = "PreSmooth")]
    public int PreSmooth { get; set; }

    [HelperName("Output smoothing", Constants.En)]
    [HelperName("Сглаживание выхода", Constants.Ru)]
    [BlockDescription(nameof(EhlersLaguerreRSI) + "." + nameof(PostSmooth))]
    [BlockHelperDescription(nameof(EhlersLaguerreRSI) + "." + nameof(PostSmooth), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersLaguerreRSI) + "." + nameof(PostSmooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "20", Step = "1", EditorMin = "0", EditorMax = "20", Name = "PostSmooth")]
    public int PostSmooth { get; set; }

    [HelperName("Scale from 0 to 100", Constants.En)]
    [HelperName("Шкала от 0 до 100", Constants.Ru)]
    [BlockDescription(nameof(EhlersLaguerreRSI) + "." + nameof(Percent))]
    [BlockHelperDescription(nameof(EhlersLaguerreRSI) + "." + nameof(Percent), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersLaguerreRSI) + "." + nameof(Percent), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "Percent")]
    public bool Percent { get; set; }

    [HelperName("Keep previous value", Constants.En)]
    [HelperName("Сохранять предыдущее значение", Constants.Ru)]
    [BlockDescription(nameof(EhlersLaguerreRSI) + "." + nameof(HoldPrevious))]
    [BlockHelperDescription(nameof(EhlersLaguerreRSI) + "." + nameof(HoldPrevious), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersLaguerreRSI) + "." + nameof(HoldPrevious), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "HoldPrevious")]
    public bool HoldPrevious { get; set; }

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        double g = Gamma;
        int pre = PreSmooth, post = PostSmooth;
        bool hold = HoldPrevious;
        double scale = Percent ? 100 : 1;
        // A trip across the control pane in tenths must reach both endpoints.
        double tick = Math.Round(g, 1);
        if (Math.Abs(g - tick) <= 4 * (Math.BitIncrement(1d) - 1d)) g = tick;
        if (!double.IsFinite(g) || g < 0 || g > 1)
            throw new ArgumentOutOfRangeException(nameof(Gamma));
        if (pre is < 0 or > 20) throw new ArgumentOutOfRangeException(nameof(PreSmooth));
        if (post is < 0 or > 20) throw new ArgumentOutOfRangeException(nameof(PostSmooth));

        var result = new double[source.Count];
        int start = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            double value = source[i];
            if (double.IsFinite(value)) result[i] = value;
            else
            {
                Calculate(result.AsSpan(start, i - start), g, pre, post, hold, scale);
                result[i] = double.NaN;
                start = i + 1;
            }
        }
        Calculate(result.AsSpan(start), g, pre, post, hold, scale);
        return result;
    }

    private static void Calculate(Span<double> data, double g, int pre, int post, bool hold, double scale)
    {
        if (data.IsEmpty) return;
        Smooth(data, pre);
        // All four stages start at the first observation. No artificial
        // change from a zero price is included in the first reading.
        double previous = data[0], ratio = hold ? 0 : 0.5;
        int power = 0;
        double lag = 0, a = 0, b = 0, c = 0;
        for (int i = 0; i < data.Length; ++i)
        {
            double price = data[i];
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
            // Only exact equality means that there was no movement.
            // Retain the unfiltered ratio, never a post-smoothed value.
            if (up + down > 0) ratio = up / (up + down);
            else if (!hold) ratio = 0.5;
            data[i] = scale * ratio;
        }
        Smooth(data, post);
    }

    private static void Smooth(Span<double> data, int length)
    {
        // Zero bypasses this stage. A positive length selects the same
        // phase +100 JMA as the separate block, including its initial bars.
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
