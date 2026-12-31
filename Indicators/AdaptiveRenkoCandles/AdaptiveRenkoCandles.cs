using System.Globalization;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Adaptive Renko Candles", "Адаптивные свечи Ренко")]
[HelperName("Adaptive Renko Candles", Language = Constants.En)]
[HelperName("Адаптивные свечи Ренко", Language = Constants.Ru)]
[BlockDescription(nameof(AdaptiveRenkoCandles))]
[BlockHelperDescription(nameof(AdaptiveRenkoCandles), Constants.Ru)]
[BlockHelperDescription(nameof(AdaptiveRenkoCandles), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.SECURITY)]
public sealed class AdaptiveRenkoCandles : IBar2BarHandler
{
    [HelperName("Multiplier", Constants.En)]
    [HelperName("Коэффициент", Constants.Ru)]
    [BlockDescription(nameof(AdaptiveRenkoCandles) + "." + nameof(K))]
    [BlockHelperDescription(nameof(AdaptiveRenkoCandles) + "." + nameof(K), Constants.Ru)]
    [BlockHelperDescription(nameof(AdaptiveRenkoCandles) + "." + nameof(K), Constants.En)]
    [HandlerParameter(true, "1", Min = "0.1", Max = "1", Step = "0.1", EditorMin = "0.1", EditorMax = "1")]
    public double K { get; set; } = 1;

