using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Bollinger BandWidth", "Ширина полос Боллинджера")]
[HelperName("Bollinger BandWidth", Language = Constants.En)]
[HelperName("Ширина полос Боллинджера", Language = Constants.Ru)]
[BlockDescription(nameof(BollingerBandWidth))]
[BlockHelperDescription(nameof(BollingerBandWidth), Constants.Ru)]
[BlockHelperDescription(nameof(BollingerBandWidth), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[HandlerDecimals(2)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Price")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class BollingerBandWidth : IStreamHandler
{
    [HelperName("Band period", Constants.En)]
    [HelperName("Период полос", Constants.Ru)]
    [BlockDescription(nameof(BollingerBandWidth) + "." + nameof(BBPeriod))]
    [BlockHelperDescription(nameof(BollingerBandWidth) + "." + nameof(BBPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(BollingerBandWidth) + "." + nameof(BBPeriod), Constants.En)]
    [HandlerParameter(true, "20", Min = "10", Max = "40", Step = "1")]
    public int BBPeriod { get; set; } = 20;

    [HelperName("Multiplier", Constants.En)]
    [HelperName("Множитель", Constants.Ru)]
    [BlockDescription(nameof(BollingerBandWidth) + "." + nameof(StdDeviation))]
    [BlockHelperDescription(nameof(BollingerBandWidth) + "." + nameof(StdDeviation), Constants.Ru)]
    [BlockHelperDescription(nameof(BollingerBandWidth) + "." + nameof(StdDeviation), Constants.En)]
    [HandlerParameter(true, "2", Min = "1", Max = "5", Step = "1")]
    public double StdDeviation { get; set; } = 2;

    [HelperName("Normalization period", Constants.En)]
    [HelperName("Период нормирования", Constants.Ru)]
    [BlockDescription(nameof(BollingerBandWidth) + "." + nameof(NormPeriod))]
    [BlockHelperDescription(nameof(BollingerBandWidth) + "." + nameof(NormPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(BollingerBandWidth) + "." + nameof(NormPeriod), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "100", Step = "10")]
    public int NormPeriod { get; set; } = 0;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentOutOfRangeException.ThrowIfLessThan(BBPeriod, 1);
        ArgumentOutOfRangeException.ThrowIfNegative(NormPeriod);
        if (!double.IsFinite(StdDeviation) || StdDeviation <= 0)
            throw new ArgumentOutOfRangeException(nameof(StdDeviation));

        var result = new double[source.Count];
        var recent = new double[Math.Min(NormPeriod, source.Count)];
        int first = 0, used = 0, next = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            if (!double.IsFinite(source[i]))
            {
                first = i + 1;
                used = next = 0;
                result[i] = double.NaN;
                continue;
            }

            first = Math.Max(first, i - BBPeriod + 1);
            double relative = RelativeDeviation(source, first, i);
            if (!double.IsFinite(relative))
            {
                used = next = 0;
                result[i] = double.NaN;
                continue;
            }

            if (NormPeriod == 0)
            {
                double width = 200 * (relative * StdDeviation);
                result[i] = double.IsFinite(width) ? width : double.NaN;
                continue;
            }

            // The common positive factor 200*k cancels out of min-max scaling.
            recent[next] = relative;
            if (++next == recent.Length) next = 0;
            if (used < recent.Length) ++used;
            double low = relative, high = relative;
            for (int j = 0; j < used; ++j)
            {
                low = Math.Min(low, recent[j]);
                high = Math.Max(high, recent[j]);
            }

            result[i] = high == low ? 50 : 100 * ((relative - low) / (high - low));
        }
        return result;
    }

    private static double RelativeDeviation(IList<double> source, int first, int last)
    {
        int n = last - first + 1;
        double origin = source[first];
        for (int j = first + 1; j <= last; ++j) origin = Math.Min(origin, source[j]);
        // Center before averaging to retain small spreads at high price levels.
        double sum = 0, correction = 0;
        for (int j = first; j <= last; ++j)
        {
            double delta = (source[j] - origin) - correction;
            double total = sum + delta;
            correction = (total - sum) - delta;
            sum = total;
        }
        double offset = sum / n;
        double mean = origin + offset;
        if (mean == 0) return double.NaN;

        // Population variance, as in the original BBands.iBBands (divisor n).
        // A spike moving through a flat window should not move the normalized line.
        double squares = 0;
        correction = 0;
        for (int j = first; j <= last; ++j)
        {
            double diff = (source[j] - origin) - offset;
            double term = diff * diff;
            double total = squares + term;
            correction += squares >= term ? (squares - total) + term : (term - total) + squares;
            squares = total;
        }
        return Math.Sqrt((squares + correction) / n) / mean;
    }
}
