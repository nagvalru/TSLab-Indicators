using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Stepped Stop", "Ступенчатый стоп")]
[HelperName("Stepped Stop", Language = Constants.En)]
[HelperName("Ступенчатый стоп", Language = Constants.Ru)]
[BlockDescription(nameof(SteppedStop))]
[BlockHelperDescription(nameof(SteppedStop), Constants.Ru)]
[BlockHelperDescription(nameof(SteppedStop), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1, 12)]
[Input(0, TemplateTypes.POSITION, false, "Position")]
[Input(1, TemplateTypes.DOUBLE, false, "Initial")]
[Input(2, TemplateTypes.DOUBLE, false, "Threshold1")]
[Input(3, TemplateTypes.DOUBLE, false, "Offset1")]
[Input(4, TemplateTypes.DOUBLE, false, "Threshold2")]
[Input(5, TemplateTypes.DOUBLE, false, "Offset2")]
[Input(6, TemplateTypes.DOUBLE, false, "Threshold3")]
[Input(7, TemplateTypes.DOUBLE, false, "Offset3")]
[Input(8, TemplateTypes.DOUBLE, false, "Threshold4")]
[Input(9, TemplateTypes.DOUBLE, false, "Offset4")]
[Input(10, TemplateTypes.DOUBLE, false, "Threshold5")]
[Input(11, TemplateTypes.DOUBLE, false, "Offset5")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class SteppedStop : IValuesHandlerWithNumber, IOneSourceHandler, IPositionInput0, IDoubleInputs, IDoubleReturns
{
    [BlockParameterName(nameof(SteppedStop) + "." + nameof(UsePct))]
    [HelperName("Use percentages", Constants.En)]
    [HelperName("В процентах", Constants.Ru)]
    [BlockDescription(nameof(SteppedStop) + "." + nameof(UsePct))]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(UsePct), Constants.Ru)]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(UsePct), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true, Name = "UsePct")]
    public bool UsePct { get; set; } = false;

    [BlockParameterName(nameof(SteppedStop) + "." + nameof(BaseStop))]
    [HelperName("Initial offset", Constants.En)]
    [HelperName("Начальный отступ", Constants.Ru)]
    [BlockDescription(nameof(SteppedStop) + "." + nameof(BaseStop))]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(BaseStop), Constants.Ru)]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(BaseStop), Constants.En)]
    [HandlerParameter(true, "-500", Min = "-1000", Max = "1000", Step = "1", Name = "BaseStop")]
    public double BaseStop { get; set; } = -500;

    [BlockParameterName(nameof(SteppedStop) + "." + nameof(Profit1))]
    [HelperName("Threshold 1", Constants.En)]
    [HelperName("Порог 1", Constants.Ru)]
    [BlockDescription(nameof(SteppedStop) + "." + nameof(Profit1))]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Profit1), Constants.Ru)]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Profit1), Constants.En)]
    [HandlerParameter(true, "100", Min = "0", Max = "1000", Step = "1", Name = "Profit1")]
    public double Profit1 { get; set; } = 100;

    [BlockParameterName(nameof(SteppedStop) + "." + nameof(Stop1))]
    [HelperName("Offset 1", Constants.En)]
    [HelperName("Отступ 1", Constants.Ru)]
    [BlockDescription(nameof(SteppedStop) + "." + nameof(Stop1))]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Stop1), Constants.Ru)]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Stop1), Constants.En)]
    [HandlerParameter(true, "-200", Min = "-1000", Max = "1000", Step = "1", Name = "Stop1")]
    public double Stop1 { get; set; } = -200;

    [BlockParameterName(nameof(SteppedStop) + "." + nameof(Profit2))]
    [HelperName("Threshold 2", Constants.En)]
    [HelperName("Порог 2", Constants.Ru)]
    [BlockDescription(nameof(SteppedStop) + "." + nameof(Profit2))]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Profit2), Constants.Ru)]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Profit2), Constants.En)]
    [HandlerParameter(true, "500", Min = "0", Max = "1000", Step = "1", Name = "Profit2")]
    public double Profit2 { get; set; } = 500;

    [BlockParameterName(nameof(SteppedStop) + "." + nameof(Stop2))]
    [HelperName("Offset 2", Constants.En)]
    [HelperName("Отступ 2", Constants.Ru)]
    [BlockDescription(nameof(SteppedStop) + "." + nameof(Stop2))]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Stop2), Constants.Ru)]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Stop2), Constants.En)]
    [HandlerParameter(true, "0", Min = "-1000", Max = "1000", Step = "1", Name = "Stop2")]
    public double Stop2 { get; set; } = 0;

    [BlockParameterName(nameof(SteppedStop) + "." + nameof(Profit3))]
    [HelperName("Threshold 3", Constants.En)]
    [HelperName("Порог 3", Constants.Ru)]
    [BlockDescription(nameof(SteppedStop) + "." + nameof(Profit3))]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Profit3), Constants.Ru)]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Profit3), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "1000", Step = "1", Name = "Profit3")]
    public double Profit3 { get; set; } = 0;

    [BlockParameterName(nameof(SteppedStop) + "." + nameof(Stop3))]
    [HelperName("Offset 3", Constants.En)]
    [HelperName("Отступ 3", Constants.Ru)]
    [BlockDescription(nameof(SteppedStop) + "." + nameof(Stop3))]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Stop3), Constants.Ru)]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Stop3), Constants.En)]
    [HandlerParameter(true, "0", Min = "-1000", Max = "1000", Step = "1", Name = "Stop3")]
    public double Stop3 { get; set; } = 0;

    [BlockParameterName(nameof(SteppedStop) + "." + nameof(Profit4))]
    [HelperName("Threshold 4", Constants.En)]
    [HelperName("Порог 4", Constants.Ru)]
    [BlockDescription(nameof(SteppedStop) + "." + nameof(Profit4))]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Profit4), Constants.Ru)]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Profit4), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "1000", Step = "1", Name = "Profit4")]
    public double Profit4 { get; set; } = 0;

    [BlockParameterName(nameof(SteppedStop) + "." + nameof(Stop4))]
    [HelperName("Offset 4", Constants.En)]
    [HelperName("Отступ 4", Constants.Ru)]
    [BlockDescription(nameof(SteppedStop) + "." + nameof(Stop4))]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Stop4), Constants.Ru)]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Stop4), Constants.En)]
    [HandlerParameter(true, "0", Min = "-1000", Max = "1000", Step = "1", Name = "Stop4")]
    public double Stop4 { get; set; } = 0;

    [BlockParameterName(nameof(SteppedStop) + "." + nameof(Profit5))]
    [HelperName("Threshold 5", Constants.En)]
    [HelperName("Порог 5", Constants.Ru)]
    [BlockDescription(nameof(SteppedStop) + "." + nameof(Profit5))]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Profit5), Constants.Ru)]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Profit5), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "1000", Step = "1", Name = "Profit5")]
    public double Profit5 { get; set; } = 0;

    [BlockParameterName(nameof(SteppedStop) + "." + nameof(Stop5))]
    [HelperName("Offset 5", Constants.En)]
    [HelperName("Отступ 5", Constants.Ru)]
    [BlockDescription(nameof(SteppedStop) + "." + nameof(Stop5))]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Stop5), Constants.Ru)]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Stop5), Constants.En)]
    [HandlerParameter(true, "0", Min = "-1000", Max = "1000", Step = "1", Name = "Stop5")]
    public double Stop5 { get; set; } = 0;

    [BlockParameterName(nameof(SteppedStop) + "." + nameof(Profit6))]
    [HelperName("Threshold 6", Constants.En)]
    [HelperName("Порог 6", Constants.Ru)]
    [BlockDescription(nameof(SteppedStop) + "." + nameof(Profit6))]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Profit6), Constants.Ru)]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Profit6), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "1000", Step = "1", Name = "Profit6")]
    public double Profit6 { get; set; } = 0;

    [BlockParameterName(nameof(SteppedStop) + "." + nameof(Stop6))]
    [HelperName("Offset 6", Constants.En)]
    [HelperName("Отступ 6", Constants.Ru)]
    [BlockDescription(nameof(SteppedStop) + "." + nameof(Stop6))]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Stop6), Constants.Ru)]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Stop6), Constants.En)]
    [HandlerParameter(true, "0", Min = "-1000", Max = "1000", Step = "1", Name = "Stop6")]
    public double Stop6 { get; set; } = 0;

    [BlockParameterName(nameof(SteppedStop) + "." + nameof(Profit7))]
    [HelperName("Threshold 7", Constants.En)]
    [HelperName("Порог 7", Constants.Ru)]
    [BlockDescription(nameof(SteppedStop) + "." + nameof(Profit7))]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Profit7), Constants.Ru)]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Profit7), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "1000", Step = "1", Name = "Profit7")]
    public double Profit7 { get; set; } = 0;

    [BlockParameterName(nameof(SteppedStop) + "." + nameof(Stop7))]
    [HelperName("Offset 7", Constants.En)]
    [HelperName("Отступ 7", Constants.Ru)]
    [BlockDescription(nameof(SteppedStop) + "." + nameof(Stop7))]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Stop7), Constants.Ru)]
    [BlockHelperDescription(nameof(SteppedStop) + "." + nameof(Stop7), Constants.En)]
    [HandlerParameter(true, "0", Min = "-1000", Max = "1000", Step = "1", Name = "Stop7")]
    public double Stop7 { get; set; } = 0;

    // The value handler receives the bar number as the final argument.
    // No numeric inputs means the seven steps from the property grid.
    public double Execute(IPosition? position, int barNum)
    {
        ReadOnlySpan<double> pairs =
        [
            Profit1, Stop1, Profit2, Stop2, Profit3, Stop3, Profit4, Stop4,
            Profit5, Stop5, Profit6, Stop6, Profit7, Stop7
        ];
        return Calculate(position, barNum, BaseStop, pairs);
    }

    // The template engine supplies the final index after the numeric inputs.
    // Read the rows afresh on each bar. Retaining the first row would turn
    // changing inputs into constants. Do not mix inputs with unused defaults.
    public double Execute(IPosition? position, double initial, params double[] pairsAndBar)
    {
        if (pairsAndBar.Length is < 1 or > 11 || (pairsAndBar.Length & 1) == 0)
            throw new ArgumentException("Supply an initial stop and up to five complete profit/stop pairs.");
        int barNum = checked((int)pairsAndBar[^1]);
        return Calculate(position, barNum, initial, pairsAndBar.AsSpan(0, pairsAndBar.Length - 1));
    }

    private double Calculate(IPosition? position, int barNum, double initial, ReadOnlySpan<double> pairs)
    {
        if (position == null || barNum < 0 || barNum < position.EntryBarNum || !position.IsActiveForBar(barNum))
            return 0d;

        // OpenProfit is an amount for the entire open balance. The stop
        // itself is always a price, measured from the first fill.
        double previous = position.GetStop(barNum);
        bool hasStop = previous > 0 && double.IsFinite(previous);
        double fallback = hasStop ? previous : 0d;
        double entry = position.EntryPrice;
        double profit = UsePct ? position.OpenProfitPct(barNum) : position.OpenProfit(barNum);
        if (!double.IsFinite(initial) || !double.IsFinite(profit) || !double.IsFinite(entry))
            return fallback;

        double level = initial, lastProfit = 0d, lastStop = initial;
        for (int i = 0; i < pairs.Length; i += 2)
        {
            double trigger = pairs[i];
            if (trigger == 0d)
                break;
            double offset = pairs[i + 1];
            if (!double.IsFinite(trigger) || !double.IsFinite(offset))
                return fallback;
            if (trigger < lastProfit || offset < lastStop)
                throw new ArgumentException($"Step {i / 2 + 1}: profit thresholds and stop offsets must not decrease.");

            // Equality activates the step. At a repeated threshold the last
            // matching pair wins. A zero offset is a valid move to entry.
            if (profit >= trigger)
                level = offset;
            lastProfit = trigger;
            lastStop = offset;
        }

        bool isLong = position.IsLong;
        double signed = isLong ? level : -level;
        double candidate = UsePct ? entry * (1d + signed / 100d) : entry + signed;
        if (!double.IsFinite(candidate))
            return fallback;
        // Only a stop actually registered for this position limits a retreat.
        // Plotting a series alone does not place or remember a stop order.
        if (!hasStop)
            return candidate;
        return isLong ? Math.Max(candidate, previous) : Math.Min(candidate, previous);
    }
}
