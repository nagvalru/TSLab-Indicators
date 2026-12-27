using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Bollinger Bands with an External Average", "Полосы Боллинджера с заданной средней")]
[HelperName("Bollinger Bands with an External Average", Language = Constants.En)]
[HelperName("Полосы Боллинджера с заданной средней", Language = Constants.Ru)]
[BlockDescription(nameof(BollingerBandsThreeInputs))]
[BlockHelperDescription(nameof(BollingerBandsThreeInputs), Constants.Ru)]
[BlockHelperDescription(nameof(BollingerBandsThreeInputs), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(3)]
[Input(0, TemplateTypes.DOUBLE, false, "Price")]
[Input(1, TemplateTypes.DOUBLE, false, "Average")]
[Input(2, TemplateTypes.DOUBLE, false, "Period")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class BollingerBandsThreeInputs : IStreamHandler
{
    [HelperName("Line", Constants.En)]
    [HelperName("Линия", Constants.Ru)]
    [BlockDescription(nameof(BollingerBandsThreeInputs) + "." + nameof(BandMode))]
    [BlockHelperDescription(nameof(BollingerBandsThreeInputs) + "." + nameof(BandMode), Constants.Ru)]
    [BlockHelperDescription(nameof(BollingerBandsThreeInputs) + "." + nameof(BandMode), Constants.En)]
    [HandlerParameter(true, "1", Min = "0", Max = "2", Step = "1")]
    public int BandMode { get; set; } = 1;

    [HelperName("Width factor", Constants.En)]
    [HelperName("Множитель ширины", Constants.Ru)]
    [BlockDescription(nameof(BollingerBandsThreeInputs) + "." + nameof(BandsDeviation))]
    [BlockHelperDescription(nameof(BollingerBandsThreeInputs) + "." + nameof(BandsDeviation), Constants.Ru)]
    [BlockHelperDescription(nameof(BollingerBandsThreeInputs) + "." + nameof(BandsDeviation), Constants.En)]
    [HandlerParameter(true, "2", Min = "0.5", Max = "3", Step = "0.1")]
    public double BandsDeviation { get; set; } = 2;

    [HelperName("Period factor", Constants.En)]
    [HelperName("Множитель периода", Constants.Ru)]
    [BlockDescription(nameof(BollingerBandsThreeInputs) + "." + nameof(PeriodK))]
    [BlockHelperDescription(nameof(BollingerBandsThreeInputs) + "." + nameof(PeriodK), Constants.Ru)]
    [BlockHelperDescription(nameof(BollingerBandsThreeInputs) + "." + nameof(PeriodK), Constants.En)]
    [HandlerParameter(true, "1", Min = "1", Max = "9", Step = "0.5")]
    public double PeriodK { get; set; } = 1;

    public IList<double> Execute(IList<double> price, IList<double> average, IList<double> period)
    {
        ArgumentNullException.ThrowIfNull(price);
        ArgumentNullException.ThrowIfNull(average);
        ArgumentNullException.ThrowIfNull(period);
        if (price.Count != average.Count || price.Count != period.Count)
            throw new ArgumentException("All three inputs must have the same number of bars.");
        if (price.Count == 0) return Array.Empty<double>();

        var result = new double[price.Count];
        if (BandMode == 0)
        {
            for (int i = 0; i < result.Length; i++) result[i] = average[i];
            return result;
        }
        if (BandMode is not (1 or 2) || !double.IsFinite(PeriodK) || PeriodK <= 0 ||
            !double.IsFinite(BandsDeviation) || BandsDeviation <= 0)
        {
            Array.Fill(result, double.NaN);
            return result;
        }

        double factor = BandMode == 1 ? BandsDeviation : -BandsDeviation;
        var values = price as double[] ?? price.ToArray();
        Group[]? history = null;
        int built = 0;
        for (int i = 0; i < result.Length; i++)
        {
            int end = i + 1;
            double p = period[i], center = average[i];
            if (!double.IsFinite(center) || !double.IsFinite(p) || p <= 0)
            {
                result[i] = double.NaN;
                continue;
            }

            // Preserve the original window's truncation. Use the actual count
            // in the denominator, including the first bar during warm-up.
            int count = Math.Max(1, (int)Math.Min(end, p * PeriodK));
            // A direct scan of a short window costs less than combining groups.
            // Decide per bar so a later increase cannot affect earlier rounding.
            if (count <= 256)
            {
                double d = Distance(values.AsSpan(end - count, count), center);
                result[i] = center + factor * d;
                continue;
            }

            // Build past groups only when a long window actually needs them.
            history ??= new Group[price.Count];
            while (built < end)
            {
                int n = built + 1;
                Group group = Price(values[built]);
                for (int size = 1; size < (n & -n); size *= 2)
                    group = Join(history[built - size], group);
                history[built++] = group;
            }
            double rms = 0;
            for (int j = end; j > end - count;)
            {
                int size = j & -j;
                if (size > j - (end - count)) size = 1;
                Group g = size == 1 ? Price(values[j - 1]) : history[j - 1];
                // Mean squared distance to the external center equals the
                // population variance plus the squared offset of the mean.
                double offset = (g.Last - center) + g.MeanOffset;
                double part = double.Hypot(g.Sigma, offset) * Math.Sqrt((double)size / count);
                rms = double.Hypot(rms, part);
                j -= size;
            }
            result[i] = center + factor * rms;
        }
        return result;
    }

    private static double Distance(ReadOnlySpan<double> prices, double center)
    {
        double sum = 0;
        foreach (double x in prices)
        {
            double delta = x - center;
            sum += delta * delta;
        }
        if (sum >= 1e-280 && double.IsFinite(sum)) return Math.Sqrt(sum / prices.Length);

        // A square can underflow or overflow even when the distance is finite.
        double rms = 0, scale = Math.Sqrt(prices.Length);
        foreach (double x in prices)
        {
            if (!double.IsFinite(x)) return double.NaN;
            double delta = x - center;
            rms = double.Hypot(rms, double.IsFinite(delta) ? delta / scale : x / scale - center / scale);
        }
        return rms;
    }

    // Fenwick groups end at the current bar. Storing the mean relative
    // to the last price retains small differences on a large price base.
    private readonly record struct Group(double Last, double MeanOffset, double Sigma);

    private static Group Price(double x) => new(double.IsFinite(x) ? x : double.NaN, 0, 0);

    // Combine two adjacent groups of equal length without summing raw squares.
    private static Group Join(Group left, Group right)
    {
        double half = ((left.Last - right.Last) + (left.MeanOffset - right.MeanOffset)) * 0.5;
        double within = double.Hypot(left.Sigma, right.Sigma) * Math.Sqrt(0.5);
        return new(right.Last, right.MeanOffset + half, double.Hypot(within, half));
    }
}
