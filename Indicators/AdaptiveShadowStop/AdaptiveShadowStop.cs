using System.Numerics;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Adaptive High-Low Stop", "Адаптивный стоп по экстремумам")]
[HelperName("Adaptive High-Low Stop", Language = Constants.En)]
[HelperName("Адаптивный стоп по экстремумам", Language = Constants.Ru)]
[BlockDescription(nameof(AdaptiveShadowStop))]
[BlockHelperDescription(nameof(AdaptiveShadowStop), Constants.Ru)]
[BlockHelperDescription(nameof(AdaptiveShadowStop), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AdaptiveShadowStop : IValuesHandler, IOneSourceHandler, IPositionInputs, IDoubleReturns
{
    [BlockParameterName(nameof(AdaptiveShadowStop) + "." + nameof(BarsMax))]
    [HelperName("Bars at ER = 0", Constants.En)]
    [HelperName("Свечей при ER = 0", Constants.Ru)]
    [BlockDescription(nameof(AdaptiveShadowStop) + "." + nameof(BarsMax))]
    [BlockHelperDescription(nameof(AdaptiveShadowStop) + "." + nameof(BarsMax), Constants.Ru)]
    [BlockHelperDescription(nameof(AdaptiveShadowStop) + "." + nameof(BarsMax), Constants.En)]
    [HandlerParameter(true, "15", Min = "1", Max = "20", Step = "1", Name = "BarsMax")]
    public int BarsMax { get; set; } = 15;

    [BlockParameterName(nameof(AdaptiveShadowStop) + "." + nameof(BarsMin))]
    [HelperName("Bars at ER = 1", Constants.En)]
    [HelperName("Свечей при ER = 1", Constants.Ru)]
    [BlockDescription(nameof(AdaptiveShadowStop) + "." + nameof(BarsMin))]
    [BlockHelperDescription(nameof(AdaptiveShadowStop) + "." + nameof(BarsMin), Constants.Ru)]
    [BlockHelperDescription(nameof(AdaptiveShadowStop) + "." + nameof(BarsMin), Constants.En)]
    [HandlerParameter(true, "3", Min = "1", Max = "20", Step = "1", Name = "BarsMin")]
    public int BarsMin { get; set; } = 3;

    [BlockParameterName(nameof(AdaptiveShadowStop) + "." + nameof(ERPeriod))]
    [HelperName("ER period", Constants.En)]
    [HelperName("Период ER", Constants.Ru)]
    [BlockDescription(nameof(AdaptiveShadowStop) + "." + nameof(ERPeriod))]
    [BlockHelperDescription(nameof(AdaptiveShadowStop) + "." + nameof(ERPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(AdaptiveShadowStop) + "." + nameof(ERPeriod), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "20", Step = "1", Name = "ERPeriod")]
    public int ERPeriod { get; set; }

    public double Execute(IPosition? position, int barNum)
    {
        if (position == null || barNum < 0 || barNum < position.EntryBarNum ||
            !position.IsActiveForBar(barNum))
            return 0;

        if (BarsMax is < 1 or > 20) throw new ArgumentOutOfRangeException(nameof(BarsMax));
        if (BarsMin is < 1 or > 20) throw new ArgumentOutOfRangeException(nameof(BarsMin));
        if (ERPeriod is < 0 or > 20) throw new ArgumentOutOfRangeException(nameof(ERPeriod));

        bool buy = position.IsLong;
        var security = position.Security;
        var prices = buy ? security.LowPrices : security.HighPrices;
        double stop = position.GetStop(barNum);
        if (!double.IsFinite(stop)) stop = 0;
        if (barNum >= prices.Count) return stop;

        // The current bar is one of the requested bars. Until the first
        // complete ER sample, use the fixed window, including bar zero.
        int length = BarsMax;
        if (ERPeriod > 0 && barNum >= ERPeriod && BarsMax != BarsMin)
            length = Window(security.ClosePrices, barNum);

        int start = Math.Max(0, barNum - (length - 1));
        double price = prices[start];
        for (int j = start + 1; j <= barNum; j++)
            price = buy ? Math.Min(price, prices[j]) : Math.Max(price, prices[j]);
        if (!double.IsFinite(price)) return stop;

        // Do not infer a past order from the previous output of this handler.
        return stop == 0 ? price : buy ? Math.Max(stop, price) : Math.Min(stop, price);
    }

    private int Window(IList<double> closes, int end)
    {
        if (end >= closes.Count) return BarsMax;
        int first = end - ERPeriod;
        double origin = closes[first], last = closes[end];
        if (!double.IsFinite(origin) || !double.IsFinite(last) || origin == last)
            return BarsMax;
        double prev = origin, path = 0;
        for (int j = first + 1; j <= end; ++j)
        {
            double current = closes[j];
            if (!double.IsFinite(current)) return BarsMax;
            path += Math.Abs(current - prev);
            prev = current;
        }

        double move = Math.Abs(last - origin);
        double value = BarsMax + (BarsMin - BarsMax) * (move / path);
        // Twenty nonnegative differences, then scaling by at most 19.
        // Near a half-integer compare exact distances before rounding. The
        // tolerance only selects the exact path and never snaps a price.
        if (!double.IsFinite(value) || !double.IsFinite(path) ||
            Math.Abs(value - (Math.Floor(value) + 0.5)) < 1e-12)
            return ExactWindow(closes, first, end);
        return (int)Math.Round(value, MidpointRounding.ToEven);
    }

    private int ExactWindow(IList<double> closes, int first, int end)
    {
        // Express all finite binary64 prices in the same integer unit.
        // A shared exponent keeps the typical integer within a single word.
        int exponent = 2046;
        for (int i = first; i <= end; i++)
            if (closes[i] != 0) exponent = Math.Min(exponent, Exponent(closes[i]));
        BigInteger start = Units(closes[first], exponent), prior = start, path = 0;
        for (int i = first + 1; i <= end; i++)
        {
            BigInteger next = Units(closes[i], exponent);
            path += BigInteger.Abs(next - prior);
            prior = next;
        }
        BigInteger numerator = BarsMax * path + (BarsMin - BarsMax) * BigInteger.Abs(prior - start);
        int whole = (int)BigInteger.DivRem(numerator, path, out var rem);
        int side = (2 * rem).CompareTo(path);
        return side > 0 || (side == 0 && (whole & 1) != 0) ? whole + 1 : whole;
    }

    private static int Exponent(double value) =>
        Math.Max(1, (int)((BitConverter.DoubleToUInt64Bits(value) >> 52) & 2047));

    private static BigInteger Units(double value, int exponent)
    {
        if (value == 0) return 0;
        ulong bits = BitConverter.DoubleToUInt64Bits(value);
        long sig = (long)(bits & ((1UL << 52) - 1));
        if (((bits >> 52) & 2047) != 0) sig |= 1L << 52;
        return new BigInteger(value < 0 ? -sig : sig) << (Exponent(value) - exponent);
    }
}

