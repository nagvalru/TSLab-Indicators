using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Кластерный анализ · TT")]
[LocalizedHandlerName("Buy and Sell Volume Cache by Price", "Объём покупок и продаж по ценам в кеше")]
[HelperName("Buy and Sell Volume Cache by Price", Language = Constants.En)]
[HelperName("Объём покупок и продаж по ценам в кеше", Language = Constants.Ru)]
[BlockDescription(nameof(BaseClasterizatorHnd))]
[BlockHelperDescription(nameof(BaseClasterizatorHnd), Constants.Ru)]
[BlockHelperDescription(nameof(BaseClasterizatorHnd), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.SECURITY)]
public sealed class BaseClasterizatorHnd : IStreamHandler, IContextUses, ISecurityReturns
{
    // One immutable set of directional totals per level, in lots.
    public readonly record struct Volume(decimal Buy, decimal Sell, decimal Unknown);
    public readonly record struct Bar(DateTime Date, IReadOnlyDictionary<decimal, Volume> Levels);

    private const string Key = "TSLabIndicators.BaseClasterizatorHnd.v1";
    private static readonly object CacheLock = new();
    private sealed class Streams
    {
        public readonly ConditionalWeakTable<ISecurity, Snapshot> Items = new();
    }
    private sealed record Snapshot(IReadOnlyList<Bar> Rows);

    public IContext Context { private get; set; } = null!;

    /// <summary>Returns the last complete snapshot for this exact input in this script,
    /// or null if the block has not run. Keys are lower bounds in price units.</summary>
    public static IReadOnlyList<Bar>? Read(IContext context, ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(source);
        return context.LoadObject(Key) is Streams streams
            && streams.Items.TryGetValue(source, out var item) ? item.Rows : null;
    }

    public ISecurity Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(Context);
        double tick = source.Tick, lotSize = source.LotSize;
        if (!(tick > 0) || !double.IsFinite(tick) || !(lotSize > 0) || !double.IsFinite(lotSize))
            throw new ArgumentException("A positive tick size and lot size are required.", nameof(source));
        decimal step = AsDecimal(tick), lot = AsDecimal(lotSize);
        if (step <= 0 || lot <= 0) throw new ArgumentOutOfRangeException(nameof(source));

        var bars = source.Bars;
        var rows = new Bar[bars.Count];
        for (int i = 0; i < rows.Length; i++)
        {
            var trades = source.GetTrades(i);
            Dictionary<decimal, Volume>? levels = null;
            for (int j = 0; j < trades.Count; j++)
            {
                var trade = trades[j];
                double price = trade.Price, quantity = trade.Quantity;
                if (!double.IsFinite(price) || !double.IsFinite(quantity) || quantity <= 0) continue;
                decimal value = AsDecimal(price), amount = AsDecimal(quantity);
                // Floor to one tick, including prices below zero.
                decimal remainder = value % step;
                decimal level = value - remainder - (remainder < 0 ? step : 0);
                levels ??= new();
                levels.TryGetValue(level, out var v);
                levels[level] = trade.Direction switch
                {
                    TradeDirection.Buy => v with { Buy = v.Buy + amount },
                    TradeDirection.Sell => v with { Sell = v.Sell + amount },
                    _ => v with { Unknown = v.Unknown + amount }
                };
            }

            // Convert each sum once, so partial lots are not rounded per trade.
            if (levels != null && lot != 1)
                foreach (decimal price in levels.Keys)
                {
                    var v = levels[price];
                    levels[price] = new(v.Buy / lot, v.Sell / lot, v.Unknown / lot);
                }
            rows[i] = new(bars[i].Date, levels == null
                ? ReadOnlyDictionary<decimal, Volume>.Empty
                : new ReadOnlyDictionary<decimal, Volume>(levels));
        }

        // A feed can correct trades without changing bar dates. Rebuild on every run,
        // including optimization, then publish the whole snapshot in the local context.
        lock (CacheLock)
        {
            if (Context.LoadObject(Key) is not Streams cache)
            {
                cache = new Streams();
                Context.StoreObject(Key, cache, false);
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
