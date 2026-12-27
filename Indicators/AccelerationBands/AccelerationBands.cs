using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Acceleration Bands", "Полосы ускорения")]
[HelperName("Acceleration Bands", Language = Constants.En)]
[HelperName("Полосы ускорения", Language = Constants.Ru)]
[BlockDescription(nameof(AccelerationBands))]
[BlockHelperDescription(nameof(AccelerationBands), Constants.Ru)]
[BlockHelperDescription(nameof(AccelerationBands), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AccelerationBands : IStreamHandler
{
    [HelperName("Width factor", Constants.En)]
    [HelperName("Множитель ширины", Constants.Ru)]
    [BlockDescription(nameof(AccelerationBands) + "." + nameof(Factor))]
    [BlockHelperDescription(nameof(AccelerationBands) + "." + nameof(Factor), Constants.Ru)]
    [BlockHelperDescription(nameof(AccelerationBands) + "." + nameof(Factor), Constants.En)]
    [HandlerParameter(true, "2", Min = "1", Max = "3", Step = "0.1")]
    public double Factor { get; set; } = 2;

    [HelperName("Line", Constants.En)]
    [HelperName("Линия", Constants.Ru)]
    [BlockDescription(nameof(AccelerationBands) + "." + nameof(BandMode))]
    [BlockHelperDescription(nameof(AccelerationBands) + "." + nameof(BandMode), Constants.Ru)]
    [BlockHelperDescription(nameof(AccelerationBands) + "." + nameof(BandMode), Constants.En)]
    [HandlerParameter(true, "1", Min = "1", Max = "2", Step = "1", NotOptimized = true)]
    public int BandMode { get; set; } = 1;

    [HelperName("Average type", Constants.En)]
    [HelperName("Метод усреднения", Constants.Ru)]
    [BlockDescription(nameof(AccelerationBands) + "." + nameof(MaMode))]
    [BlockHelperDescription(nameof(AccelerationBands) + "." + nameof(MaMode), Constants.Ru)]
    [BlockHelperDescription(nameof(AccelerationBands) + "." + nameof(MaMode), Constants.En)]
    [HandlerParameter(true, "2", Min = "0", Max = "8", Step = "1")]
    public int MaMode { get; set; } = 2;

    [HelperName("Average period", Constants.En)]
    [HelperName("Период средней", Constants.Ru)]
    [BlockDescription(nameof(AccelerationBands) + "." + nameof(MaPeriod))]
    [BlockHelperDescription(nameof(AccelerationBands) + "." + nameof(MaPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(AccelerationBands) + "." + nameof(MaPeriod), Constants.En)]
    [HandlerParameter(true, "20", Min = "10", Max = "20", Step = "1")]
    public int MaPeriod { get; set; } = 20;

    public IList<double> Execute(ISecurity source)
    {
        var bars = source?.Bars;
        if (bars is null || bars.Count == 0) return Array.Empty<double>();
        int n = MaPeriod, method = MaMode;
        var x = new double[bars.Count];
        if (BandMode is not (1 or 2) || method is < 0 or > 8 || n <= 0 || !double.IsFinite(Factor))
        {
            Array.Fill(x, double.NaN);
            return x;
        }

        bool upper = BandMode == 1;
        double scale = upper ? Factor * 2 : -Factor * 2;
        for (int i = 0; i < x.Length; ++i)
        {
            var bar = bars[i];
            x[i] = Expand(bar.High, bar.Low, upper ? bar.High : bar.Low, scale);
        }
        if (n == 1) return x;

        // SMMA here uses Wilder's recurrence, not a time-shifted SMA.
        // REMA uses lambda = 1. SineWMA includes both ends of the window.
        if (method is 2 or 5 or 6)
            return new AllAverages { MAType = method switch { 2 => 22, 5 => 11, _ => 18 },
                MaPeriod = n, MaParam1 = 1 }.Execute(x);

        if (method == 8)
            return new HullMA { Period = n, Speed = 2 }.Execute(x);

        var y = new double[x.Length];
        double alpha = 2.0 / (n + 1.0);
        int lag = (int)Math.Round((n - 1) * 0.5, MidpointRounding.ToEven);
        int start = 0;
        for (int i = 0; i < x.Length; ++i)
        {
            if (!double.IsFinite(x[i]))
            {
                y[i] = double.NaN;
                start = i + 1;
                continue;
            }

            if (method is 1 or 7)
            {
                int shift = method == 7 ? lag : 0;
                if (i - start <= shift)
                {
                    y[i] = x[i];
                    continue;
                }
                double target = x[i] + (x[i] - x[i - shift]);
                y[i] = y[i - 1] + alpha * (target - y[i - 1]);
                continue;
            }

            // SMA, linearly weighted average and the endpoint of a least-squares line.
            // Center on the latest value so a flat input stays exactly flat.
            int len = Math.Min(n, i - start + 1);
            double sum = 0, total = 0;
            for (int j = 0; j < len; ++j)
            {
                double weight = method switch
                {
                    0 => 1,
                    3 => len - j,
                    _ => 4.0 * len - 2 - 6.0 * j
                };
                sum += weight * (x[i - j] - x[i]);
                total += weight;
            }
            y[i] = x[i] + sum / total;
        }
        return y;
    }

    private static double Expand(double high, double low, double price, double scale)
    {
        if (!double.IsFinite(high) || !double.IsFinite(low)) return double.NaN;
        if (high == low) return price;
        // A zero midpoint has no defined relative range. Keep the unexpanded
        // extreme. Compare to the price scale so tiny quotes are still handled.
        double sum = high + low;
        double size = Math.Max(Math.Abs(high), Math.Abs(low));
        if (Math.Abs(sum) <= 1e-14 * size) return price;
        double ratio = double.IsFinite(sum) && double.IsFinite(high - low)
            ? (high - low) / sum
            : (high / size - low / size) / (high / size + low / size);
        double value = price * (1 + scale * ratio);
        return double.IsFinite(value) ? value : double.NaN;
    }
}
