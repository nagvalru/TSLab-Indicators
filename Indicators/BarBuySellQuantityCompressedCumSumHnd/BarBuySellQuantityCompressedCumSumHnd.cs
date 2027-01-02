using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Объёмный анализ · TT")]
[LocalizedHandlerName("Cumulative Trade Volume Within a Compressed Bar", "Объём сделок с начала сжатого бара")]
[HelperName("Cumulative Trade Volume Within a Compressed Bar", Language = Constants.En)]
[HelperName("Объём сделок с начала сжатого бара", Language = Constants.Ru)]
[BlockDescription(nameof(BarBuySellQuantityCompressedCumSumHnd))]
[BlockHelperDescription(nameof(BarBuySellQuantityCompressedCumSumHnd), Constants.Ru)]
[BlockHelperDescription(nameof(BarBuySellQuantityCompressedCumSumHnd), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[Input(1, TemplateTypes.SECURITY, false, "Compressed")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class BarBuySellQuantityCompressedCumSumHnd : IStreamHandler, IContextUses, IDoubleReturns
{
    public IContext Context { private get; set; } = null!;

    [HelperName("Direction", Constants.En)]
    [HelperName("Направление", Constants.Ru)]
    [BlockDescription(nameof(BarBuySellQuantityCompressedCumSumHnd) + "." + nameof(Direction))]
    [BlockHelperDescription(nameof(BarBuySellQuantityCompressedCumSumHnd) + "." + nameof(Direction), Constants.Ru)]
    [BlockHelperDescription(nameof(BarBuySellQuantityCompressedCumSumHnd) + "." + nameof(Direction), Constants.En)]
    [HandlerParameter(true, "Unknown", NotOptimized = true)]
    public TradeDirection Direction { get; set; } = TradeDirection.Unknown;

    public IList<double> Execute(ISecurity source, ISecurity compressed)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(compressed);
        var side = Direction;
        if (side is not (TradeDirection.Unknown or TradeDirection.Buy or TradeDirection.Sell))
            throw new ArgumentOutOfRangeException(nameof(Direction));

        var bars = source.Bars;
        var groups = compressed.Bars;
        if (bars.Count == 0 && groups.Count == 0) return Array.Empty<double>();
        if (source.SecurityDescription.Name != compressed.SecurityDescription.Name ||
            source.LotSize != compressed.LotSize || source.Tick != compressed.Tick)
            throw new ArgumentException("Compress the same instrument as the first input.", nameof(compressed));
        if (source.IntervalInstance >= compressed.IntervalInstance)
            throw new ArgumentException("The second interval must be longer than the first.", nameof(compressed));

        var rows = BaseClasterizatorHnd.Read(Context, source);
        if (rows is null || rows.Count != bars.Count)
            throw new InvalidOperationException("Connect Buy and Sell Volume Cache by Price to the first input.");

        var result = new double[bars.Count];
        int next = 0;
        foreach (var group in groups)
        {
            // The mapping is inclusive. A shifted or partial first group can start
            // earlier than the first available source bar.
            int first = group.OriginalFirstIndex, last = group.OriginalLastIndex;
            if (first != next || last < first || last >= rows.Count ||
                group.Date > bars[first].Date || (first > 0 && group.Date <= bars[first - 1].Date))
                throw InvalidMapping();

            decimal running = 0;
            for (int i = first; i <= last; ++i)
            {
                if (rows[i].Date != bars[i].Date) throw InvalidMapping();
                // Only consume this source bar. The final compressed volume would
                // reveal later trades on the earlier bars of the same interval.
                foreach (var amount in rows[i].Levels.Values)
                    running += side switch
                    {
                        TradeDirection.Buy => amount.Buy,
                        TradeDirection.Sell => amount.Sell,
                        _ => amount.Unknown
                    };
                result[i] = (double)running;
            }
            next = last + 1;
        }
        if (next != rows.Count) throw InvalidMapping();
        return result;
    }

    private static InvalidOperationException InvalidMapping() =>
        new("The compressed bars must cover every source bar exactly once, in chronological order.");
}
