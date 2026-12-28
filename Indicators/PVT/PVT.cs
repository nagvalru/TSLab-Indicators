using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Price Volume Trend (PVT)", "Тренд цены и объёма (PVT)")]
[HelperName("Price Volume Trend (PVT)", Language = Constants.En)]
[HelperName("Тренд цены и объёма (PVT)", Language = Constants.Ru)]
[BlockDescription(nameof(PVT))]
[BlockHelperDescription(nameof(PVT), Constants.Ru)]
[BlockHelperDescription(nameof(PVT), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class PVT : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(PVT) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(PVT) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(PVT) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "1", Min = "1", Max = "20", Step = "1", EditorMin = "1", EditorMax = "20", Name = "Period", NotOptimized = false)]
    public int Period { get; set; } = 1;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var closes = source.ClosePrices;
        if (closes.Count == 0) return Array.Empty<double>();
        var volumes = source.Volumes;
        int lag = Math.Clamp(Period, 1, 20);
        var result = new double[closes.Count];
        double sum = 0, correction = 0;

        // Start at zero. The lag selects a comparison price, not a rolling
        // window: each contribution uses only the volume of the current bar.
        for (int i = lag; i < result.Length; ++i)
        {
            double volume = i < volumes.Count ? volumes[i] : double.NaN;
            double term = Contribution(closes[i], closes[i - lag], volume);

            // Neumaier summation retains small contributions when large
            // positive and negative contributions subsequently cancel.
            double next = sum + term;
            correction += Math.Abs(sum) >= Math.Abs(term)
                ? (sum - next) + term
                : (term - next) + sum;
            sum = next;
            double value = sum + correction;
            if (double.IsFinite(value))
                result[i] = value;
            else
            {
                // A missing contribution breaks the running total. Start
                // a new segment at the next bar with a defined contribution.
                result[i] = double.NaN;
                sum = correction = 0;
            }
        }
        return result;
    }

    private static double Contribution(double close, double basis, double volume)
    {
        if (basis == 0 || !double.IsFinite(basis) || !double.IsFinite(close) || !double.IsFinite(volume))
            return double.NaN;
        if (volume == 0 || close == basis) return 0;

        double difference = close - basis;
        if (!double.IsFinite(difference))
            return (close / basis - 1) * volume;

        double ratio = difference / basis;
        if (double.IsFinite(ratio)) return ratio * volume;

        // A very small nonzero basis may overflow the ratio even though
        // the volume-weighted change is representable.
        int a = Math.ILogB(difference), b = Math.ILogB(basis), v = Math.ILogB(volume);
        double scaled = Math.ScaleB(difference, -a) / Math.ScaleB(basis, -b);
        return Math.ScaleB(scaled * Math.ScaleB(volume, -v), a + v - b);
    }
}
