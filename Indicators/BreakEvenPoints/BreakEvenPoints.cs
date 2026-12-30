using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Break-Even Stop with Offset", "Безубыток с отступом")]
[HelperName("Break-Even Stop with Offset", Language = Constants.En)]
[HelperName("Безубыток с отступом", Language = Constants.Ru)]
[BlockDescription(nameof(BreakEvenPoints))]
[BlockHelperDescription(nameof(BreakEvenPoints), Constants.Ru)]
[BlockHelperDescription(nameof(BreakEvenPoints), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class BreakEvenPoints : IValuesHandler, IOneSourceHandler, IPositionInputs, IDoubleReturns
{
    [BlockParameterName(nameof(BreakEvenPoints) + "." + nameof(NoLoss))]
    [HelperName("Offset from entry", Constants.En)]
    [HelperName("Отступ от цены входа", Constants.Ru)]
    [BlockDescription(nameof(BreakEvenPoints) + "." + nameof(NoLoss))]
    [BlockHelperDescription(nameof(BreakEvenPoints) + "." + nameof(NoLoss), Constants.Ru)]
    [BlockHelperDescription(nameof(BreakEvenPoints) + "." + nameof(NoLoss), Constants.En)]
    [HandlerParameter(true, "100", Min = "10", Max = "200", Step = "10", Name = "NoLoss")]
    public double NoLoss { get; set; } = 100;

    [BlockParameterName(nameof(BreakEvenPoints) + "." + nameof(Profit))]
    [HelperName("Activation threshold", Constants.En)]
    [HelperName("Порог переноса", Constants.Ru)]
    [BlockDescription(nameof(BreakEvenPoints) + "." + nameof(Profit))]
    [BlockHelperDescription(nameof(BreakEvenPoints) + "." + nameof(Profit), Constants.Ru)]
    [BlockHelperDescription(nameof(BreakEvenPoints) + "." + nameof(Profit), Constants.En)]
    [HandlerParameter(true, "400", Min = "10", Max = "500", Step = "10", Name = "Profit")]
    public double Profit { get; set; } = 400;

    public double Execute(IPosition? position, int barNum)
    {
        if (position == null || barNum < 0 || barNum < position.EntryBarNum ||
            !position.IsActiveForBar(barNum))
            return 0;

        if (!double.IsFinite(NoLoss) || NoLoss < 10 || NoLoss > 200)
            throw new ArgumentOutOfRangeException(nameof(NoLoss));
        if (!double.IsFinite(Profit) || Profit < 10 || Profit > 500)
            throw new ArgumentOutOfRangeException(nameof(Profit));

        // A numeric placeholder can trigger a real stop in the Lab. In
        // particular, a short can close immediately if given a zero price.
        double excursion = position.OpenMFE(barNum);
        if (!double.IsFinite(excursion) || excursion <= Profit)
            return double.NaN;

        // Both settings are in price units. Do not scale them by position size.
        double stop = position.EntryPrice + (position.IsLong ? NoLoss : -NoLoss);
        return double.IsFinite(stop) ? stop : double.NaN;
    }
}

