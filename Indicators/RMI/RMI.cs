using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Relative Momentum Index (RMI)", "Индекс относительного импульса (RMI)")]
[HelperName("Relative Momentum Index (RMI)", Language = Constants.En)]
[HelperName("Индекс относительного импульса (RMI)", Language = Constants.Ru)]
[BlockDescription(nameof(RMI))]
[BlockHelperDescription(nameof(RMI), Constants.Ru)]
[BlockHelperDescription(nameof(RMI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class RMI : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Comparison interval", Constants.En)]
    [HelperName("Интервал сравнения", Constants.Ru)]
    [BlockDescription(nameof(RMI) + "." + nameof(MOMperiod))]
    [BlockHelperDescription(nameof(RMI) + "." + nameof(MOMperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(RMI) + "." + nameof(MOMperiod), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20", Name = "MOMperiod", NotOptimized = false)]
    public int MOMperiod { get; set; } = 5;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(RMI) + "." + nameof(RMIperiod))]
    [BlockHelperDescription(nameof(RMI) + "." + nameof(RMIperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(RMI) + "." + nameof(RMIperiod), Constants.En)]
    [HandlerParameter(true, "14", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20", Name = "RMIperiod", NotOptimized = false)]
    public int RMIperiod { get; set; } = 14;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int lag = Math.Clamp(MOMperiod, 1, 20);
        int period = Math.Clamp(RMIperiod, 1, 20);
        int first = lag + period - 1;
        var output = new double[source.Count];
        int start = 0, exponent = 0;
        double up = 0, down = 0, last = double.NaN;

        for (int i = 0; i < output.Length; i++)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                start = i + 1;
                up = down = 0;
                exponent = 0;
                last = double.NaN;
            }
            int age = i - start;
            if (age >= lag)
            {
                // Both totals are period times Wilder's averages. The common
                // multiplier cancels in the ratio. Seed with a full period.
                if (age > first)
                {
                    up -= up / period;
                    down -= down / period;
                }

                double prior = source[i - lag];
                double delta = price - prior;
                if (exponent != 0 || !double.IsFinite(delta) ||
                    Math.Abs(delta) > 1e150 || (delta != 0 && Math.Abs(delta) < 1e-150) ||
                    (up + down > 0 && up + down < 1e-150))
                    delta = Align(price, prior, ref up, ref down, ref exponent);

                if (delta > 0) up += delta;
                else if (delta < 0) down -= delta;

                // A zero change after the seed leaves the ratio unchanged.
                // With no earlier ratio, a flat series stays undefined.
                if (age >= first && (age == first || delta != 0) && up + down > 0)
                    last = down == 0 ? 100 : Math.Min(100, 100 * up / (up + down));
            }
            output[i] = last;
        }
        return output;
    }

    // Keep a common power of two for extreme inputs and long flat sections.
    // Halve before subtracting opposite signs if the difference overflows.
    private static double Align(double price, double prior, ref double up, ref double down, ref int exponent)
    {
        double delta = price - prior;
        int offset = 0;
        if (!double.IsFinite(delta))
        {
            delta = price * 0.5 - prior * 0.5;
            offset = 1;
        }
        double largest = Math.Max(up, down);
        if (largest == 0 && delta == 0) return 0;
        int oldPower = largest > 0 ? Math.ILogB(largest) + exponent : int.MinValue;
        int newPower = delta != 0 ? Math.ILogB(Math.Abs(delta)) + offset : int.MinValue;
        int next = Math.Max(oldPower, newPower);
        if (next is >= -400 and <= 400) next = 0;
        up = Math.ScaleB(up, exponent - next);
        down = Math.ScaleB(down, exponent - next);
        exponent = next;
        return Math.ScaleB(delta, offset - next);
    }
}
