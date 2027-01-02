using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Объёмный анализ · TT")]
[LocalizedHandlerName("Trade Volume per Bar", "Объём сделок за бар")]
[HelperName("Trade Volume per Bar", Language = Constants.En)]
[HelperName("Объём сделок за бар", Language = Constants.Ru)]
[BlockDescription(nameof(BarBuySellQuantityHnd))]
[BlockHelperDescription(nameof(BarBuySellQuantityHnd), Constants.Ru)]
[BlockHelperDescription(nameof(BarBuySellQuantityHnd), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class BarBuySellQuantityHnd : IStreamHandler, IContextUses, IDoubleReturns
{
    public IContext Context { private get; set; } = null!;

    [HelperName("Direction", Constants.En)]
    [HelperName("Направление", Constants.Ru)]
    [BlockDescription(nameof(BarBuySellQuantityHnd) + "." + nameof(Direction))]
    [BlockHelperDescription(nameof(BarBuySellQuantityHnd) + "." + nameof(Direction), Constants.Ru)]
    [BlockHelperDescription(nameof(BarBuySellQuantityHnd) + "." + nameof(Direction), Constants.En)]
    [HandlerParameter(true, "Unknown", NotOptimized = true)]
    public TradeDirection Direction { get; set; } = TradeDirection.Unknown;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var side = Direction;
        if (side is not (TradeDirection.Unknown or TradeDirection.Buy or TradeDirection.Sell))
            throw new ArgumentOutOfRangeException(nameof(Direction));

        var bars = source.Bars;
        if (bars.Count == 0) return Array.Empty<double>();
        var rows = BaseClasterizatorHnd.Read(Context, source);
        if (rows is null || rows.Count != bars.Count)
            throw new InvalidOperationException("Connect Buy and Sell Volume Cache by Price to the input.");

        var result = new double[bars.Count];
        for (int i = 0; i < result.Length; ++i)
        {
            var row = rows[i];
            if (row.Date != bars[i].Date)
                throw new InvalidOperationException("Cached trades do not match the source bar dates.");

            // Price levels already contain lots. Keep unmarked trades separate
            // and start a new total for each bar, including bars with no trades.
            decimal total = 0;
            foreach (var level in row.Levels.Values)
                total += side switch
                {
                    TradeDirection.Buy => level.Buy,
                    TradeDirection.Sell => level.Sell,
                    _ => level.Unknown
                };
            result[i] = (double)total;
        }
        return result;
    }
}
