using System.Collections.ObjectModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;
using BaseBar = TSLabIndicators.BaseClasterizatorHnd.Bar;
using Volume = TSLabIndicators.BaseClasterizatorHnd.Volume;

namespace TSLabIndicators;

[HandlerCategory("Кластерный анализ · TT")]
[LocalizedHandlerName("Buy and Sell Volume Cache by Cluster", "Объём покупок и продаж по кластерам в кеше")]
[HelperName("Buy and Sell Volume Cache by Cluster", Language = Constants.En)]
[HelperName("Объём покупок и продаж по кластерам в кеше", Language = Constants.Ru)]
[BlockDescription(nameof(ClasteredBarsHnd))]
[BlockHelperDescription(nameof(ClasteredBarsHnd), Constants.Ru)]
[BlockHelperDescription(nameof(ClasteredBarsHnd), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Width")]
[OutputsCount(1)]
[OutputType(TemplateTypes.SECURITY)]
public sealed class ClasteredBarsHnd : IStreamHandler, IContextUses, ISecurityReturns
{
    private const string Prefix = "TSLabIndicators.ClasteredBarsHnd.v1:";
    private static readonly object CacheLock = new();
    private sealed class Streams
    {
        public readonly ConditionalWeakTable<ISecurity, Snapshot> Items = new();
    }

    private sealed record Snapshot(IReadOnlyList<BaseBar> Input, IReadOnlyList<BaseBar> Rows, ISecurity? Parent);
    public IContext Context { private get; set; } = null!;

    // Apply the same rule to the calculation and to lookups by downstream handlers.
    internal static int Steps(double width)
    {
        if (!double.IsFinite(width)) throw new ArgumentOutOfRangeException(nameof(width));
        if (width <= 1) return 1;
        double rounded = Math.Round(width, MidpointRounding.ToEven);
        if (rounded > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(width));
        return (int)rounded;
    }

    private static string Key(int steps) => Prefix + steps.ToString(CultureInfo.InvariantCulture);

    /// <summary>Reads the grouped rows for this stream and width, or null until the
    /// current upstream tables have been grouped or compressed at this width.</summary>
    public static IReadOnlyList<BaseBar>? Read(IContext context, ISecurity source, double width)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(source);
        if (context.LoadObject(Key(Steps(width))) is not Streams streams ||
            !streams.Items.TryGetValue(source, out var item))
            return null;

        // Follow the chain of smaller intervals. A new upstream snapshot invalidates
        // all of its descendants, including any result compressed more than once.
        var result = item.Rows;
        while (item.Parent is { } parent)
        {
            if (!streams.Items.TryGetValue(parent, out var origin) ||
                !ReferenceEquals(item.Input, origin.Rows))
                return null;
            source = parent;
            item = origin;
        }
        return ReferenceEquals(item.Input, BaseClasterizatorHnd.Read(context, source)) ? result : null;
    }

    public ISecurity Execute(ISecurity source, IList<double> widths)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(widths);
        ArgumentNullException.ThrowIfNull(Context);
        int steps = Steps(widths.Count == 0 ? 1 : widths[0]);
        var input = BaseClasterizatorHnd.Read(Context, source);
        if (input == null || input.Count != source.Bars.Count)
            throw new InvalidOperationException("Connect the output of Buy and Sell Volume Cache by Price to the first input.");

        // One-tick rows already contain volumes in lots. Do not fetch trades or
        // divide by lot size again. At width one the original rows can be shared.
        var result = steps == 1 ? input : Group(input, source.Tick, steps);
        Store(Context, source, steps, input, result, null);
        return source;
    }

    internal static void Store(IContext context, ISecurity source, int steps, IReadOnlyList<BaseBar> input,
        IReadOnlyList<BaseBar> result, ISecurity? parent)
    {
        string key = Key(steps);
        lock (CacheLock)
        {
            if (context.LoadObject(key) is not Streams cache)
            {
                cache = new Streams();
                context.StoreObject(key, cache, false);
            }
            cache.Items.AddOrUpdate(source, new Snapshot(input, result, parent));
        }
    }

    private static IReadOnlyList<BaseBar> Group(IReadOnlyList<BaseBar> input, double tick, int steps)
    {
        if (!(tick > 0) || !double.IsFinite(tick)) throw new ArgumentOutOfRangeException(nameof(tick));
        decimal size = AsDecimal(tick) * steps;
        if (size <= 0) throw new ArgumentOutOfRangeException(nameof(tick));
        var rows = new BaseBar[input.Count];
        for (int i = 0; i < rows.Length; i++)
        {
            var bar = input[i];
            if (bar.Levels.Count == 0)
            {
                rows[i] = bar;
                continue;
            }

            var levels = new Dictionary<decimal, Volume>();
            foreach (var (price, amount) in bar.Levels)
            {
                // Use a floor, not truncation toward zero, for negative prices.
                decimal rem = price % size;
                decimal lower = price - rem - (rem < 0 ? size : 0);
                levels.TryGetValue(lower, out var v);
                levels[lower] = new Volume(v.Buy + amount.Buy, v.Sell + amount.Sell, v.Unknown + amount.Unknown);
            }
            rows[i] = new BaseBar(bar.Date, new ReadOnlyDictionary<decimal, Volume>(levels));
        }
        return Array.AsReadOnly(rows);
    }

    internal static decimal AsDecimal(double value)
    {
        decimal compact = (decimal)value;
        return (double)compact == value
            ? compact
            : decimal.Parse(value.ToString("R", CultureInfo.InvariantCulture),
                NumberStyles.Float, CultureInfo.InvariantCulture);
    }
}
