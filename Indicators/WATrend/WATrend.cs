using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("MACD Change Weighted by Band Width", "Изменение MACD с учётом ширины полос")]
[HelperName("MACD Change Weighted by Band Width", Language = Constants.En)]
[HelperName("Изменение MACD с учётом ширины полос", Language = Constants.Ru)]
[BlockDescription(nameof(WATrend))]
[BlockHelperDescription(nameof(WATrend), Constants.Ru)]
[BlockHelperDescription(nameof(WATrend), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class WATrend : IStreamHandler
{
    [HelperName("Set", Constants.En)]
    [HelperName("Набор периодов", Constants.Ru)]
    [BlockDescription(nameof(WATrend) + "." + nameof(Set))]
    [BlockHelperDescription(nameof(WATrend) + "." + nameof(Set), Constants.Ru)]
    [BlockHelperDescription(nameof(WATrend) + "." + nameof(Set), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "1", Step = "1", EditorMin = "0", EditorMax = "1", NotOptimized = false, Name = "Set")]
    public int Set { get; set; } = 0;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (Set is not (0 or 1))
            throw new ArgumentOutOfRangeException(nameof(Set));

        const int length = 20;
        var output = new double[source.Count];
        if (output.Length == 0) return output;
        double fast = Set == 0 ? 2d / 13 : 2d / 21;
        double slow = Set == 0 ? 2d / 27 : 2d / 41;
        Span<double> window = stackalloc double[length];
        int filled = 0, next = 0;
        double previous = 0, fastChange = 0, slowChange = 0;
        bool recovering = false;
        for (int i = 0; i < output.Length; i++)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                filled = next = 0;
                recovering = true;
                output[i] = double.NaN;
                continue;
            }

            // The one-bar change in an EMA seeded at the first price is
            // the EMA of price changes seeded at zero. This avoids
            // subtracting nearly equal, large price levels twice.
            if (filled == 0)
                fastChange = slowChange = 0;
            else
            {
                double change = price - previous;
                fastChange += fast * (change - fastChange);
                slowChange += slow * (change - slowChange);
            }
            previous = price;
            window[next] = price;
            if (++next == length) next = 0;

            if (filled < length) filled++;
            if (filled < length)
            {
                output[i] = recovering ? double.NaN : 0;
                continue;
            }
            recovering = false;
            // Each band is two population standard deviations from the mean.
            double spread = Deviation(window, price);
            output[i] = spread == 0 ? 0 : (fastChange - slowChange) * (spread / 250);
        }
        return output;
    }

    private static double Deviation(ReadOnlySpan<double> prices, double origin)
    {
        // Center the small fixed window on one of its own prices. A flat
        // window then contains only exact zeros, even after a price jump.
        double sum = 0, squares = 0;
        foreach (double price in prices)
        {
            double d = price - origin;
            sum += d;
            squares += d * d;
        }
        double mean = sum / prices.Length;
        return Math.Sqrt(Math.Max(0, squares / prices.Length - mean * mean));
    }
}
