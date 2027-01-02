using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Кластерный анализ · TT")]
[LocalizedHandlerName("Volume Value Area Boundary per Bar", "Граница области объёма на баре")]
[HelperName("Volume Value Area Boundary per Bar", Language = Constants.En)]
[HelperName("Граница области объёма на баре", Language = Constants.Ru)]
[BlockDescription(nameof(VoPHnd))]
[BlockHelperDescription(nameof(VoPHnd), Constants.Ru)]
[BlockHelperDescription(nameof(VoPHnd), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Width")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class VoPHnd : IStreamHandler, IContextUses, IDoubleReturns
{
    public IContext Context { private get; set; } = null!;

    [HelperName("Volume share, %", Constants.En)]
    [HelperName("Доля объёма, %", Constants.Ru)]
    [BlockDescription(nameof(VoPHnd) + "." + nameof(CorePct))]
    [BlockHelperDescription(nameof(VoPHnd) + "." + nameof(CorePct), Constants.Ru)]
    [BlockHelperDescription(nameof(VoPHnd) + "." + nameof(CorePct), Constants.En)]
    [HandlerParameter(true, "80", Min = "30", Max = "100", Step = "10", EditorMin = "30", EditorMax = "100")]
    public int CorePct { get; set; } = 80;

    [HelperName("Upper boundary", Constants.En)]
    [HelperName("Верхняя граница", Constants.Ru)]
    [BlockDescription(nameof(VoPHnd) + "." + nameof(UpBorder))]
    [BlockHelperDescription(nameof(VoPHnd) + "." + nameof(UpBorder), Constants.Ru)]
    [BlockHelperDescription(nameof(VoPHnd) + "." + nameof(UpBorder), Constants.En)]
    [HandlerParameter(true, "true", NotOptimized = true)]
    public bool UpBorder { get; set; } = true;

    public IList<double> Execute(ISecurity source, IList<double> widths)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(widths);
        ArgumentNullException.ThrowIfNull(Context);
        int percent = CorePct;
        bool upper = UpBorder;
        if (percent is < 30 or > 100)
            throw new ArgumentOutOfRangeException(nameof(CorePct));

        int steps = ClasteredBarsHnd.Steps(widths.Count == 0 ? 1 : widths[0]);
        var rows = ClasteredBarsHnd.Read(Context, source, steps);
        var bars = source.Bars;
        if (rows == null || rows.Count != bars.Count)
            throw new InvalidOperationException("Calculate cluster volumes for this instrument and width first.");

        // Cached prices are the first ticks of their clusters. The upper endpoint
        // is the final tick of the last cluster, not the start of the next one.
        decimal offset = upper && steps > 1 ? (steps - 1) * ClasteredBarsHnd.AsDecimal(source.Tick) : 0m;
        var result = new double[rows.Count];
        var buffer = Array.Empty<(decimal Price, decimal Lots)>();
        for (int i = 0; i < result.Length; i++)
        {
            var row = rows[i];
            if (row.Date != bars[i].Date)
                throw new InvalidOperationException("Cluster timestamps do not match the input bars.");
            if (row.Levels.Count > buffer.Length)
                buffer = new (decimal, decimal)[row.Levels.Count];
            int count = 0;
            decimal total = 0;
            foreach (var (price, volume) in row.Levels)
            {
                decimal lots = volume.Buy + volume.Sell + volume.Unknown;
                if (lots <= 0) continue;
                buffer[count++] = (price, lots);
                total += lots;
            }
            if (count == 0)
            {
                result[i] = double.NaN;
                continue;
            }

            var levels = buffer.AsSpan(0, count);
            levels.Sort();
            int left = 0;
            // Trading need not occur at every price. Use the midpoint in price,
            // not the median index of the occupied clusters. Lower wins a tie.
            decimal midpoint = levels[0].Price + (levels[^1].Price - levels[0].Price) / 2m;
            for (int j = 1; j < count; j++)
            {
                if (levels[j].Lots > levels[left].Lots ||
                    (levels[j].Lots == levels[left].Lots &&
                     Math.Abs(levels[j].Price - midpoint) < Math.Abs(levels[left].Price - midpoint)))
                    left = j;
            }
            int right = left;
            decimal included = levels[left].Lots;
            // Expand over nonempty clusters. Equal candidates enter together.
            while ((left > 0 || right + 1 < count) && included * 100m < total * percent)
            {
                decimal below = left > 0 ? levels[left - 1].Lots : 0m;
                decimal above = right + 1 < count ? levels[right + 1].Lots : 0m;
                if (below >= above) included += levels[--left].Lots;
                if (above >= below) included += levels[++right].Lots;
            }
            result[i] = (double)(upper ? levels[right].Price + offset : levels[left].Price);
        }
        return result;
    }
}
