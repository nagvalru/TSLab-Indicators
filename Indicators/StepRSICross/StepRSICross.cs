using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Step RSI Crossovers", "Пересечения ступенчатого RSI")]
[HelperName("Step RSI Crossovers", Language = Constants.En)]
[HelperName("Пересечения ступенчатого RSI", Language = Constants.Ru)]
[BlockDescription(nameof(StepRSICross))]
[BlockHelperDescription(nameof(StepRSICross), Constants.Ru)]
[BlockHelperDescription(nameof(StepRSICross), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class StepRSICross : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("RSI period", Constants.En)]
    [HelperName("Период RSI", Constants.Ru)]
    [BlockDescription(nameof(StepRSICross) + "." + nameof(RSIperiod))]
    [BlockHelperDescription(nameof(StepRSICross) + "." + nameof(RSIperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(StepRSICross) + "." + nameof(RSIperiod), Constants.En)]
    [HandlerParameter(true, "14", Min = "5", Max = "30", Step = "1", EditorMin = "5", EditorMax = "30", Name = "RSIperiod")]
    public int RSIperiod { get; set; } = 14;

    [HelperName("Step", Constants.En)]
    [HelperName("Шаг", Constants.Ru)]
    [BlockDescription(nameof(StepRSICross) + "." + nameof(StepSize))]
    [BlockHelperDescription(nameof(StepRSICross) + "." + nameof(StepSize), Constants.Ru)]
    [BlockHelperDescription(nameof(StepRSICross) + "." + nameof(StepSize), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20", Name = "StepSize")]
    public int StepSize { get; set; } = 5;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(StepRSICross) + "." + nameof(Smooth))]
    [BlockHelperDescription(nameof(StepRSICross) + "." + nameof(Smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(StepRSICross) + "." + nameof(Smooth), Constants.En)]
    [HandlerParameter(true, "1", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20", Name = "Smooth")]
    public int Smooth { get; set; } = 1;

    [HelperName("Windowed RSI", Constants.En)]
    [HelperName("RSI по окну", Constants.Ru)]
    [BlockDescription(nameof(StepRSICross) + "." + nameof(Mode1))]
    [BlockHelperDescription(nameof(StepRSICross) + "." + nameof(Mode1), Constants.Ru)]
    [BlockHelperDescription(nameof(StepRSICross) + "." + nameof(Mode1), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "Mode1")]
    public bool Mode1 { get; set; } = false;

    [HelperName("Smoothed RSI", Constants.En)]
    [HelperName("Сглаженный RSI", Constants.Ru)]
    [BlockDescription(nameof(StepRSICross) + "." + nameof(StepRSIfast))]
    [BlockHelperDescription(nameof(StepRSICross) + "." + nameof(StepRSIfast), Constants.Ru)]
    [BlockHelperDescription(nameof(StepRSICross) + "." + nameof(StepRSIfast), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "StepRSIfast")]
    public bool StepRSIfast { get; set; } = false;

    [HelperName("Crossover signals", Constants.En)]
    [HelperName("Сигналы пересечения", Constants.Ru)]
    [BlockDescription(nameof(StepRSICross) + "." + nameof(GetSignals))]
    [BlockHelperDescription(nameof(StepRSICross) + "." + nameof(GetSignals), Constants.Ru)]
    [BlockHelperDescription(nameof(StepRSICross) + "." + nameof(GetSignals), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "GetSignals")]
    public bool GetSignals { get; set; } = false;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Math.Clamp(RSIperiod, 5, 30);
        int step = Math.Clamp(StepSize, 1, 20);
        int length = Math.Clamp(Smooth, 1, 20);
        bool signals = GetSignals, smooth = StepRSIfast;
        if (!Mode1 && !signals)
            return StepRSI.Calculate(source, period, smooth ? 0 : step, length);

        // Always use private arrays. A cached RSI may belong to a different
        // instance of this block or to the standard RSI in the same graph.
        double[] rsi = Mode1 ? WindowedRsi(source, period) : StepRSI.Calculate(source, period, 0, 0);
        var levels = signals ? new double[rsi.Length] : rsi;
        int start = 0;
        while (start < rsi.Length)
        {
            if (!double.IsFinite(rsi[start]))
            {
                levels[start++] = double.NaN;
                continue;
            }

            int end = start;
            double level = 50;
            while (end < rsi.Length && double.IsFinite(rsi[end]))
            {
                if (signals || !smooth)
                {
                    level = Math.Clamp(level, rsi[end] - step, rsi[end] + step);
                    levels[end] = level;
                }
                ++end;
            }

            if (signals || smooth)
                StepRSI.SmoothRun(rsi.AsSpan(start, end - start), length);
            if (signals)
            {
                // Both comparisons must be strict. A tie breaks the crossing.
                int previous = 0;
                for (int i = start; i < end; ++i)
                {
                    int side = rsi[i].CompareTo(levels[i]);
                    levels[i] = side * previous < 0 ? side : 0;
                    previous = side;
                }
            }
            start = end;
        }
        return levels;
    }

    private static double[] WindowedRsi(IList<double> source, int period)
    {
        var output = new double[source.Count];
        int start = 0;
        for (int i = 0; i < output.Length; ++i)
        {
            if (!double.IsFinite(source[i]))
            {
                output[i] = double.NaN;
                start = i + 1;
                continue;
            }
            if (i - start < period)
            {
                output[i] = 50;
                continue;
            }

            // Recompute at most 30 changes: old moves leave the window
            // completely, even after a very large jump. Scale both sums
            // together if subtracting or adding could overflow.
            double gain = 0, loss = 0;
            bool large = false;
            for (int j = i - period + 1; j <= i; ++j)
            {
                double x = source[j], y = source[j - 1];
                if (!large && (Math.Abs(x) > 1e300 || Math.Abs(y) > 1e300))
                {
                    gain /= 8192;
                    loss /= 8192;
                    large = true;
                }
                double change = large ? x / 8192 - y / 8192 : x - y;
                if (change > 0) gain += change;
                else loss -= change;
            }
            double total = gain + loss;
            output[i] = total == 0 ? 50 : loss == 0 ? 100 : 100 * gain / total;
        }
        return output;
    }
}
