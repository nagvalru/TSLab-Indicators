using System.Collections.ObjectModel;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;
using BaseBar = TSLabIndicators.BaseClasterizatorHnd.Bar;
using Volume = TSLabIndicators.BaseClasterizatorHnd.Volume;

namespace TSLabIndicators;

[HandlerCategory("Кластерный анализ · TT")]
[LocalizedHandlerName("Compress Cached Cluster Volumes", "Сжатие объёмов по кластерам в кеше")]
[HelperName("Compress Cached Cluster Volumes", Language = Constants.En)]
[HelperName("Сжатие объёмов по кластерам в кеше", Language = Constants.Ru)]
[BlockDescription(nameof(CompressClasteredBarsHnd))]
[BlockHelperDescription(nameof(CompressClasteredBarsHnd), Constants.Ru)]
[BlockHelperDescription(nameof(CompressClasteredBarsHnd), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(3)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[Input(1, TemplateTypes.SECURITY, false, "Compressed")]
[Input(2, TemplateTypes.DOUBLE, false, "Width")]
[OutputsCount(1)]
[OutputType(TemplateTypes.SECURITY)]
public sealed class CompressClasteredBarsHnd : IStreamHandler, IContextUses, ISecurityReturns
{
    public IContext Context { private get; set; } = null!;

    public ISecurity Execute(ISecurity source, ISecurity compressed, IList<double> widths)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(compressed);
        ArgumentNullException.ThrowIfNull(widths);
        ArgumentNullException.ThrowIfNull(Context);
        if (source.SecurityDescription.Name != compressed.SecurityDescription.Name ||
            source.Tick != compressed.Tick || source.LotSize != compressed.LotSize)
            throw new ArgumentException("Compress the same instrument as the first input.", nameof(compressed));
        if (source.IntervalInstance >= compressed.IntervalInstance)
            throw new ArgumentException("The second interval must be larger than the first.", nameof(compressed));

        int steps = ClasteredBarsHnd.Steps(widths.Count == 0 ? 1 : widths[0]);
        var rows = ClasteredBarsHnd.Read(Context, source, steps);
        var original = source.Bars;
        if (rows == null || rows.Count != original.Count)
            throw new InvalidOperationException("Calculate cluster volumes at the same width on the first input.");

        var target = compressed.Bars;
        var result = new BaseBar[target.Count];
        int next = 0;
        for (int i = 0; i < result.Length; i++)
        {
            // TSLab supplies inclusive indices, also for a partial first or last bar
            // and for shifted boundaries. Do not infer the range from a bar count.
            var bar = target[i];
            int first = bar.OriginalFirstIndex, last = bar.OriginalLastIndex;
            if (first != next || last < first || last >= rows.Count)
                throw InvalidMapping();
            var sums = new Dictionary<decimal, Volume>();
            for (int j = first; j <= last; j++)
            {
                var row = rows[j];
                if (row.Date != original[j].Date) throw InvalidMapping();
                foreach (var (price, volume) in row.Levels)
                {
                    sums.TryGetValue(price, out var total);
                    sums[price] = new Volume(total.Buy + volume.Buy,
                        total.Sell + volume.Sell, total.Unknown + volume.Unknown);
                }
            }
            result[i] = new BaseBar(bar.Date, new ReadOnlyDictionary<decimal, Volume>(sums));
            next = last + 1;
        }
        if (next != rows.Count) throw InvalidMapping();

        // Publish only a complete result. All input volumes are already in lots.
        ClasteredBarsHnd.Store(Context, compressed, steps, rows, Array.AsReadOnly(result), source);
        return compressed;
    }

    private static InvalidOperationException InvalidMapping() =>
        new("The compressed bars must cover the input history in order, without gaps or overlaps.");
}
