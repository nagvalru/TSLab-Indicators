using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Change in JFatl (JFatlSpeed)", "Изменение линии JFatl (JFatlSpeed)")]
[HelperName("Change in JFatl (JFatlSpeed)", Language = Constants.En)]
[HelperName("Изменение линии JFatl (JFatlSpeed)", Language = Constants.Ru)]
[BlockDescription(nameof(JFatlSpeed))]
[BlockHelperDescription(nameof(JFatlSpeed), Constants.Ru)]
[BlockHelperDescription(nameof(JFatlSpeed), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class JFatlSpeed : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("JFatl period", Constants.En)]
    [HelperName("Период JFatl", Constants.Ru)]
    [BlockDescription(nameof(JFatlSpeed) + "." + nameof(Length))]
    [BlockHelperDescription(nameof(JFatlSpeed) + "." + nameof(Length), Constants.Ru)]
    [BlockHelperDescription(nameof(JFatlSpeed) + "." + nameof(Length), Constants.En)]
    [HandlerParameter(true, "8", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20")]
    public int Length { get; set; } = 8;

    [HelperName("Lookback", Constants.En)]
    [HelperName("Интервал сравнения", Constants.Ru)]
    [BlockDescription(nameof(JFatlSpeed) + "." + nameof(MOMPeriod))]
    [BlockHelperDescription(nameof(JFatlSpeed) + "." + nameof(MOMPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(JFatlSpeed) + "." + nameof(MOMPeriod), Constants.En)]
    [HandlerParameter(true, "1", Min = "1", Max = "50", Step = "1", EditorMin = "1", EditorMax = "50")]
    public int MOMPeriod { get; set; } = 1;

    [HelperName("Change smoothing", Constants.En)]
    [HelperName("Сглаживание разности", Constants.Ru)]
    [BlockDescription(nameof(JFatlSpeed) + "." + nameof(Smooth))]
    [BlockHelperDescription(nameof(JFatlSpeed) + "." + nameof(Smooth), Constants.Ru)]
    [BlockHelperDescription(nameof(JFatlSpeed) + "." + nameof(Smooth), Constants.En)]
    [HandlerParameter(true, "2", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20")]
    public int Smooth { get; set; } = 2;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = Length, lag = MOMPeriod, smooth = Smooth;
        if (period is < 1 or > 20) throw new ArgumentOutOfRangeException(nameof(Length));
        if (lag is < 1 or > 50) throw new ArgumentOutOfRangeException(nameof(MOMPeriod));
        if (smooth is < 1 or > 20) throw new ArgumentOutOfRangeException(nameof(Smooth));
        if (source.Count == 0) return Array.Empty<double>();

        // Use the actual line, including its initial bars. Backfilling with
        // sample 39 distorts the input to the second adaptive filter.
        var line = new JFatl { Length = period, Phase = 100 }.Execute(source);
        var changes = new double[line.Count];
        int start = 0;
        bool flat = true;
        for (int i = 0; i <= changes.Length; ++i)
        {
            if (i < changes.Length && double.IsFinite(line[i]))
            {
                // The published FATL coefficients sum to 0.9999999999.
                // A constant prefix must not produce an impulse at bar 40.
                // Preserve genuine filter movement when prices later pause.
                flat &= source[i] == source[start];
                double delta = flat ? 0 : line[i] - line[Math.Max(start, i - lag)];
                if (double.IsFinite(delta))
                {
                    changes[i] = delta;
                    continue;
                }
            }

            // JMA, phase 100, independently for each uninterrupted series.
            if (i - start > 60 + smooth)
                PhaseSmoother.Apply(changes.AsSpan(start, i - start), smooth, 100, seedBars: 0);
            if (i < changes.Length) changes[i] = double.NaN;
            start = i + 1;
            flat = true;
        }
        return changes;
    }
}
