using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Two-Stage High-Low Stop", "Двухэтапный стоп по экстремумам")]
[HelperName("Two-Stage High-Low Stop", Language = Constants.En)]
[HelperName("Двухэтапный стоп по экстремумам", Language = Constants.Ru)]
[BlockDescription(nameof(TwoStageExtremesStop))]
[BlockHelperDescription(nameof(TwoStageExtremesStop), Constants.Ru)]
[BlockHelperDescription(nameof(TwoStageExtremesStop), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.POSITION)]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TwoStageExtremesStop : IValuesHandler, IOneSourceHandler, IPositionInputs, IDoubleReturns
{
    [BlockParameterName(nameof(TwoStageExtremesStop) + "." + nameof(EntryBars))]
    [HelperName("Initial lookback", Constants.En)]
    [HelperName("Свечей для начального стопа", Constants.Ru)]
    [BlockDescription(nameof(TwoStageExtremesStop) + "." + nameof(EntryBars))]
    [BlockHelperDescription(nameof(TwoStageExtremesStop) + "." + nameof(EntryBars), Constants.Ru)]
    [BlockHelperDescription(nameof(TwoStageExtremesStop) + "." + nameof(EntryBars), Constants.En)]
    [HandlerParameter(true, "5", Min = "1", Max = "20", Step = "1", Name = "EntryBars")]
    public int EntryBars { get; set; } = 5;

    [BlockParameterName(nameof(TwoStageExtremesStop) + "." + nameof(TrailBars))]
    [HelperName("Trailing lookback", Constants.En)]
    [HelperName("Свечей для переноса стопа", Constants.Ru)]
    [BlockDescription(nameof(TwoStageExtremesStop) + "." + nameof(TrailBars))]
    [BlockHelperDescription(nameof(TwoStageExtremesStop) + "." + nameof(TrailBars), Constants.Ru)]
    [BlockHelperDescription(nameof(TwoStageExtremesStop) + "." + nameof(TrailBars), Constants.En)]
    [HandlerParameter(true, "15", Min = "1", Max = "20", Step = "1", Name = "TrailBars")]
    public int TrailBars { get; set; } = 15;

    [BlockParameterName(nameof(TwoStageExtremesStop) + "." + nameof(TrailEnable))]
    [HelperName("Activation threshold, %", Constants.En)]
    [HelperName("Порог переноса, %", Constants.Ru)]
    [BlockDescription(nameof(TwoStageExtremesStop) + "." + nameof(TrailEnable))]
    [BlockHelperDescription(nameof(TwoStageExtremesStop) + "." + nameof(TrailEnable), Constants.Ru)]
    [BlockHelperDescription(nameof(TwoStageExtremesStop) + "." + nameof(TrailEnable), Constants.En)]
    [HandlerParameter(true, "0.5", Min = "0.1", Max = "0.7", Step = "0.1", Name = "TrailEnable")]
    public double TrailEnable { get; set; } = 0.5;

    public double Execute(IPosition? position, int barNum)
    {
        if (position == null || barNum < 0 || !position.IsActiveForBar(barNum))
            return 0;
        int entry = position.EntryBarNum;
        if (entry < 0 || entry > barNum) return 0;

        if (EntryBars is < 1 or > 20) throw new ArgumentOutOfRangeException(nameof(EntryBars));
        if (TrailBars is < 1 or > 20) throw new ArgumentOutOfRangeException(nameof(TrailBars));

        // Repeated 0.1 steps can drift at the boundaries and at strict equality.
        // Correct only the setting near a grid point. Keep the observed MFE intact.
        double trigger = TrailEnable;
        double nearest = Math.Round(trigger * 10) / 10;
        if (Math.Abs(trigger - nearest) <= 3e-16) trigger = nearest;
        if (!double.IsFinite(trigger) || trigger is < 0.1 or > 0.7)
            throw new ArgumentOutOfRangeException(nameof(TrailEnable));

        bool trailing = position.OpenMFEPct(barNum) > trigger;
        bool buy = position.IsLong;
        var prices = buy ? position.Security.LowPrices : position.Security.HighPrices;
        double previous = position.GetStop(barNum);
        if (!double.IsFinite(previous)) previous = 0;

        // Both windows include their last bar. Anchor the first at entry even if
        // the position is older than EntryBars. Index zero is a valid observation.
        int last = trailing ? barNum : entry;
        if (last >= prices.Count) return previous;
        int first = Math.Max(0, last - ((trailing ? TrailBars : EntryBars) - 1));
        double price = prices[first];
        for (int j = first + 1; j <= last; j++)
            price = buy ? Math.Min(price, prices[j]) : Math.Max(price, prices[j]);
        if (!double.IsFinite(price)) return previous;

        // Only an active stop constrains the rolling window, and only while trailing.
        if (!trailing || previous == 0) return price;
        return buy ? Math.Max(previous, price) : Math.Min(previous, price);
    }
}
