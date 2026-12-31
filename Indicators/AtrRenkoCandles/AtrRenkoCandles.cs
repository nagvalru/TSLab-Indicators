using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("ATR Renko Candles", "Свечи Ренко по ATR")]
[HelperName("ATR Renko Candles", Language = Constants.En)]
[HelperName("Свечи Ренко по ATR", Language = Constants.Ru)]
[BlockDescription(nameof(AtrRenkoCandles))]
[BlockHelperDescription(nameof(AtrRenkoCandles), Constants.Ru)]
[BlockHelperDescription(nameof(AtrRenkoCandles), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.SECURITY)]
public sealed class AtrRenkoCandles : IBar2BarHandler
{
    [HelperName("Multiplier", Constants.En)]
    [HelperName("Коэффициент", Constants.Ru)]
    [BlockDescription(nameof(AtrRenkoCandles) + "." + nameof(atrK))]
    [BlockHelperDescription(nameof(AtrRenkoCandles) + "." + nameof(atrK), Constants.Ru)]
    [BlockHelperDescription(nameof(AtrRenkoCandles) + "." + nameof(atrK), Constants.En)]
    [HandlerParameter(true, "1", Min = "0.1", Max = "1", Step = "0.1", EditorMin = "0.1", EditorMax = "1")]
    public double atrK { get; set; } = 1;

    [HelperName("ATR period", Constants.En)]
    [HelperName("Период ATR", Constants.Ru)]
    [BlockDescription(nameof(AtrRenkoCandles) + "." + nameof(atrPeriod))]
    [BlockHelperDescription(nameof(AtrRenkoCandles) + "." + nameof(atrPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(AtrRenkoCandles) + "." + nameof(atrPeriod), Constants.En)]
    [HandlerParameter(true, "500", Min = "100", Max = "1000", Step = "50", EditorMin = "100", EditorMax = "1000")]
    public int atrPeriod { get; set; } = 500;

    public ISecurity Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (atrPeriod is < 100 or > 1000)
            throw new ArgumentOutOfRangeException(nameof(atrPeriod));

        // This variant always uses Wilder's ATR and supports longer periods.
        return AdaptiveRenkoCandles.Calculate(source, atrK, 0, atrPeriod, nameof(atrK));
    }
}
