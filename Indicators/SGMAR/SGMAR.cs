using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("RSI Averages and Spread (SGMAR)", "Средние RSI и их разность (SGMAR)")]
[HelperName("RSI Averages and Spread (SGMAR)", Language = Constants.En)]
[HelperName("Средние RSI и их разность (SGMAR)", Language = Constants.Ru)]
[BlockDescription(nameof(SGMAR))]
[BlockHelperDescription(nameof(SGMAR), Constants.Ru)]
[BlockHelperDescription(nameof(SGMAR), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class SGMAR : IDouble2DoubleHandler, IStreamHandler
{
    [HelperName("RSI period", Constants.En)]
    [HelperName("Период RSI", Constants.Ru)]
    [BlockDescription(nameof(SGMAR) + "." + nameof(RSIPeriod))]
    [BlockHelperDescription(nameof(SGMAR) + "." + nameof(RSIPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(SGMAR) + "." + nameof(RSIPeriod), Constants.En)]
    [HandlerParameter(true, "14", Min = "6", Max = "25", Step = "1", EditorMin = "6", EditorMax = "25", Name = "RSIPeriod", NotOptimized = false)]
    public int RSIPeriod { get; set; } = 14;

    [HelperName("Moving average period", Constants.En)]
    [HelperName("Период средних", Constants.Ru)]
    [BlockDescription(nameof(SGMAR) + "." + nameof(MAPeriod))]
    [BlockHelperDescription(nameof(SGMAR) + "." + nameof(MAPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(SGMAR) + "." + nameof(MAPeriod), Constants.En)]
    [HandlerParameter(true, "8", Min = "5", Max = "25", Step = "1", EditorMin = "5", EditorMax = "25", Name = "MAPeriod", NotOptimized = false)]
    public int MAPeriod { get; set; } = 8;

    [HelperName("Output", Constants.En)]
    [HelperName("Выход", Constants.Ru)]
    [BlockDescription(nameof(SGMAR) + "." + nameof(Output))]
    [BlockHelperDescription(nameof(SGMAR) + "." + nameof(Output), Constants.Ru)]
    [BlockHelperDescription(nameof(SGMAR) + "." + nameof(Output), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "2", Step = "1", EditorMin = "0", EditorMax = "2", Name = "Output", NotOptimized = true)]
    public int Output { get; set; } = 0;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Math.Clamp(RSIPeriod, 6, 25);
        int m = Math.Clamp(MAPeriod, 5, 25);
        int mode = Output is >= 0 and <= 2 ? Output : 0;
        double decay = (n - 1.0) / (n + 1.0);
        double alpha = 2.0 / (m + 1.0);
        var result = new double[source.Count];
        Span<double> window = stackalloc double[m];
        int used = 0, head = 0, scale = 0;
        double last = double.NaN, up = 0, down = 0, rsi = 50, ema = 50;
        for (int i = 0; i < result.Length; i++)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                result[i] = last = double.NaN;
                up = down = 0;
                used = head = scale = 0;
                rsi = ema = 50;
                continue;
            }

            // This RSI uses exponential smoothing (2 / (n+1)), not Wilder's
            // 1/n. The common multiplier on gains and losses cancels.
            if (double.IsFinite(last))
            {
                double change = price - last;
                if (!double.IsFinite(change))
                {
                    up = Math.ScaleB(up, scale - 512);
                    down = Math.ScaleB(down, scale - 512);
                    scale = 512;
                    change = Math.ScaleB(price, -scale) - Math.ScaleB(last, -scale);
                }
                else if (change != 0 && (scale != 0 || Math.Abs(change) is > 1e290 or < 1e-290))
                {
                    // Preserve ratios even if the price unit is near a limit
                    // of double, or a previous flat run required rescaling.
                    int power = Math.Max(Math.ILogB(Math.Abs(change)),
                        up + down == 0 ? int.MinValue : Math.ILogB(up + down) + scale);
                    int next = power is > 960 or < -960 ? power : 0;
                    up = Math.ScaleB(up, scale - next);
                    down = Math.ScaleB(down, scale - next);
                    scale = next;
                    change = Math.ScaleB(change, -scale);
                }
                if (change == 0 && up + down is > 0 and < 1e-260 && scale > -2200)
                {
                    up = Math.ScaleB(up, 600);
                    down = Math.ScaleB(down, 600);
                    scale -= 600;
                }
                up *= decay;
                down *= decay;
                if (change != 0)
                {
                    if (change > 0) up += change;
                    else down -= change;
                    rsi = 100 * (up / (up + down));
                }
                // A flat bar leaves the ratio unchanged. Before the first
                // move both accumulators are zero, so start at neutral RSI.
            }
            last = price;
            ema += alpha * (rsi - ema);
            if (mode == 1)
            {
                result[i] = ema;
                continue;
            }

            // At most 25 points. Recompute from the current window to avoid
            // carrying round-off across the entire history. Use the first
            // value as the origin so a constant window averages to itself.
            window[head] = rsi;
            if (++head == m) head = 0;
            if (used < m) used++;
            double origin = window[0], sum = 0;
            for (int j = 1; j < used; ++j) sum += window[j] - origin;
            double sma = origin + sum / used;
            result[i] = mode == 2 ? ema - sma : sma;
        }
        return result;
    }
}
