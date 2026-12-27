using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Skewness", "Асимметрия")]
[HelperName("Skewness", Language = Constants.En)]
[HelperName("Асимметрия", Language = Constants.Ru)]
[BlockDescription(nameof(Skewness))]
[BlockHelperDescription(nameof(Skewness), Constants.Ru)]
[BlockHelperDescription(nameof(Skewness), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class Skewness : IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(Skewness) + "." + nameof(AsPeriod))]
    [BlockHelperDescription(nameof(Skewness) + "." + nameof(AsPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(Skewness) + "." + nameof(AsPeriod), Constants.En)]
    [HandlerParameter(true, "15", Min = "5", Max = "60", Step = "1", EditorMin = "5", EditorMax = "60")]
    public int AsPeriod { get; set; } = 15;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = AsPeriod;
        if (period is < 5 or > 60)
            throw new ArgumentOutOfRangeException(nameof(AsPeriod));

        // Each window is independent. Even after a large outlier rolls off,
        // rounding errors from that observation cannot affect later moments.
        var result = new double[source.Count];
        // Mirroring the ring keeps each window in chronological order.
        Span<double> window = stackalloc double[2 * period];
        int count = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            double sample = source[i];
            if (double.IsFinite(sample))
            {
                int slot = count % period;
                window[slot] = window[slot + period] = sample;
                ++count;
            }
            else
            {
                count = 0;
            }

            // Missing observations require a new run of consecutive finite values.
            result[i] = count < period ? double.NaN : Coefficient(window.Slice(count % period, period));
        }
        return result;
    }

    private static double Coefficient(ReadOnlySpan<double> window)
    {
        double low = window[0], high = low;
        foreach (double value in window)
        {
            if (value < low) low = value;
            if (value > high) high = value;
        }
        if (low == high) return double.NaN;

        // Skewness is unchanged by translation and positive scaling. Keep the
        // working values small even when prices are huge or differ by only a tick.
        double range = high - low;
        double scale = double.IsInfinity(range) ? 0.5 : 1;
        double origin = low * scale;
        range = high * scale - origin;
        // Only extreme spreads require rescaling before cubing. For ordinary
        // data, keep the exact binary differences between nearby prices.
        double divisor = range is < 1e-80 or > 1e80 ? range : 1;
        double sum = 0;
        foreach (double value in window)
            sum += (value * scale - origin) / divisor;
        double mean = sum / window.Length;

        double squares = 0, cubes = 0;
        foreach (double value in window)
        {
            double delta = (value * scale - origin) / divisor - mean;
            double square = delta * delta;
            squares += square;
            cubes += square * delta;
        }

        // Fisher-Pearson g1 = m3 / m2^(3/2), both moments divided by n.
        return cubes / (squares * Math.Sqrt(squares / window.Length));
    }
}
