using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("ADX Weighted by Bollinger Band Width", "ADX с учётом ширины полос Боллинджера")]
[HelperName("ADX Weighted by Bollinger Band Width", Language = Constants.En)]
[HelperName("ADX с учётом ширины полос Боллинджера", Language = Constants.Ru)]
[BlockDescription(nameof(AdxBandWidth))]
[BlockHelperDescription(nameof(AdxBandWidth), Constants.Ru)]
[BlockHelperDescription(nameof(AdxBandWidth), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AdxBandWidth : IStreamHandler
{
    [HelperName("ADX period", Constants.En)]
    [HelperName("Период ADX", Constants.Ru)]
    [BlockDescription(nameof(AdxBandWidth) + "." + nameof(ADXperiod))]
    [BlockHelperDescription(nameof(AdxBandWidth) + "." + nameof(ADXperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(AdxBandWidth) + "." + nameof(ADXperiod), Constants.En)]
    [HandlerParameter(true, "14", Min = "10", Max = "20", Step = "1", EditorMin = "10", EditorMax = "20")]
    public int ADXperiod { get; set; } = 14;

    [HelperName("Band period", Constants.En)]
    [HelperName("Период полос", Constants.Ru)]
    [BlockDescription(nameof(AdxBandWidth) + "." + nameof(BandsPeriod))]
    [BlockHelperDescription(nameof(AdxBandWidth) + "." + nameof(BandsPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(AdxBandWidth) + "." + nameof(BandsPeriod), Constants.En)]
    [HandlerParameter(true, "20", Min = "10", Max = "20", Step = "1", EditorMin = "10", EditorMax = "20")]
    public int BandsPeriod { get; set; } = 20;

    [HelperName("Output mode", Constants.En)]
    [HelperName("Режим выхода", Constants.Ru)]
    [BlockDescription(nameof(AdxBandWidth) + "." + nameof(Output))]
    [BlockHelperDescription(nameof(AdxBandWidth) + "." + nameof(Output), Constants.Ru)]
    [BlockHelperDescription(nameof(AdxBandWidth) + "." + nameof(Output), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "2", Step = "1", EditorMin = "0", EditorMax = "2", NotOptimized = true)]
    public int Output { get; set; }

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = ADXperiod, length = BandsPeriod, mode = Output;
        if (period is < 10 or > 20)
            throw new ArgumentOutOfRangeException(nameof(ADXperiod));
        if (length is < 10 or > 20)
            throw new ArgumentOutOfRangeException(nameof(BandsPeriod));
        if (mode is < 0 or > 2)
            throw new ArgumentOutOfRangeException(nameof(Output));

        var bars = source.Bars;
        var result = new double[bars.Count];
        Span<double> closes = stackalloc double[length];
        double alpha = 2.0 / (period + 1);
        double prevHigh = 0, prevLow = 0, prevClose = 0;
        double up = 0, down = 0, range = 0, adx = 0;
        int count = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            var bar = bars[i];
            double high = bar.High, low = bar.Low, close = bar.Close;
            if (!double.IsFinite(high) || !double.IsFinite(low) || !double.IsFinite(close))
            {
                result[i] = double.NaN;
                count = 0;
                continue;
            }

            if (count == 0)
            {
                range = high - low;
                up = down = adx = 0;
            }
            else
            {
                double rise = high - prevHigh, fall = prevLow - low;
                double tr = Math.Max(high, prevClose) - Math.Min(low, prevClose);
                range += alpha * (tr - range);
                up += alpha * ((rise > 0 && rise > fall ? rise : 0) - up);
                down += alpha * ((fall > 0 && fall > rise ? fall : 0) - down);
            }
            prevHigh = high;
            prevLow = low;
            prevClose = close;

            // Match TSLab ADXFull, including smoothing before the first full price window.
            double plus = range == 0 ? 0 : up / range;
            double minus = range == 0 ? 0 : down / range;
            double dx = plus + minus == 0 ? 0 : Math.Abs(plus - minus) / (plus + minus) * 100;
            adx += alpha * (dx - adx);
            closes[count % length] = close;
            if (++count < length)
            {
                result[i] = double.NaN;
                continue;
            }

            bool positive = plus >= minus;
            double magnitude = adx * Width(closes);
            result[i] = mode switch
            {
                1 => positive ? magnitude : 0,
                2 => positive ? 0 : magnitude,
                _ => positive ? magnitude : -magnitude
            };
        }
        return result;
    }

    private static double Width(ReadOnlySpan<double> prices)
    {
        // Center the small window before averaging to retain tiny moves at high prices.
        double origin = prices[0], sum = 0;
        foreach (double price in prices) sum += price - origin;
        double mean = sum / prices.Length;
        double squares = 0;
        foreach (double price in prices)
        {
            double delta = (price - origin) - mean;
            squares += delta * delta;
        }
        // Two bands at +/-2 population standard deviations.
        return 4 * Math.Sqrt(squares / prices.Length);
    }
}
