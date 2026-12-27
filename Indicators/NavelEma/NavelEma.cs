using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("EMA of Weighted Bar Prices", "EMA взвешенной цены свечи")]
[HelperName("EMA of Weighted Bar Prices", Language = Constants.En)]
[HelperName("EMA взвешенной цены свечи", Language = Constants.Ru)]
[BlockDescription(nameof(NavelEma))]
[BlockHelperDescription(nameof(NavelEma), Constants.Ru)]
[BlockHelperDescription(nameof(NavelEma), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class NavelEma : IBar2DoubleHandler, IStreamHandler
{
    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(NavelEma) + "." + nameof(EmaPeriod))]
    [BlockHelperDescription(nameof(NavelEma) + "." + nameof(EmaPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(NavelEma) + "." + nameof(EmaPeriod), Constants.En)]
    [HandlerParameter(true, "20", Min = "1", Max = "60", Step = "1", EditorMin = "1", EditorMax = "60", Name = "EmaPeriod", NotOptimized = false)]
    public int EmaPeriod { get; set; } = 20;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int count = source.Bars.Count;
        if (count == 0) return Array.Empty<double>();
        var output = new double[count];
        var open = source.OpenPrices;
        var high = source.HighPrices;
        var low = source.LowPrices;
        var close = source.ClosePrices;
        double alpha = 2.0 / (Math.Clamp(EmaPeriod, 1, 60) + 1);
        double previous = double.NaN;
        for (int i = 0; i < count; i++)
        {
            double o = open[i], h = high[i], l = low[i], c = close[i];
            if (!double.IsFinite(o) || !double.IsFinite(h) || !double.IsFinite(l) || !double.IsFinite(c))
            {
                // A missing candle must not invalidate the entire remaining series.
                output[i] = previous = double.NaN;
                continue;
            }

            // Navel EMA starts each uninterrupted segment at the first close.
            // Every subsequent candle contributes one weighted OHLC price.
            if (double.IsNaN(previous))
            {
                output[i] = previous = c;
                continue;
            }

            double price = WeightedPrice(o, h, l, c);
            double delta = price - previous;
            // A jump between opposite extremes can overflow the difference.
            previous = alpha == 1 ? price : double.IsFinite(delta)
                ? previous + alpha * delta
                : (1 - alpha) * previous + alpha * price;
            output[i] = previous;
        }
        return output;
    }

    private static double WeightedPrice(double open, double high, double low, double close)
    {
        if (open == close && high == close && low == close) return close;
        double sum = 5 * close + 2 * open + high + low;
        if (double.IsFinite(sum)) return sum / 9;
        // Scale all four inputs by the same power of two before adding.
        // Bound the last rounding step by the range of the finite inputs.
        double scaled = (5 * (close / 16) + open / 8 + high / 16 + low / 16) / 9;
        double min = Math.Min(Math.Min(open, close), Math.Min(high, low));
        double max = Math.Max(Math.Max(open, close), Math.Max(high, low));
        return Math.Clamp(scaled * 16, min, max);
    }
}
