using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Кластерный анализ · TT")]
[LocalizedHandlerName("Cluster Trade Cache", "Сделки по кластерам в кеше")]
[HelperName("Cluster Trade Cache", Language = Constants.En)]
[HelperName("Сделки по кластерам в кеше", Language = Constants.Ru)]
[BlockDescription(nameof(Clasterizator))]
[BlockHelperDescription(nameof(Clasterizator), Constants.Ru)]
[BlockHelperDescription(nameof(Clasterizator), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Width")]
[OutputsCount(1)]
[OutputType(TemplateTypes.SECURITY)]
public sealed class Clasterizator : IStreamHandler, IContextUses, ISecurityReturns
{
    private static readonly object CacheLock = new();
    private const string Prefix = "TSLabIndicators.Clasterizator.v1:";
    private static readonly IReadOnlyDictionary<decimal, IReadOnlyList<ITrade>> Empty =
        ReadOnlyDictionary<decimal, IReadOnlyList<ITrade>>.Empty;

    public IContext Context { private get; set; } = null!;

    // Keep distinct streams independent even when their symbols and intervals match.
    // The local context owns each table. Obsolete security instances can be collected.
    private sealed class Streams
    {
        public readonly ConditionalWeakTable<ISecurity, Snapshot> Items = new();
    }
    private sealed record Snapshot(IReadOnlyList<IReadOnlyDictionary<decimal, IReadOnlyList<ITrade>>> Rows);

    private static string Key(double width)
    {
        if (!double.IsFinite(width)) throw new ArgumentOutOfRangeException(nameof(width));
        return Prefix + Math.Max(1, width).ToString("R", CultureInfo.InvariantCulture);
    }

    /// <summary>Returns the last complete result for this stream, or null before it has run.
    /// Each row maps the lower price boundary to the original trades, in source order.</summary>
    public static IReadOnlyList<IReadOnlyDictionary<decimal, IReadOnlyList<ITrade>>>? Read(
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
        double tick = source.Tick;
        if (!(tick > 0) || !double.IsFinite(tick))
            throw new ArgumentException("A positive tick size is required.", nameof(source));
        decimal size = AsDecimal(Math.Max(1, width)) * AsDecimal(tick);
        if (size <= 0) throw new ArgumentOutOfRangeException(nameof(source), "Tick size is too small.");
        var rows = new IReadOnlyDictionary<decimal, IReadOnlyList<ITrade>>[source.Bars.Count];
        for (int i = 0; i < rows.Length; i++)
        {
            var trades = source.GetTrades(i);
            if (trades.Count == 0)
            {
                rows[i] = Empty;
                continue;
            }

            var groups = new Dictionary<decimal, List<ITrade>>();
            for (int j = 0; j < trades.Count; j++)
            {
                ITrade trade = trades[j];
                if (!double.IsFinite(trade.Price)) continue;
                decimal price = AsDecimal(trade.Price);
                // Adjust a negative remainder so the lower boundary always belongs to the range.
                decimal remainder = price % size;
                decimal lower = price - remainder - (remainder < 0 ? size : 0);
                if (!groups.TryGetValue(lower, out var list))
                    groups.Add(lower, list = new List<ITrade>());
                list.Add(trade);
            }

            var levels = new Dictionary<decimal, IReadOnlyList<ITrade>>(groups.Count);
            foreach (var group in groups) levels.Add(group.Key, group.Value.AsReadOnly());
            rows[i] = new ReadOnlyDictionary<decimal, IReadOnlyList<ITrade>>(levels);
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
