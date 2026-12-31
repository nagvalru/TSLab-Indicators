using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Consecutive Bullish Candles", "Бычьи свечи подряд")]
[HelperName("Consecutive Bullish Candles", Language = Constants.En)]
[HelperName("Бычьи свечи подряд", Language = Constants.Ru)]
[BlockDescription(nameof(NWhiteBarsInARow))]
[BlockHelperDescription(nameof(NWhiteBarsInARow), Constants.Ru)]
[BlockHelperDescription(nameof(NWhiteBarsInARow), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.BOOL)]
public sealed class NWhiteBarsInARow : IStreamHandler, IOneSourceHandler, ISecurityInputs, IBooleanReturns
{
    [HelperName("Candles", Constants.En)]
    [HelperName("Число свечей", Constants.Ru)]
    [BlockDescription(nameof(NWhiteBarsInARow) + "." + nameof(NBars))]
    [BlockHelperDescription(nameof(NWhiteBarsInARow) + "." + nameof(NBars), Constants.Ru)]
    [BlockHelperDescription(nameof(NWhiteBarsInARow) + "." + nameof(NBars), Constants.En)]
    [HandlerParameter(true, "3", Min = "3", Max = "10", Step = "1", EditorMin = "3", EditorMax = "10")]
    public int NBars { get; set; } = 3;

    [HelperName("Bars back", Constants.En)]
    [HelperName("Сдвиг в барах", Constants.Ru)]
    [BlockDescription(nameof(NWhiteBarsInARow) + "." + nameof(backshift))]
    [BlockHelperDescription(nameof(NWhiteBarsInARow) + "." + nameof(backshift), Constants.Ru)]
    [BlockHelperDescription(nameof(NWhiteBarsInARow) + "." + nameof(backshift), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "5", Step = "1", EditorMin = "0", EditorMax = "5")]
    public int backshift { get; set; }

    public IList<bool> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int required = NBars, shift = backshift;
        if (required is < 3 or > 10)
            throw new ArgumentOutOfRangeException(nameof(NBars));
        if (shift is < 0 or > 5)
            throw new ArgumentOutOfRangeException(nameof(backshift));

        var opens = source.OpenPrices;
        var closes = source.ClosePrices;
        var result = new bool[closes.Count];
        int run = 0;
        // Shift the whole N-candle window. The first possible result is at N - 1 + shift.
        for (int i = shift; i < result.Length; ++i)
        {
            int end = i - shift;
            double open = opens[end], close = closes[end];
            run = double.IsFinite(open) && double.IsFinite(close) && close > open ? run + 1 : 0;
            result[i] = run >= required;
        }
        return result;
    }
}
