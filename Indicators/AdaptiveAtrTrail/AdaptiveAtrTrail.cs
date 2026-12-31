using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Adaptive ATR Trailing Stop", "Следящий стоп по ATR")]
[HelperName("Adaptive ATR Trailing Stop", Language = Constants.En)]
[HelperName("Следящий стоп по ATR", Language = Constants.Ru)]
[BlockDescription(nameof(AdaptiveAtrTrail))]
[BlockHelperDescription(nameof(AdaptiveAtrTrail), Constants.Ru)]
[BlockHelperDescription(nameof(AdaptiveAtrTrail), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AdaptiveAtrTrail : IValuesHandler, IOneSourceHandler, IPositionInputs, IDoubleReturns
{
    [BlockParameterName(nameof(AdaptiveAtrTrail) + "." + nameof(StopLoss))]
    [HelperName("Initial stop, %", Constants.En)]
    [HelperName("Начальный стоп, %", Constants.Ru)]
    [BlockDescription(nameof(AdaptiveAtrTrail) + "." + nameof(StopLoss))]
    [BlockHelperDescription(nameof(AdaptiveAtrTrail) + "." + nameof(StopLoss), Constants.Ru)]
    [BlockHelperDescription(nameof(AdaptiveAtrTrail) + "." + nameof(StopLoss), Constants.En)]
    [HandlerParameter(true, "0.5", Min = "0.1", Max = "0.7", Step = "0.1", Name = "StopLoss")]
    public double StopLoss { get; set; } = 0.5;

    [BlockParameterName(nameof(AdaptiveAtrTrail) + "." + nameof(TrailEnable))]
    [HelperName("Activation threshold, %", Constants.En)]
    [HelperName("Порог включения, %", Constants.Ru)]
    [BlockDescription(nameof(AdaptiveAtrTrail) + "." + nameof(TrailEnable))]
    [BlockHelperDescription(nameof(AdaptiveAtrTrail) + "." + nameof(TrailEnable), Constants.Ru)]
    [BlockHelperDescription(nameof(AdaptiveAtrTrail) + "." + nameof(TrailEnable), Constants.En)]
    [HandlerParameter(true, "0.5", Min = "0.1", Max = "0.7", Step = "0.1", Name = "TrailEnable")]
    public double TrailEnable { get; set; } = 0.5;

    [BlockParameterName(nameof(AdaptiveAtrTrail) + "." + nameof(ATRperiod))]
    [HelperName("ATR period", Constants.En)]
    [HelperName("Период ATR", Constants.Ru)]
    [BlockDescription(nameof(AdaptiveAtrTrail) + "." + nameof(ATRperiod))]
    [BlockHelperDescription(nameof(AdaptiveAtrTrail) + "." + nameof(ATRperiod), Constants.Ru)]
    [BlockHelperDescription(nameof(AdaptiveAtrTrail) + "." + nameof(ATRperiod), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "10", Step = "1", Name = "ATRperiod")]
    public int ATRperiod { get; set; } = 5;

    [BlockParameterName(nameof(AdaptiveAtrTrail) + "." + nameof(ATRcoef))]
    [HelperName("ATR multiplier", Constants.En)]
    [HelperName("Множитель ATR", Constants.Ru)]
    [BlockDescription(nameof(AdaptiveAtrTrail) + "." + nameof(ATRcoef))]
    [BlockHelperDescription(nameof(AdaptiveAtrTrail) + "." + nameof(ATRcoef), Constants.Ru)]
    [BlockHelperDescription(nameof(AdaptiveAtrTrail) + "." + nameof(ATRcoef), Constants.En)]
    [HandlerParameter(true, "2", Min = "1", Max = "10", Step = "0.1", Name = "ATRcoef")]
    public double ATRcoef { get; set; } = 2;

    [BlockParameterName(nameof(AdaptiveAtrTrail) + "." + nameof(PriceType))]
    [HelperName("Reference price", Constants.En)]
    [HelperName("Опорная цена", Constants.Ru)]
    [BlockDescription(nameof(AdaptiveAtrTrail) + "." + nameof(PriceType))]
    [BlockHelperDescription(nameof(AdaptiveAtrTrail) + "." + nameof(PriceType), Constants.Ru)]
    [BlockHelperDescription(nameof(AdaptiveAtrTrail) + "." + nameof(PriceType), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "4", Step = "1", Name = "PriceType")]
    public int PriceType { get; set; } = 0;

    [BlockParameterName(nameof(AdaptiveAtrTrail) + "." + nameof(CoefBigBarToATR))]
    [HelperName("Wide bar threshold, ATR", Constants.En)]
    [HelperName("Порог широкой свечи, ATR", Constants.Ru)]
    [BlockDescription(nameof(AdaptiveAtrTrail) + "." + nameof(CoefBigBarToATR))]
    [BlockHelperDescription(nameof(AdaptiveAtrTrail) + "." + nameof(CoefBigBarToATR), Constants.Ru)]
    [BlockHelperDescription(nameof(AdaptiveAtrTrail) + "." + nameof(CoefBigBarToATR), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "4", Step = "0.1", Name = "CoefBigBarToATR")]
    public double CoefBigBarToATR { get; set; } = 0;

    [BlockParameterName(nameof(AdaptiveAtrTrail) + "." + nameof(FastModeATRcoef))]
    [HelperName("Wide bar multiplier", Constants.En)]
    [HelperName("Множитель для широкой свечи", Constants.Ru)]
    [BlockDescription(nameof(AdaptiveAtrTrail) + "." + nameof(FastModeATRcoef))]
    [BlockHelperDescription(nameof(AdaptiveAtrTrail) + "." + nameof(FastModeATRcoef), Constants.Ru)]
    [BlockHelperDescription(nameof(AdaptiveAtrTrail) + "." + nameof(FastModeATRcoef), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "10", Step = "1", Name = "FastModeATRcoef")]
    public double FastModeATRcoef { get; set; } = 0;

    [BlockParameterName(nameof(AdaptiveAtrTrail) + "." + nameof(BarsForStopStep))]
    [HelperName("Bars with an unchanged stop", Constants.En)]
    [HelperName("Свечей без изменения стопа", Constants.Ru)]
    [BlockDescription(nameof(AdaptiveAtrTrail) + "." + nameof(BarsForStopStep))]
    [BlockHelperDescription(nameof(AdaptiveAtrTrail) + "." + nameof(BarsForStopStep), Constants.Ru)]
    [BlockHelperDescription(nameof(AdaptiveAtrTrail) + "." + nameof(BarsForStopStep), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "10", Step = "1", Name = "BarsForStopStep")]
    public int BarsForStopStep { get; set; } = 0;

    [BlockParameterName(nameof(AdaptiveAtrTrail) + "." + nameof(StopStep))]
    [HelperName("Stop adjustment, %", Constants.En)]
    [HelperName("Шаг переноса, %", Constants.Ru)]
    [BlockDescription(nameof(AdaptiveAtrTrail) + "." + nameof(StopStep))]
    [BlockHelperDescription(nameof(AdaptiveAtrTrail) + "." + nameof(StopStep), Constants.Ru)]
    [BlockHelperDescription(nameof(AdaptiveAtrTrail) + "." + nameof(StopStep), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "0.5", Step = "0.05", Name = "StopStep")]
    public double StopStep { get; set; } = 0;

    // The control pane adds a binary floating-point step on each click.
    // Correct only drift around a declared tick, not off-grid inputs.
    private static double Setting(double value, int scale, double min, double max, string name)
    {
        double tick = Math.Round(value * scale) / scale;
        if (Math.Abs(value - tick) <= 2e-15 * Math.Max(1, Math.Abs(tick)))
            value = tick;
        if (!(value >= min && value <= max))
            throw new ArgumentOutOfRangeException(name);
        return value;
    }

    private static double AverageRange(ISecurity security, int bar, int period)
    {
        // The first complete range uses bars 0 and 1. During warm-up
        // use only ranges known at bar, never candles to its right.
        var highs = security.HighPrices;
        var lows = security.LowPrices;
        var closes = security.ClosePrices;
        int count = Math.Min(period, bar);
        double total = 0;
        for (int i = bar - count + 1; i <= bar; i++)
        {
            double high = highs[i], low = lows[i], prior = closes[i - 1];
            if (low > high || !double.IsFinite(prior) || !double.IsFinite(high) || !double.IsFinite(low))
                return double.NaN;
            // Span all three prices, including gaps in either direction.
            total += Math.Max(high, prior) - Math.Min(low, prior);
        }
        return total / count;
    }

    private static bool Unchanged(IPosition position, int bar, double active, int count)
    {
        // The current active stop is the first of the requested observations.
        if (count == 0 || bar - position.EntryBarNum < count)
            return false;
        for (int i = 1; i < count; i++)
            if (position.GetStop(bar - i) != active)
                return false;
        return true;
    }

    public double Execute(IPosition? position, int barNum)
    {
        if (position == null || barNum < 0 || barNum < position.EntryBarNum ||
            !position.IsActiveForBar(barNum))
            return 0;

        if (ATRperiod is < 1 or > 10)
            throw new ArgumentOutOfRangeException(nameof(ATRperiod));
        if (PriceType is < 0 or > 4)
            throw new ArgumentOutOfRangeException(nameof(PriceType));
        if (BarsForStopStep is < 0 or > 10)
            throw new ArgumentOutOfRangeException(nameof(BarsForStopStep));

        double loss = Setting(StopLoss, 10, 0.1, 0.7, nameof(StopLoss));
        double threshold = Setting(TrailEnable, 10, 0.1, 0.7, nameof(TrailEnable));
        double multiplier = Setting(ATRcoef, 10, 1, 10, nameof(ATRcoef));
        double wide = Setting(CoefBigBarToATR, 10, 0, 4, nameof(CoefBigBarToATR));
        double special = Setting(FastModeATRcoef, 1, 0, 10, nameof(FastModeATRcoef));
        double step = Setting(StopStep, 20, 0, 0.5, nameof(StopStep));

        bool buy = position.IsLong;
        int sign = buy ? 1 : -1;
        double entry = position.EntryPrice;
        if (!double.IsFinite(entry))
            return double.NaN;
        double level = Math.FusedMultiplyAdd(Math.Abs(entry), -sign * loss / 100, entry);

        // Equality does not activate trailing. With no prior close the
        // initial stop remains available even on the first bar of history.
        if (barNum > 0 && position.OpenMFEPct(barNum) > threshold)
        {
            var security = position.Security;
            var highs = security.HighPrices;
            var lows = security.LowPrices;
            var closes = security.ClosePrices;
            if (barNum >= highs.Count || barNum >= lows.Count || barNum >= closes.Count)
                return 0;
            double atr = AverageRange(security, barNum, ATRperiod);
            if (!double.IsFinite(atr))
                return double.NaN;
            if (special > 0 && wide > 0 && highs[barNum] - lows[barNum] > wide * atr)
            {
                double open = security.OpenPrices[barNum];
                if (buy ? closes[barNum] > open : closes[barNum] < open)
                    multiplier = special;
            }

            // Position extrema are measured from entry, not over the ATR window.
            double High() => highs[position.FindHighBar(barNum)];
            double Low() => lows[position.FindLowBar(barNum)];
            double basis = PriceType switch
            {
                1 => closes[barNum],
                2 => High(),
                3 => Low(),
                4 => High() / 2 + Low() / 2,
                _ => buy ? High() : Low()
            };
            level = basis - sign * (atr * multiplier);
        }

        // GetStop returns the stop in force, including execution tick rounding.
        // Without an exit there is no prior order to constrain the plotted line.
        double active = position.GetStop(barNum);
        if (active != 0)
        {
            level = buy ? Math.Max(level, active) : Math.Min(level, active);
            if (step > 0 && Unchanged(position, barNum, active, BarsForStopStep))
                level = Math.FusedMultiplyAdd(Math.Abs(level), sign * step / 100, level);
        }
        return double.IsFinite(level) ? level : double.NaN;
    }
}
