using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Step RSI", "Ступенчатый RSI")]
[HelperName("Step RSI", Language = Constants.En)]
[HelperName("Ступенчатый RSI", Language = Constants.Ru)]
[BlockDescription(nameof(StepRSI))]
[BlockHelperDescription(nameof(StepRSI), Constants.Ru)]
[BlockHelperDescription(nameof(StepRSI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class StepRSI : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("RSI period", Constants.En)]
    [HelperName("Период RSI", Constants.Ru)]
    [BlockDescription(nameof(StepRSI) + "." + nameof(RSIperiod))]
    [BlockHelperDescription(nameof(StepRSI) + "." + nameof(RSIperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(StepRSI) + "." + nameof(RSIperiod), Constants.En)]
    [HandlerParameter(true, "14", Min = "5", Max = "30", Step = "1", EditorMin = "5", EditorMax = "30", Name = "RSIperiod")]
    public int RSIperiod { get; set; } = 14;

    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(StepRSI) + "." + nameof(Smooth))]
    [BlockHelperDescription(nameof(StepRSI) + "." + nameof(Smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(StepRSI) + "." + nameof(Smooth), Constants.En)]
    [HandlerParameter(true, "3", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20", Name = "Smooth")]
    public int Smooth { get; set; } = 3;

    [HelperName("Fast line", Constants.En)]
    [HelperName("Быстрая линия", Constants.Ru)]
    [BlockDescription(nameof(StepRSI) + "." + nameof(StepRSIfast))]
    [BlockHelperDescription(nameof(StepRSI) + "." + nameof(StepRSIfast), Constants.Ru)]
    [BlockHelperDescription(nameof(StepRSI) + "." + nameof(StepRSIfast), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "StepRSIfast")]
    public bool StepRSIfast { get; set; } = false;

    [HelperName("Slow line", Constants.En)]
    [HelperName("Медленная линия", Constants.Ru)]
    [BlockDescription(nameof(StepRSI) + "." + nameof(StepRSIslow))]
    [BlockHelperDescription(nameof(StepRSI) + "." + nameof(StepRSIslow), Constants.Ru)]
    [BlockHelperDescription(nameof(StepRSI) + "." + nameof(StepRSIslow), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "StepRSIslow")]
    public bool StepRSIslow { get; set; } = false;

    [HelperName("Fast step", Constants.En)]
    [HelperName("Шаг быстрой линии", Constants.Ru)]
    [BlockDescription(nameof(StepRSI) + "." + nameof(StepSizeFast))]
    [BlockHelperDescription(nameof(StepRSI) + "." + nameof(StepSizeFast), Constants.Ru)]
    [BlockHelperDescription(nameof(StepRSI) + "." + nameof(StepSizeFast), Constants.En)]
    [HandlerParameter(true, "5", Min = "5", Max = "20", Step = "1", EditorMin = "5", EditorMax = "20", Name = "StepSizeFast")]
    public int StepSizeFast { get; set; } = 5;

    [HelperName("Slow step", Constants.En)]
    [HelperName("Шаг медленной линии", Constants.Ru)]
    [BlockDescription(nameof(StepRSI) + "." + nameof(StepSizeSlow))]
    [BlockHelperDescription(nameof(StepRSI) + "." + nameof(StepSizeSlow), Constants.Ru)]
    [BlockHelperDescription(nameof(StepRSI) + "." + nameof(StepSizeSlow), Constants.En)]
    [HandlerParameter(true, "15", Min = "10", Max = "30", Step = "1", EditorMin = "10", EditorMax = "30", Name = "StepSizeSlow")]
    public int StepSizeSlow { get; set; } = 15;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Math.Clamp(RSIperiod, 5, 30);
        int length = Math.Clamp(Smooth, 1, 20);
        // Keep the original priority when both flags are selected.
        int step = StepRSIfast ? Math.Clamp(StepSizeFast, 5, 20)
            : StepRSIslow ? Math.Clamp(StepSizeSlow, 10, 30) : 0;
        return Calculate(source, period, step, length);
    }

    // A zero step with zero smoothing returns raw RSI for StepRSICross.
    internal static double[] Calculate(IList<double> source, int period, int step, int length)
    {
        var output = new double[source.Count];
        double decay = 1 - 2.0 / (period + 1);
        int start = 0, unit = 0;
        double previous = 0, gains = 0, losses = 0, line = 50, rsi = 50;

        for (int i = 0; i < output.Length; ++i)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                if (step == 0) SmoothRun(output.AsSpan(start, i - start), length);
                output[i] = double.NaN;
                start = i + 1;
                continue;
            }

            // No direction before the first move, even after a gap.
            if (i == start)
            {
                previous = price;
                gains = losses = 0;
                unit = 0;
                output[i] = line = rsi = 50;
                continue;
            }

            double delta = price - previous;
            int shift = 0;
            if (!double.IsFinite(delta))
            {
                delta = price * 0.5 - previous * 0.5;
                shift = 1;
            }
            previous = price;

            // Both EMAs have the same numerator factor, which cancels in
            // RSI. Keep their common scale even through long flat stretches.
            gains *= decay;
            losses *= decay;
            double peak = Math.Max(gains, losses);
            if (peak > 0 && peak < 1e-150)
            {
                gains = Math.ScaleB(gains, 500);
                losses = Math.ScaleB(losses, 500);
                unit = Math.Max(-4000, unit - 500);
            }
            if (delta != 0)
            {
                if (unit != 0 || Math.Abs(delta) > 1e150 || Math.Abs(delta) < 1e-150)
                {
                    int power = Math.ILogB(Math.Abs(delta)) + shift;
                    if (power - unit > 500 || peak == 0)
                    {
                        gains = Math.ScaleB(gains, unit - power);
                        losses = Math.ScaleB(losses, unit - power);
                        unit = power;
                    }
                    delta = Math.ScaleB(delta, shift - unit);
                }
                if (delta > 0) gains += delta;
                else losses -= delta;
                rsi = 100 * (gains / (gains + losses));
            }

            // Project the previous level onto the current RSI band. After
            // rising, RSI must fall by more than two steps to turn the line.
            // A step is a distance, not a rounding increment.
            if (step != 0) line = Math.Clamp(line, rsi - step, rsi + step);
            output[i] = step == 0 ? rsi : line;
        }
        if (step == 0) SmoothRun(output.AsSpan(start), length);
        return output;
    }

    internal static void SmoothRun(Span<double> run, int length)
    {
        // The JMA warm-up passes raw RSI through. Neither step line uses JMA.
        if (length > 0 && run.Length > length + 60)
            PhaseSmoother.Apply(run, length, phase: 100, seedBars: 0);
    }
}
