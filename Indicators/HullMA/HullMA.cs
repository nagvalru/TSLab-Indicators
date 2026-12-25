using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Hull Moving Average (vvTSLtools)", "Средняя Халла (vvTSLtools)")]
[HelperName("Hull Moving Average (vvTSLtools)", Language = Constants.En)]
[HelperName("Средняя Халла (vvTSLtools)", Language = Constants.Ru)]
[BlockDescription(nameof(HullMA))]
[BlockHelperDescription(nameof(HullMA), Constants.Ru)]
[BlockHelperDescription(nameof(HullMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class HullMA : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(HullMA) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(HullMA) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(HullMA) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "10", Min = "1", Max = "50", Step = "1")]
    public int Period { get; set; } = 10;

    [HelperName("Speed", Constants.En)]
    [HelperName("Скорость", Constants.Ru)]
    [BlockDescription(nameof(HullMA) + "." + nameof(Speed))]
    [BlockHelperDescription(nameof(HullMA) + "." + nameof(Speed), Constants.Ru)]
    [BlockHelperDescription(nameof(HullMA) + "." + nameof(Speed), Constants.En)]
    [HandlerParameter(true, "2", Min = "0", Max = "5", Step = "0.1")]
    public double Speed { get; set; } = 2;

    [HelperName("Reduce lag", Constants.En)]
    [HelperName("Сократить запаздывание", Constants.Ru)]
    [BlockDescription(nameof(HullMA) + "." + nameof(Zerolag))]
    [BlockHelperDescription(nameof(HullMA) + "." + nameof(Zerolag), Constants.Ru)]
    [BlockHelperDescription(nameof(HullMA) + "." + nameof(Zerolag), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true)]
    public bool Zerolag { get; set; }

    public IList<double> Execute(IList<double> source)
    {
        if (source is null || source.Count == 0) return Array.Empty<double>();
        int count = source.Count;
        var result = new double[count];
        Array.Fill(result, double.NaN);

        int n = Period;
        double speed = Speed;
        if (n <= 0 || n >= count || speed <= 0 || !double.IsFinite(speed)) return result;
        // vvTSLtools rounds halfway cases to even. Check before narrowing a huge ratio.
        double length = Math.Round(n / speed, MidpointRounding.ToEven);
        if (length < 1 || length >= count) return result;
        int fast = (int)length;
        int smooth = (int)Math.Round(Math.Sqrt(n));
        int longest = Math.Max(n, fast);
        long span = (long)longest + smooth - 2;
        bool twice = Zerolag;
        // The original starts its first input window at index 1. Never seed earlier
        // samples with a later price. Each pass needs 'span' more bars from its start.
        if (1 + (twice ? 2 : 1) * span >= count) return result;
        var work = new double[count];
        Pass(source, result, work, 1, n, fast, smooth);
        if (!twice) return result;

        // H(H(x)) uses only complete values from the first pass. Compute the
        // intermediate series before replacing H(x) in place with 2H(x) - H(H(x)).
        int first = 1 + (int)span;
        Pass(result, result, work, first, n, fast, smooth, compensate: true);
        Array.Fill(result, double.NaN, 0, first + (int)span);
        return result;
    }

    private static void Pass(IList<double> input, double[] output, double[] work,
        int start, int n, int fast, int smooth, bool compensate = false)
    {
        int begin = start + Math.Max(n, fast) - 1;
        for (int i = begin; i < work.Length; ++i)
            work[i] = 2 * Weighted(input, i, fast) - Weighted(input, i, n);
        for (int i = begin + smooth - 1; i < output.Length; ++i)
        {
            double hull = Weighted(work, i, smooth);
            double value = compensate ? 2 * output[i] - hull : hull;
            output[i] = double.IsFinite(value) ? value : double.NaN;
        }
    }

    // Recompute each finite window in time order. This avoids cumulative drift
    // and lets missing samples leave the calculation once the window passes them.
    private static double Weighted(IList<double> input, int end, int length)
    {
        double sum = 0;
        int start = end - length + 1;
        for (int j = 0; j < length; j++) sum += (j + 1) * input[start + j];
        return sum / (length * (length + 1.0) / 2);
    }
}
