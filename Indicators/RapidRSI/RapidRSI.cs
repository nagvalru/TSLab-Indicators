using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Rapid RSI", "Быстрый RSI")]
[HelperName("Rapid RSI", Language = Constants.En)]
[HelperName("Быстрый RSI", Language = Constants.Ru)]
[BlockDescription(nameof(RapidRSI))]
[BlockHelperDescription(nameof(RapidRSI), Constants.Ru)]
[BlockHelperDescription(nameof(RapidRSI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class RapidRSI : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(RapidRSI) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(RapidRSI) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(RapidRSI) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "20", Min = "10", Max = "100", Step = "5", EditorMin = "1", Name = "Period")]
    public int Period { get; set; } = 20;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Period;
        if (n < 1) throw new ArgumentOutOfRangeException(nameof(Period));

        // A window of n changes needs n + 1 consecutive finite observations.
        int count = source.Count;
        var result = new double[count];
        Array.Fill(result, double.NaN, 0, Math.Min(n, count));
        if (n >= count) return result;

        // Each window is the tail of one group of n changes and the head
        // of the next. Add only nonnegative amounts: removing a large move
        // by subtraction would erase small moves still inside the window.
        int length = Math.Min(n, count - n);
        Span<Changes> tails = length <= 128 ? stackalloc Changes[length] : new Changes[length];
        for (int first = n; first < count;)
        {
            int take = Math.Min(n, count - first);
            Changes tail = default;
            for (int k = n - 1; k >= 0; --k)
            {
                int bar = first - n + k + 1;
                tail.Add(source[bar - 1], source[bar]);
                if (k < take) tails[k] = tail;
            }

            Changes head = default;
            for (int k = 0; k < take; ++k)
            {
                int bar = first + k;
                if (k != 0) head.Add(source[bar - 1], source[bar]);
                double up = tails[k].Up + head.Up;
                double down = tails[k].Down + head.Down;
                if (double.IsNaN(up + down))
                    result[bar] = double.NaN;
                else if (source[bar] == source[bar - n])
                    result[bar] = 50; // Equal gains and losses, including a flat window.
                else if (double.IsInfinity(up + down))
                    result[bar] = Scaled(source, bar - n, bar);
                else if (up > down * 0.5 && down > up * 0.5)
                {
                    // Near 50, use the exact endpoints instead of subtracting
                    // two accumulated, nearly equal amounts.
                    double net = source[bar] - source[bar - n];
                    result[bar] = 50 + 50 * (net / (up + down));
                }
                else
                    result[bar] = 100 * (up / (up + down));
            }
            first += take;
        }
        return result;
    }

    private struct Changes
    {
        public double Up, Down;

        public void Add(double before, double after)
        {
            if (!double.IsFinite(before) || !double.IsFinite(after))
            {
                Up = double.NaN;
                return;
            }
            double change = after - before;
            if (change > 0) Up += change;
            else Down -= change;
        }
    }

    // Only needed if a difference or a sum overflows despite finite inputs.
    // The same power of two cancels from the numerator and denominator.
    private static double Scaled(IList<double> source, int first, int last)
    {
        double scale = Math.ScaleB(1.0, -33); // At most Int32.MaxValue changes.
        Changes changes = default;
        for (int i = first; i < last; ++i)
            changes.Add(source[i] * scale, source[i + 1] * scale);
        return 100 * (changes.Up / (changes.Up + changes.Down));
    }
}