    [HelperName("Method", Constants.En)]
    [HelperName("Метод", Constants.Ru)]
    [BlockDescription(nameof(AdaptiveRenkoCandles) + "." + nameof(VltMethod))]
    [BlockHelperDescription(nameof(AdaptiveRenkoCandles) + "." + nameof(VltMethod), Constants.Ru)]
    [BlockHelperDescription(nameof(AdaptiveRenkoCandles) + "." + nameof(VltMethod), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "1", Step = "1", EditorMin = "0", EditorMax = "1")]
    public int VltMethod { get; set; }

    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(AdaptiveRenkoCandles) + "." + nameof(VltPeriod))]
    [BlockHelperDescription(nameof(AdaptiveRenkoCandles) + "." + nameof(VltPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(AdaptiveRenkoCandles) + "." + nameof(VltPeriod), Constants.En)]
    [HandlerParameter(true, "300", Min = "100", Max = "500", Step = "10", EditorMin = "100", EditorMax = "500")]
    public int VltPeriod { get; set; } = 300;

    public ISecurity Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (VltMethod is < 0 or > 1) throw new ArgumentOutOfRangeException(nameof(VltMethod));
        if (VltPeriod is < 100 or > 500) throw new ArgumentOutOfRangeException(nameof(VltPeriod));
        return Calculate(source, K, VltMethod, VltPeriod, nameof(K));
    }

    internal static ISecurity Calculate(ISecurity source, double coefficient, int method, int period, string coefficientName)
    {
        // Repeated panel steps of 0.1 can land a few ulps off the displayed
        // value. Correct only this narrow interval, not arbitrary input prices.
        double nearest = Math.Round(coefficient, 1);
        double value = Math.Abs(coefficient - nearest) <= 4e-16 ? nearest : coefficient;
        if (!double.IsFinite(value) || value is < 0.1 or > 1)
            throw new ArgumentOutOfRangeException(coefficientName);
        decimal multiplier = GridValue(value);
        var bars = source.Bars;
        var result = new IDataBar[bars.Count];
        var boundaries = new (decimal Low, decimal High)[10];
        var closes = method == 1 ? new decimal[period] : null;
        decimal bottom = 0, top = 0, step = 0, previous = 0, atr = 0, sum = 0;
        bool up = true;
        int valid = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            var bar = bars[i];
            if (double.IsFinite(bar.Close) && double.IsFinite(bar.Low) && double.IsFinite(bar.High))
            {
                decimal price = GridValue(bar.Close), h = GridValue(bar.High), l = GridValue(bar.Low);
                int count = Math.Min(valid + 1, period);
                if (closes is null)
                {
                    decimal tr = valid == 0 ? h - l : Math.Max(h, previous) - Math.Min(l, previous);
                    if (valid < period)
                    {
                        sum += tr;
                        atr = sum / count;
                    }
                    else atr += (tr - atr) / period;
                }
                else closes[valid % period] = price;
                previous = price;
                if (valid < 2)
                {
                    bottom = l;
                    top = h;
                    step = (h - l) * multiplier;
                }
                else if (price > top || price < bottom)
                {
                    bool rising = price > top;
                    decimal edge = rising ? top : bottom;
                    decimal distance = Math.Abs(price - edge);
                    if (distance >= step)
                    {
                        // Test the old threshold first. A larger new step may
                        // require waiting, in which case the old state survives.
                        decimal size = step;
                        var five = boundaries[(valid + 5) % 10];
                        var ten = boundaries[valid % 10];
                        if (step == 0 || valid > 10 && (rising
                            ? SameLevel(top, five.High, step) && SameLevel(top, ten.High, step)
                            : SameLevel(bottom, five.Low, step) && SameLevel(bottom, ten.Low, step)))
                        {
                            decimal volatility = closes is null ? atr : Deviation(closes, count);
                            if (volatility > 0) size = multiplier * volatility;
                        }
                        if (size > 0 && distance >= size)
                        {
                            // Jump directly to the last complete brick. Allow
                            // for a decimal division rounded just below a whole step.
                            decimal remainder = distance % size;
                            decimal travel = distance - remainder;
                            if (size - remainder <= size * 0.000000000000000000000001m)
                                travel += size;
                            up = rising;
                            step = size;
                            if (up) { top += travel; bottom = top - step; }
                            else { bottom -= travel; top = bottom + step; }
                        }
                    }
                }
                boundaries[valid++ % 10] = (bottom, top);
            }

            double low = valid > 0 ? (double)bottom : double.NaN;
            double high = valid > 0 ? (double)top : double.NaN;
            double open = up ? low : high;
            double close = up ? high : low;
            DataBar candle = bar is BidAskBar quotes
                ? new BidAskBar(bar.Date, open, high, low, close,
                    bar.Volume, bar.Interest, bar.FirstTradeId)
                {
                    Bid = quotes.Bid,
                    Ask = quotes.Ask,
                    BidQty = quotes.BidQty,
                    AskQty = quotes.AskQty,
                    BuyCount = quotes.BuyCount,
                    SellCount = quotes.SellCount,
                    StepPrice = quotes.StepPrice,
                    Volatility = quotes.Volatility,
                    TheoreticalPrice = quotes.TheoreticalPrice
                }
                : new DataBar(bar.Date, open, high, low, close,
                    bar.Volume, bar.Interest, bar.FirstTradeId);
            candle.OriginalFirstIndex = bar.OriginalFirstIndex;
            candle.OriginalLastIndex = bar.OriginalLastIndex;
            candle.IsAdditional = bar.IsAdditional;
            candle.IsReadonly = bar.IsReadonly;
            result[i] = candle;
        }
        try
        {
            return source.CloneAndReplaceBars(result);
        }
        catch (NotSupportedException)
        {
            // Some constructed inputs expose their bars but cannot clone the security.
            return SyntheticBars.Create(result, source);
        }
    }

    // Returning to the same level through several decimal additions can
    // change the last decimal places. Restrict this tolerance to historical
    // brick boundaries. The live close must still reach the exact threshold.
    private static bool SameLevel(decimal x, decimal y, decimal step) =>
        x == y || Math.Abs(x - y) <= step * 0.000000000000000000000001m;

    // Evaluate the population deviation only at a possible change of size.
    // Center on a real quote before squaring to avoid cancellation at high prices.
    private static decimal Deviation(decimal[] closes, int count)
    {
        decimal sum = 0, squareSum = 0;
        for (int i = 0; i < count; ++i)
        {
            decimal delta = closes[i] - closes[0];
            sum += delta;
            squareSum += delta * delta;
        }
        decimal variance = (squareSum - sum * sum / count) / count;
        if (variance <= 0) return 0;
        decimal root = (decimal)Math.Sqrt((double)variance);
        return (root + variance / root) / 2;
    }

    private static decimal GridValue(double value)
    {
        // Keep decimal price boundaries exact without turning the next
        // representable double on either side into a touch.
        if (value == Math.Truncate(value)) return (decimal)value;
        if (Math.Abs(value) < 1e-28) return Math.Sign(value) * 1e-28m;
        return decimal.Parse(value.ToString("R", CultureInfo.InvariantCulture),
            NumberStyles.Float, CultureInfo.InvariantCulture);
    }

    private abstract class SyntheticBars : BarsConstructorBase
    {
        public static ISecurity Create(IReadOnlyList<IDataBar> bars, ISecurity source)
            => new Security(bars, $"{source.Symbol}.AdaptiveRenkoCandles", source);
    }
}
