using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Percentage Break-Even Stop", "Безубыток в процентах")]
[HelperName("Percentage Break-Even Stop", Language = Constants.En)]
[HelperName("Безубыток в процентах", Language = Constants.Ru)]
[BlockDescription(nameof(BreakEvenPercent))]
[BlockHelperDescription(nameof(BreakEvenPercent), Constants.Ru)]
[BlockHelperDescription(nameof(BreakEvenPercent), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class BreakEvenPercent : IValuesHandler, IOneSourceHandler, IPositionInputs, IDoubleReturns
{
    [BlockParameterName(nameof(BreakEvenPercent) + "." + nameof(NoLoss))]
    [HelperName("Offset from entry, %", Constants.En)]
    [HelperName("Отступ от цены входа, %", Constants.Ru)]
    [BlockDescription(nameof(BreakEvenPercent) + "." + nameof(NoLoss))]
    [BlockHelperDescription(nameof(BreakEvenPercent) + "." + nameof(NoLoss), Constants.Ru)]
    [BlockHelperDescription(nameof(BreakEvenPercent) + "." + nameof(NoLoss), Constants.En)]
    [HandlerParameter(true, "0.1", Min = "0.05", Max = "0.2", Step = "0.05", Name = "NoLoss")]
    public double NoLoss { get; set; } = 0.1;

    [BlockParameterName(nameof(BreakEvenPercent) + "." + nameof(Profit))]
    [HelperName("Activation threshold, %", Constants.En)]
    [HelperName("Порог переноса, %", Constants.Ru)]
    [BlockDescription(nameof(BreakEvenPercent) + "." + nameof(Profit))]
    [BlockHelperDescription(nameof(BreakEvenPercent) + "." + nameof(Profit), Constants.Ru)]
    [BlockHelperDescription(nameof(BreakEvenPercent) + "." + nameof(Profit), Constants.En)]
    [HandlerParameter(true, "0.3", Min = "0.2", Max = "1", Step = "0.05", Name = "Profit")]
    public double Profit { get; set; } = 0.3;

    public double Execute(IPosition? position, int barNum)
    {
        if (position == null || barNum < 0 || barNum < position.EntryBarNum ||
            !position.IsActiveForBar(barNum))
            return 0;

        double offset = Setting(NoLoss, 0.05, 0.20, nameof(NoLoss));
        double threshold = Setting(Profit, 0.20, 1, nameof(Profit));
        double entry = position.EntryPrice;
        double move = position.OpenMFEPct(barNum);
        if (!double.IsFinite(move) || !double.IsFinite(entry) || move <= threshold)
            return double.NaN;

        // A decimal price exactly on the trigger can produce an MFE just
        // above it (47,660 to 47,421.7 gives 0.5000000000000061%).
        // Only reject a reproducible touch. Never round the MFE series.
        bool buy = position.IsLong;
        if (move - threshold < 5e-14)
        {
            // MFE % can restart from the new cost basis after a scale-in.
            // Use this bar's basis, never the final average for the trade.
            double delta = position.OpenMFE(barNum);
            if (IsTouch(entry, buy, threshold, move, delta))
                return double.NaN;
            double basis = position.GetBalancePrice(barNum);
            if (basis != entry && IsTouch(basis, buy, threshold, move, delta))
                return double.NaN;
        }

        double distance = entry * (offset / 100);
        double stop = buy ? entry + distance : entry - distance;
        return double.IsFinite(stop) ? stop : double.NaN;
    }

    private static bool IsTouch(double entry, bool buy, double threshold, double move, double absoluteMove)
    {
        if (!double.IsFinite(entry) || entry < 1e-12 || entry > 1e24)
            return false;
        decimal price = (decimal)entry;
        decimal percent = (decimal)threshold;
        if ((double)price != entry || (double)percent != threshold)
            return false;
        decimal target = price + (buy ? 1 : -1) * price * percent / 100;
        double extreme = (double)target;
        if ((decimal)extreme != target)
            return false;

        // Subtract the same two quote values as the position does. One
        // representable price beyond the target must still trigger the stop.
        double delta = Math.Abs(extreme - entry);
        return delta == absoluteMove && (delta / entry * 100 == move || delta * 100 / entry == move);
    }

    private static double Setting(double value, double min, double max, string parameter)
    {
        // Repeated 0.05 steps can overshoot an endpoint or shift the trigger.
        // Snap only within the observed floating-point drift of a grid value.
        double nearest = Math.Round(value * 20) / 20;
        if (Math.Abs(nearest - value) <= 5e-16)
            value = nearest;
        if (!double.IsFinite(value) || value < min || value > max)
            throw new ArgumentOutOfRangeException(parameter);
        return value;
    }
}
