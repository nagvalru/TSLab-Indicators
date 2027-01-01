using System.Globalization;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Order Book Volume Difference History", "История разности объёмов в стакане")]
[HelperName("Order Book Volume Difference History", Language = Constants.En)]
[HelperName("История разности объёмов в стакане", Language = Constants.Ru)]
[BlockDescription(nameof(QueueDelta))]
[BlockHelperDescription(nameof(QueueDelta), Constants.Ru)]
[BlockHelperDescription(nameof(QueueDelta), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class QueueDelta : IBar2DoubleHandler, IContextUses, INeedVariableId
{
    private const string Stamp = "yyyy.MM.dd HH:mm:ss.fff";
    private static readonly object FileLock = new();
    public IContext Context { private get; set; } = null!;
    public string VariableId { get; set; } = Guid.NewGuid().ToString("N");

    [BlockParameterName("QueueDelta.DirPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("QueueDelta.DirPath")]
    [BlockHelperDescription("QueueDelta.DirPath", Constants.Ru)]
    [BlockHelperDescription("QueueDelta.DirPath", Constants.En)]
    [HandlerParameter(true, "%temp%", Name = nameof(DirPath), NotOptimized = true)]
    public string DirPath { get; set; } = "%temp%";

    [BlockParameterName("QueueDelta.Record")]
    [HelperName("Record", Constants.En)]
    [HelperName("Запись", Constants.Ru)]
    [BlockDescription("QueueDelta.Record")]
    [BlockHelperDescription("QueueDelta.Record", Constants.Ru)]
    [BlockHelperDescription("QueueDelta.Record", Constants.En)]
    [HandlerParameter(true, "false", Name = nameof(Record), NotOptimized = true)]
    public bool Record { get; set; } = false;

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bars = source.Bars;
        if (bars.Count == 0) return Array.Empty<double>();
        if (!Context.IsLastBarClosed)
            throw new InvalidOperationException(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "ru"
                ? "Для сбора данных стакана нужен пересчёт по закрытым барам."
                : "Order book history requires recalculation on closed bars.");

        string path = FilePath(source);
        string key = $"{nameof(QueueDelta)}:{VariableId}";
        string? provider = source.DataSource?.Name;
        var history = Context.LoadObject(key) as History;
        DateTime first = bars[0].Date, last = bars[^1].Date;

        // A fresh run is a replay. The current book cannot reconstruct older bars.
        if (history is null || history.Path != path || history.Provider != provider ||
            last < history.Last || first < history.First)
        {
            history = new History(path, provider, first, last);
            Context.StoreObject(key, history);
        }

        lock (FileLock)
        {
            history.Refresh(first);
            if (last > history.Last && !history.Archive.ContainsKey(last))
            {
                var bids = source.GetBuyQueue(bars.Count - 1);
                var asks = source.GetSellQueue(bars.Count - 1);
                int depth = Math.Min(bids?.Count ?? 0, asks?.Count ?? 0);
                if (depth > 0)
                {
                    double delta = QDelta.Difference(bids!.Take(depth), asks!.Take(depth));
                    if (double.IsFinite(delta))
                    {
                        if (Record) history.Append(last, delta);
                        history.Live[last] = delta;
                    }
                }
            }
        }

        // Match timestamps exactly. Never fill a gap with the next snapshot.
        var result = new double[bars.Count];
        double value = first > history.Last ? history.LastValue : 0;
        for (int i = 0; i < bars.Count; ++i)
        {
            var date = bars[i].Date;
            if (history.Live.TryGetValue(date, out double live)) value = live;
            else if (history.Archive.TryGetValue(date, out double saved)) value = saved;
            else if (i == 0 && history.Previous.TryGetValue(date, out double carried)) value = carried;
            result[i] = value;
        }
        // Keep only the overlapping window, including its initial carried value.
        history.Previous.Clear();
        for (int i = 0; i < bars.Count; ++i) history.Previous[bars[i].Date] = result[i];
        if (first > history.First)
        {
            foreach (var date in history.Live.Keys.Where(d => d < first).ToArray()) history.Live.Remove(date);
        }
        history.First = first;
        history.Last = last;
        history.LastValue = value;
        return result;
    }

    private string FilePath(ISecurity source)
    {
        string folder = Environment.ExpandEnvironmentVariables(DirPath);
        if (!Path.IsPathFullyQualified(folder)) throw new ArgumentException("Expected an absolute folder path.", nameof(DirPath));
        string name = $"{source.Symbol}_{source.IntervalInstance}.txt";
        if (string.IsNullOrWhiteSpace(source.Symbol) || name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException("Invalid symbol or interval for an order book file.", nameof(source));
        return Path.Combine(Path.GetFullPath(folder), name);
    }

    private sealed class History(string path, string? provider, DateTime firstBar, DateTime lastBar)
    {
        public readonly string Path = path;
        public readonly string? Provider = provider;
        public DateTime First = firstBar, Last = lastBar;
        public double LastValue;
        public readonly Dictionary<DateTime, double> Archive = new(), Live = new(), Previous = new();
        private (long Size, DateTime Modified) _stamp = (-1, default);

        public void Refresh(DateTime first)
        {
            var file = new FileInfo(Path);
            if (!file.Exists)
            {
                Archive.Clear();
                _stamp = (-1, default);
                return;
            }
            if (_stamp == (file.Length, file.LastWriteTimeUtc)) return;
            using var stream = new FileStream(Path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(stream);
            Archive.Clear();
            while (reader.ReadLine() is { } line)
            {
                int sep = line.IndexOf(';');
                if (sep > 0 && DateTime.TryParseExact(line.AsSpan(0, sep).Trim(), Stamp,
                        CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) &&
                    time >= first && double.TryParse(line.AsSpan(sep + 1), NumberStyles.Float,
                        CultureInfo.InvariantCulture, out var value) && double.IsFinite(value))
                    Archive.TryAdd(time, value); // First observation wins on duplicate timestamps.
            }
            _stamp = (file.Length, file.LastWriteTimeUtc);
        }

        public void Append(DateTime date, double value)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path)!);
            using (var stream = new FileStream(Path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read))
            {
                bool newLine = stream.Length != 0 && stream.Seek(-1, SeekOrigin.End) >= 0 &&
                               stream.ReadByte() is not (10 or 13);
                stream.Position = stream.Length;
                using var writer = new StreamWriter(stream);
                if (newLine) writer.WriteLine();
                writer.WriteLine(FormattableString.Invariant($"{date:yyyy.MM.dd HH:mm:ss.fff};{value:R}"));
            }
            Archive[date] = value;
            var file = new FileInfo(Path);
            _stamp = (file.Length, file.LastWriteTimeUtc);
        }
    }
}
