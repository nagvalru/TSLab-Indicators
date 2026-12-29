using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Figurelli RSI with Variable Gain", "RSI Фигурелли с переменным усилением")]
[HelperName("Figurelli RSI with Variable Gain", Language = Constants.En)]
[HelperName("RSI Фигурелли с переменным усилением", Language = Constants.Ru)]
[BlockDescription(nameof(FigurelliRSI))]
[BlockHelperDescription(nameof(FigurelliRSI), Constants.Ru)]
[BlockHelperDescription(nameof(FigurelliRSI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FigurelliRSI : IStreamHandler
{
    [HelperName("RSI period", Constants.En)]
    [HelperName("Период RSI", Constants.Ru)]
    [BlockDescription(nameof(FigurelliRSI) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(FigurelliRSI) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(FigurelliRSI) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "120", Min = "10", Max = "300", Step = "10", EditorMin = "10", EditorMax = "300", Name = "Period")]
    public int Period { get; set; } = 120;

    [HelperName("Initial gain", Constants.En)]
    [HelperName("Начальное усиление", Constants.Ru)]
    [BlockDescription(nameof(FigurelliRSI) + "." + nameof(Gain))]
    [BlockHelperDescription(nameof(FigurelliRSI) + "." + nameof(Gain), Constants.Ru)]
    [BlockHelperDescription(nameof(FigurelliRSI) + "." + nameof(Gain), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "10", Step = "1", EditorMin = "0", EditorMax = "10", Name = "Gain")]
    public double Gain { get; set; } = 0;

    [HelperName("Input smoothing", Constants.En)]
    [HelperName("Сглаживание входа", Constants.Ru)]
    [BlockDescription(nameof(FigurelliRSI) + "." + nameof(preSmooth))]
    [BlockHelperDescription(nameof(FigurelliRSI) + "." + nameof(preSmooth), Constants.Ru)]
    [BlockHelperDescription(nameof(FigurelliRSI) + "." + nameof(preSmooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "20", Step = "10", EditorMin = "0", EditorMax = "20", Name = "preSmooth")]
    public int preSmooth { get; set; } = 0;

    [HelperName("Output smoothing", Constants.En)]
    [HelperName("Сглаживание результата", Constants.Ru)]
    [BlockDescription(nameof(FigurelliRSI) + "." + nameof(postSmooth))]
    [BlockHelperDescription(nameof(FigurelliRSI) + "." + nameof(postSmooth), Constants.Ru)]
    [BlockHelperDescription(nameof(FigurelliRSI) + "." + nameof(postSmooth), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "20", Step = "10", EditorMin = "0", EditorMax = "20", Name = "postSmooth")]
    public int postSmooth { get; set; } = 0;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Period;
        if (period is < 10 or > 300) throw new ArgumentOutOfRangeException(nameof(Period));
        if (!double.IsFinite(Gain) || Gain is < 0 or > 10) throw new ArgumentOutOfRangeException(nameof(Gain));
        if (preSmooth is < 0 or > 20) throw new ArgumentOutOfRangeException(nameof(preSmooth));
        if (postSmooth is < 0 or > 20) throw new ArgumentOutOfRangeException(nameof(postSmooth));

        // Use the same Wilder seed, gap handling and long-flat-run arithmetic
        // as CenteredWilderRSI. Request the signed ratio (RSI - 50) / 50.
        var input = preSmooth > 1 ? Average(source, preSmooth) : source;
        var line = CenteredWilderRSI.Calculate(input, period, 1);

        // Integer division and the decreasing gain are features of this
        // variant. Count clips instead of repeatedly subtracting 0.1.
        double initial = Gain < 1 ? period / 5 : Gain;
        double gain = initial;
        int clips = 0;
        for (int i = 0; i < line.Length; i++)
        {
            double ratio = line[i];
            if (double.IsNaN(ratio))
            {
                clips = 0;
                gain = initial;
                continue;
            }

            // Test the unsmoothed value. Merely touching a limit does not
            // reduce gain. Any reduction affects the following bars only.
            // Compare ratios directly, before scaling by 50. For example,
            // 10/69 at a gain of 6.9 is an exact touch. Two rounded products
            // can otherwise trigger an extra reduction on every later bar.
            double limit = 10 / (gain * 10);
            double distance = Math.Abs(ratio);
            if (distance >= limit)
            {
                line[i] = ratio > 0 ? 100 : 0;
                if (distance > limit)
                    gain = Math.Max(1, (double)((decimal)initial - ++clips / 10m));
            }
            else
            {
                line[i] = Math.Clamp(50 + 50 * (ratio * gain), 0, 100);
            }
        }
        return postSmooth > 1 ? Average(line, postSmooth) : line;
    }

    private static double[] Average(IList<double> values, int length)
    {
        // At most 20 observations. Recompute the short window with compensated
        // summation so an old outlier cannot leave a permanent rounding error.
        var result = new double[values.Count];
        int start = 0;
        for (int i = 0; i < result.Length; i++)
        {
            if (!double.IsFinite(values[i]))
            {
                start = i + 1;
                result[i] = double.NaN;
                continue;
            }

            start = Math.Max(start, i - length + 1);
            double origin = values[start];
            double sum = 0, correction = 0;
            for (int j = start + 1; j <= i; j++)
            {
                double x = values[j] - origin, next = sum + x;
                correction += Math.Abs(sum) >= Math.Abs(x) ? (sum - next) + x : (x - next) + sum;
                sum = next;
            }
            double mean = origin + (sum + correction) / (i - start + 1);
            if (!double.IsFinite(mean))
            {
                // A finite mean may still have an overflowing numerator.
                sum = 0;
                for (int j = start; j <= i; j++) sum += values[j] / 32;
                mean = Math.Clamp(sum / (i - start + 1), -double.MaxValue / 32, double.MaxValue / 32) * 32;
            }
            result[i] = mean;
        }
        return result;
    }
}
