using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("True Strength Index (TSI)", "Индекс истинной силы (TSI)")]
[HelperName("True Strength Index (TSI)", Language = Constants.En)]
[HelperName("Индекс истинной силы (TSI)", Language = Constants.Ru)]
[BlockDescription(nameof(TrueSI))]
[BlockHelperDescription(nameof(TrueSI), Constants.Ru)]
[BlockHelperDescription(nameof(TrueSI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TrueSI : IDouble2DoubleHandler, IStreamHandler
{
    [HelperName("First EMA period", Constants.En)]
    [HelperName("Период первой EMA", Constants.Ru)]
    [BlockDescription(nameof(TrueSI) + "." + nameof(First_R))]
    [BlockHelperDescription(nameof(TrueSI) + "." + nameof(First_R), Constants.Ru)]
    [BlockHelperDescription(nameof(TrueSI) + "." + nameof(First_R), Constants.En)]
    [HandlerParameter(true, "5", Min = "3", Max = "50", Step = "1", EditorMin = "3", EditorMax = "50", Name = "First_R", NotOptimized = false)]
    public int First_R { get; set; } = 5;

    [HelperName("Second EMA period", Constants.En)]
    [HelperName("Период второй EMA", Constants.Ru)]
    [BlockDescription(nameof(TrueSI) + "." + nameof(Second_S))]
    [BlockHelperDescription(nameof(TrueSI) + "." + nameof(Second_S), Constants.Ru)]
    [BlockHelperDescription(nameof(TrueSI) + "." + nameof(Second_S), Constants.En)]
    [HandlerParameter(true, "8", Min = "6", Max = "20", Step = "1", EditorMin = "6", EditorMax = "20", Name = "Second_S", NotOptimized = false)]
    public int Second_S { get; set; } = 8;

    public IList<double> Execute(IList<double> source)
    {
        if (source is null || source.Count == 0) return Array.Empty<double>();
        int r = Math.Clamp(First_R, 3, 50), s = Math.Clamp(Second_S, 6, 20);
        double first = 2.0 / (r + 1), second = 2.0 / (s + 1);
        var result = new double[source.Count];
        double previous = double.NaN;
        double net = 0, total = 0, smoothedNet = 0, smoothedTotal = 0;
        int scale = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                result[i] = previous = double.NaN;
                continue;
            }
            if (double.IsNaN(previous))
            {
                // A new segment has no preceding bar. Both EMA chains start
                // with a zero change. The first actual move already counts.
                previous = price;
                net = total = smoothedNet = smoothedTotal = 0;
                scale = 0;
                continue;
            }

            double change = price - previous;
            int units = 0;
            if (!double.IsFinite(change))
            {
                change = price * 0.5 - previous * 0.5;
                units = 1;
            }
            previous = price;

            // Both chains are linear. Store them in the same power-of-two
            // units, which cancel in the ratio. This also handles a move
            // larger than double.MaxValue between two finite quotes.
            if (change != 0 && (scale != 0 || Math.Abs(change) > 1e150 || Math.Abs(change) < 1e-150))
            {
                int power = Math.ILogB(Math.Abs(change)) + units;
                if (power - scale > 500 || (smoothedTotal == 0 && power - scale < -500))
                {
                    int shift = scale - power;
                    net = Math.ScaleB(net, shift);
                    total = Math.ScaleB(total, shift);
                    smoothedNet = Math.ScaleB(smoothedNet, shift);
                    smoothedTotal = Math.ScaleB(smoothedTotal, shift);
                    scale = power;
                }
                change = Math.ScaleB(change, units - scale);
            }

            net += first * (change - net);
            total += first * (Math.Abs(change) - total);
            smoothedNet += second * (net - smoothedNet);
            smoothedTotal += second * (total - smoothedTotal);

            // During a long flat stretch both values decay towards zero.
            // Their ratio need not decay, so never discard a small denominator.
            if (smoothedTotal > 0 && smoothedTotal < 1e-140)
            {
                net = Math.ScaleB(net, 512);
                total = Math.ScaleB(total, 512);
                smoothedNet = Math.ScaleB(smoothedNet, 512);
                smoothedTotal = Math.ScaleB(smoothedTotal, 512);
                scale -= 512;
            }
            result[i] = smoothedTotal == 0 ? 0
                : 100 * Math.Clamp(smoothedNet / smoothedTotal, -1, 1);
        }
        return result;
    }
}
