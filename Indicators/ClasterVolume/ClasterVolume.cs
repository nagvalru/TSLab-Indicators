using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Кластерный анализ · TT")]
[LocalizedHandlerName("Cluster Volume Cache", "Объём по кластерам в кеше")]
[HelperName("Cluster Volume Cache", Language = Constants.En)]
[HelperName("Объём по кластерам в кеше", Language = Constants.Ru)]
[BlockDescription(nameof(ClasterVolume))]
[BlockHelperDescription(nameof(ClasterVolume), Constants.Ru)]
[BlockHelperDescription(nameof(ClasterVolume), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Width")]
[OutputsCount(1)]
[OutputType(TemplateTypes.SECURITY)]
public sealed class ClasterVolume : IStreamHandler, IContextUses, ISecurityReturns
{
    private static readonly object CacheLock = new();
    private const string Prefix = "TSLabIndicators.ClasterVolume.v1:";
    private static readonly IReadOnlyDictionary<decimal, decimal> Empty =
        ReadOnlyDictionary<decimal, decimal>.Empty;

    public IContext Context { private get; set; } = null!;

    // Keep distinct streams independent even when their symbols and intervals match.
    // The local context owns each table. Obsolete security instances can be collected.
    private sealed class Streams
    {
        public readonly ConditionalWeakTable<ISecurity, Snapshot> Items = new();
    }
    private sealed record Snapshot(IReadOnlyList<IReadOnlyDictionary<decimal, decimal>> Rows);

    private static string Key(double width)
    {
        if (!double.IsFinite(width)) throw new ArgumentOutOfRangeException(nameof(width));
        return Prefix + Math.Max(1, width).ToString("R", CultureInfo.InvariantCulture);
    }

    /// <summary>Returns the last complete result for this stream, or null before it has run.
    /// Each row maps the lower price boundary to total volume in lots.</summary>
    public static IReadOnlyList<IReadOnlyDictionary<decimal, decimal>>? Read(
        IContext context, ISecurity source, double width)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(source);
        return context.LoadObject(Key(width)) is Streams streams
            && streams.Items.TryGetValue(source, out var item) ? item.Rows : null;
    }

    public ISecurity Execute(ISecurity source, IList<double> widths)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(widths);
        ArgumentNullException.ThrowIfNull(Context);
        double width = widths.Count == 0 ? 1 : widths[0];
        string key = Key(width);
        double tick = source.Tick, lotSize = source.LotSize;
        if (!(tick > 0) || !double.IsFinite(tick) || !(lotSize > 0) || !double.IsFinite(lotSize))
            throw new ArgumentException("A positive tick size and lot size are required.", nameof(source));
        decimal size = AsDecimal(Math.Max(1, width)) * AsDecimal(tick);
        decimal lot = AsDecimal(lotSize);
        if (size <= 0 || lot <= 0) throw new ArgumentOutOfRangeException(nameof(source));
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
                double price = trade.Price, quantity = trade.Quantity;
                if (!double.IsFinite(price) || !double.IsFinite(quantity) || quantity <= 0) continue;
                decimal value = AsDecimal(price);
                decimal remainder = value % size;
                decimal keyPrice = value - remainder - (remainder < 0 ? size : 0);
                levels.TryGetValue(keyPrice, out decimal amount);
                levels[keyPrice] = amount + AsDecimal(quantity);
            }
            // Sum quantities before converting to lots, regardless of trade direction.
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
