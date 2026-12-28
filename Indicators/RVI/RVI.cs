using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Relative Vigor Index (RVI)", "Индекс относительной силы движения (RVI)")]
[HelperName("Relative Vigor Index (RVI)", Language = Constants.En)]
[HelperName("Индекс относительной силы движения (RVI)", Language = Constants.Ru)]
[BlockDescription(nameof(RVI))]
[BlockHelperDescription(nameof(RVI), Constants.Ru)]
[BlockHelperDescription(nameof(RVI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class RVI : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(RVI) + "." + nameof(Length))]
    [BlockHelperDescription(nameof(RVI) + "." + nameof(Length), Constants.Ru)]
    [BlockHelperDescription(nameof(RVI) + "." + nameof(Length), Constants.En)]
    [HandlerParameter(true, "20", Min = "1", Max = "50", Step = "1", EditorMin = "1", EditorMax = "50", Name = "Length", NotOptimized = false)]
    public int Length { get; set; } = 20;

    [HelperName("Previous value", Constants.En)]
    [HelperName("Предыдущее значение", Constants.Ru)]
    [BlockDescription(nameof(RVI) + "." + nameof(Trigger))]
    [BlockHelperDescription(nameof(RVI) + "." + nameof(Trigger), Constants.Ru)]
    [BlockHelperDescription(nameof(RVI) + "." + nameof(Trigger), Constants.En)]
    [HandlerParameter(true, "false", Name = "Trigger", NotOptimized = true)]
    public bool Trigger { get; set; }

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bars = source.Bars;
        int n = Math.Clamp(Length, 1, 50);
        bool previous = Trigger;
        var result = new double[bars.Count];

        // Sum n bars first, then weight four consecutive sums. The two
        // linear filters commute. Their common divisor cancels in the ratio.
        // Prefixes and suffixes of groups of n avoid subtracting expired
        // values, which could leave a nonzero range on a flat window.
        Span<Pair> sums = stackalloc Pair[n];
        Pair prefix = default, last = default, second = default, third = default;
        int offset = 0, count = 0;
        double prior = double.NaN;
        for (int i = 0; i < result.Length; i++)
        {
            result[i] = double.NaN;
            var bar = bars[i];
            if (bar == null || !double.IsFinite(bar.Open) || !double.IsFinite(bar.Close)
                || !double.IsFinite(bar.High) || !double.IsFinite(bar.Low) || bar.High < bar.Low)
            {
                offset = count = 0;
                prefix = last = second = third = default;
                prior = double.NaN;
                continue;
            }

            // Even the largest finite prices fit in two sums of 6 * 50 terms.
            const double scale = 1.0 / 1024;
            var current = new Pair(bar.Close * scale - bar.Open * scale,
                                   bar.High * scale - bar.Low * scale);
            prefix += current;
            sums[offset++] = current;
            count++;
            Pair total = prefix;
            if (offset == n)
            {
                for (int k = n - 2; k > 0; k--) sums[k] += sums[k + 1];
                prefix = default;
                offset = 0;
            }
            else if (count >= n) total += sums[offset];
            if (count < n) continue;

            Pair middle = last + second;
            Pair weighted = (total + third) + (middle + middle);
            third = second;
            second = last;
            last = total;
            if (count < n + 3) continue;

            double value = weighted.Range == 0 ? 0 : weighted.Body / weighted.Range;
            result[i] = previous ? prior : value;
            prior = value;
        }
        return result;
    }

    private readonly record struct Pair(double Body, double Range)
    {
        public static Pair operator +(Pair a, Pair b) => new(a.Body + b.Body, a.Range + b.Range);
    }
}
