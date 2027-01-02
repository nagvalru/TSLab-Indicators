using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Ehlers Super Passband Filter", "Фильтр Элерса (Super Passband)")]
[HelperName("Ehlers Super Passband Filter", Language = Constants.En)]
[HelperName("Фильтр Элерса (Super Passband)", Language = Constants.Ru)]
[BlockDescription(nameof(EhlersSuperPassbandFilter))]
[BlockHelperDescription(nameof(EhlersSuperPassbandFilter), Constants.Ru)]
[BlockHelperDescription(nameof(EhlersSuperPassbandFilter), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class EhlersSuperPassbandFilter : IStreamHandler
{
    [HelperName("Fast period", Constants.En)]
    [HelperName("Короткий период", Constants.Ru)]
    [BlockDescription(nameof(EhlersSuperPassbandFilter) + "." + nameof(FastPeriod))]
    [BlockHelperDescription(nameof(EhlersSuperPassbandFilter) + "." + nameof(FastPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersSuperPassbandFilter) + "." + nameof(FastPeriod), Constants.En)]
    [HandlerParameter(true, "20", Min = "3", Max = "200", Step = "1", EditorMin = "3")]
    public int FastPeriod { get; set; } = 20;

    [HelperName("Slow period", Constants.En)]
    [HelperName("Длинный период", Constants.Ru)]
    [BlockDescription(nameof(EhlersSuperPassbandFilter) + "." + nameof(SlowPeriod))]
    [BlockHelperDescription(nameof(EhlersSuperPassbandFilter) + "." + nameof(SlowPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(EhlersSuperPassbandFilter) + "." + nameof(SlowPeriod), Constants.En)]
    [HandlerParameter(true, "40", Min = "4", Max = "200", Step = "1", EditorMin = "4")]
    public int SlowPeriod { get; set; } = 40;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int fast = FastPeriod, slow = SlowPeriod;
        // A period of two gives a pole at -1.5, so a single step grows without bound.
        if (fast < 3) throw new ArgumentOutOfRangeException(nameof(FastPeriod));
        if (slow <= fast) throw new ArgumentOutOfRangeException(nameof(SlowPeriod));

        var result = new double[source.Count];
        if (result.Length == 0) return result;

        // Difference of two exponential smoothings, both seeded at the first
        // price. Factor the recurrence into two first-order stages on changes.
        // This avoids subtracting two rounded levels, including on flat input.
        double fastPole = (fast - 5.0) / fast;
        double slowPole = (slow - 5.0) / slow;
        double gain = 5.0 * (slow - fast) / ((double)fast * slow);
        double previous = Price(source[0]), drive = 0, output = 0;
        int shift = 0;

        for (int i = 1; i < result.Length; i++)
        {
            double price = Price(source[i]);
            // Rebase by exact powers of two before subtracting extreme prices.
            // Keep the states scaled even if the true output of one bar is
            // outside the double range, so later finite readings can recover.
            double peak = Math.Max(Math.Abs(previous), Math.Abs(price));
            if (peak > 1e270 || peak < 1e-250 || shift != 0)
            {
                int next = peak > 1e270 ? -128 : 0;
                if (peak < 1e-250 && Math.Max(Math.Abs(drive), Math.Abs(output)) < 1e200)
                    next = 128;
                if (next != shift)
                {
                    if (next > shift && Math.Max(Math.Abs(drive), Math.Abs(output)) > 1e210)
                        next = shift;
                    drive = Math.ScaleB(drive, next - shift);
                    output = Math.ScaleB(output, next - shift);
                    shift = next;
                }
            }

            double change = shift == 0 ? price - previous
                : Math.ScaleB(price, shift) - Math.ScaleB(previous, shift);
            drive = Math.FusedMultiplyAdd(fastPole, drive, gain * change);
            output = Math.FusedMultiplyAdd(slowPole, output, drive);
            result[i] = shift == 0 ? output : Math.ScaleB(output, -shift);
            previous = price;
        }
        return result;
    }

    private static double Price(double x) => double.IsNaN(x) ? 0 : x;
}
