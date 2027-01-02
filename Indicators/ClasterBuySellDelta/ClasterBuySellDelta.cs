using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Кластерный анализ · TT")]
[LocalizedHandlerName("Cluster Delta Cache", "Дельта по кластерам в кеше")]
[HelperName("Cluster Delta Cache", Language = Constants.En)]
[HelperName("Дельта по кластерам в кеше", Language = Constants.Ru)]
[BlockDescription(nameof(ClasterBuySellDelta))]
[BlockHelperDescription(nameof(ClasterBuySellDelta), Constants.Ru)]
[BlockHelperDescription(nameof(ClasterBuySellDelta), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Width")]
[OutputsCount(1)]
[OutputType(TemplateTypes.SECURITY)]
public sealed class ClasterBuySellDelta : IStreamHandler, IContextUses, ISecurityReturns
{
    private static readonly object CacheLock = new();
    private const string Prefix = "TSLabIndicators.ClasterBuySellDelta.v1:";
    private static readonly IReadOnlyDictionary<decimal, decimal> Empty =
        ReadOnlyDictionary<decimal, decimal>.Empty;

    public IContext Context { private get; set; } = null!;

    [HelperName("Count trades", Constants.En)]
    [HelperName("Считать сделки", Constants.Ru)]
    [BlockDescription(nameof(ClasterBuySellDelta) + "." + nameof(UseTradesCount))]
    [BlockHelperDescription(nameof(ClasterBuySellDelta) + "." + nameof(UseTradesCount), Constants.Ru)]
    [BlockHelperDescription(nameof(ClasterBuySellDelta) + "." + nameof(UseTradesCount), Constants.En)]
    [HandlerParameter(true, "false", NotOptimized = true)]
    public bool UseTradesCount { get; set; }

    // Keep distinct streams independent even when their symbols and intervals match.
    // The local context owns each table. Obsolete security instances can be collected.
    private sealed class Streams
    {
        public readonly ConditionalWeakTable<ISecurity, Snapshot> Items = new();
    }
    private sealed record Snapshot(IReadOnlyList<IReadOnlyDictionary<decimal, decimal>> Rows);

    private static string Key(double width, bool byCount)
    {
        if (!double.IsFinite(width)) throw new ArgumentOutOfRangeException(nameof(width));
        return Prefix + (byCount ? "count:" : "lots:") + Math.Max(1, width).ToString("R", CultureInfo.InvariantCulture);
    }

    /// <summary>Returns the last complete result for this stream, or null before it has run.
    /// Each row maps the lower price boundary to signed lots or signed trade count.</summary>
    public static IReadOnlyList<IReadOnlyDictionary<decimal, decimal>>? Read(
        IContext context, ISecurity source, double width, bool useTradesCount)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(source);
        return context.LoadObject(Key(width, useTradesCount)) is Streams streams
            && streams.Items.TryGetValue(source, out var item) ? item.Rows : null;
    }

    public ISecurity Execute(ISecurity source, IList<double> widths)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(widths);
        ArgumentNullException.ThrowIfNull(Context);
        bool byCount = UseTradesCount;
        double width = widths.Count == 0 ? 1 : widths[0];
        string key = Key(width, byCount);
        double tick = source.Tick, lotSize = byCount ? 1 : source.LotSize;
        if (!(tick > 0) || !double.IsFinite(tick) || !(lotSize > 0) || !double.IsFinite(lotSize))
            throw new ArgumentException("A positive tick size and lot size are required.", nameof(source));
        decimal size = AsDecimal(Math.Max(1, width)) * AsDecimal(tick);
        decimal lot = AsDecimal(lotSize);
        var rows = new IReadOnlyDictionary<decimal, decimal>[source.Bars.Count];
        for (int i = 0; i < rows.Length; i++)
        {
            var trades = source.GetTrades(i);
            if (trades.Count == 0)
            {
                rows[i] = Empty;
                continue;
            }

            var levels = new Dictionary<decimal, decimal>();
            for (int j = 0; j < trades.Count; j++)
            {
                var trade = trades[j];
                if (!double.IsFinite(trade.Price)) continue;
                decimal level = decimal.Floor(AsDecimal(trade.Price) / size) * size;
                levels.TryGetValue(level, out decimal delta);
                int sign = trade.Direction switch
                {
                    TradeDirection.Buy => 1,
                    TradeDirection.Sell => -1,
                    _ => 0
                };
                // A price with only unclassified trades still has an entry with delta zero.
                if (sign != 0 && (byCount || double.IsFinite(trade.Quantity) && trade.Quantity > 0))
                    delta += byCount ? sign : sign * AsDecimal(trade.Quantity);
                levels[level] = delta;
            }
            // Subtract quantities before converting to lots to avoid cancellation in float.
            if (lot != 1)
                foreach (decimal level in levels.Keys) levels[level] /= lot;
            rows[i] = new ReadOnlyDictionary<decimal, decimal>(levels);
        }

        // Publish only after all bars have been calculated. Never modify a previously returned view.
        lock (CacheLock)
        {
            if (Context.LoadObject(key) is not Streams cache)
            {
                cache = new Streams();
                Context.StoreObject(key, cache, false);
            }
            cache.Items.AddOrUpdate(source, new Snapshot(Array.AsReadOnly(rows)));
        }
        return source;
    }

    private static decimal AsDecimal(double value)
    {
        decimal compact = (decimal)value;
        return (double)compact == value
            ? compact
            : decimal.Parse(value.ToString("R", CultureInfo.InvariantCulture),
                NumberStyles.Float, CultureInfo.InvariantCulture);
    }
}
