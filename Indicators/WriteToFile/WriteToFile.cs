using System.Globalization;
using System.Text;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Служебные элементы · TT")]
[LocalizedHandlerName("Write to file", "Запись в файл")]
[HelperName("Write to file", Constants.En)]
[HelperName("Запись в файл", Constants.Ru)]
[BlockDescription(nameof(WriteToFile))]
[BlockHelperDescription(nameof(WriteToFile), Constants.Ru)]
[BlockHelperDescription(nameof(WriteToFile), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1, 200)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[Input(1, TemplateTypes.DOUBLE, false, "Data")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class WriteToFile : IStreamHandler, IValuesHandlerWithNumber, IOneSourceHandler,
    ISecurityInput0, IDoubleInputs, IDoubleReturns, IContextUses
{
    private static readonly string[] Standard = ["TICKER", "PER", "DATE", "TIME", "OPEN", "HIGH", "LOW", "CLOSE", "VOL"];
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;
    private readonly List<double[]> pending = [];
    public IContext Context { private get; set; } = null!;

    // Keep the original spelling of Delimeter for saved parameter names.
    [HelperName("Delimiter", Constants.En)]
    [HelperName("Разделитель", Constants.Ru)]
    [BlockDescription("WriteToFile.Delimeter")]
    [BlockHelperDescription("WriteToFile.Delimeter", Constants.Ru)]
    [BlockHelperDescription("WriteToFile.Delimeter", Constants.En)]
    [HandlerParameter(true, ",", Name = nameof(Delimeter), NotOptimized = true)]
    public string Delimeter { get; set; } = ",";

    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("WriteToFile.DirPath")]
    [BlockHelperDescription("WriteToFile.DirPath", Constants.Ru)]
    [BlockHelperDescription("WriteToFile.DirPath", Constants.En)]
    [HandlerParameter(true, "%temp%", Name = nameof(DirPath), NotOptimized = true)]
    public string DirPath { get; set; } = "%temp%";

    [HelperName("Header", Constants.En)]
    [HelperName("Заголовок", Constants.Ru)]
    [BlockDescription("WriteToFile.Header")]
    [BlockHelperDescription("WriteToFile.Header", Constants.Ru)]
    [BlockHelperDescription("WriteToFile.Header", Constants.En)]
    [HandlerParameter(true, "DATA0", Name = nameof(Header), NotOptimized = true)]
    public string Header { get; set; } = "DATA0";

    [HelperName("Number format", Constants.En)]
    [HelperName("Формат числа", Constants.Ru)]
    [BlockDescription("WriteToFile.RealFormat")]
    [BlockHelperDescription("WriteToFile.RealFormat", Constants.Ru)]
    [BlockHelperDescription("WriteToFile.RealFormat", Constants.En)]
    [HandlerParameter(true, "0.000000", Name = nameof(RealFormat), NotOptimized = true)]
    public string RealFormat { get; set; } = "0.000000";

    private int ClosedCount(ISecurity source) =>
        Math.Clamp(Context.BarsCount - (Context.IsLastBarClosed ? 0 : 1), 0, source.Bars.Count);

    public IList<double> Execute(ISecurity source) => Execute(source, Array.Empty<IList<double>>());

    public IList<double> Execute(ISecurity source, params IList<double>[] data)
    {
        int count = ClosedCount(source);
        if (data.Any(series => series is null || series.Count < count))
            throw new ArgumentException("Every connected series must cover all closed bars.", nameof(data));
        Write(source, count, data.Length, (i, j) => data[j][i]);
        return new double[source.Bars.Count];
    }

    // The final scalar supplied by IValuesHandlerWithNumber is the bar index, never a data column.
    // Requiring the first scalar also keeps Execute(instrument, double[]) a stream call.
    public double Execute(ISecurity source, double first, params double[] rest)
    {
        int i = checked((int)(rest.Length == 0 ? first : rest[^1]));
        if (i == 0) pending.Clear();
        int count = ClosedCount(source);
        if (count == 0 && i == 0) Write(source, 0, rest.Length, (_, _) => 0);
        if (i < 0 || i >= count) return 0;
        if (i > pending.Count) throw new InvalidOperationException("Bars must arrive in order.");
        double[] row = rest.Length == 0 ? [] : new double[rest.Length];
        if (row.Length > 0)
        {
            row[0] = first;
            rest.AsSpan(0, rest.Length - 1).CopyTo(row.AsSpan(1));
        }
        if (i == pending.Count) pending.Add(row);
        else pending[i] = row;
        if (i == count - 1) Write(source, count, row.Length, (bar, col) => pending[bar][col]);
        return 0;
    }

    private string MakeHeader(int extras)
    {
        // Count connections first. Unused names never create an empty trailing field.
        var names = new List<string>(Standard);
        if (extras > 0)
        {
            var labels = (Header ?? "").Split(Delimeter, StringSplitOptions.TrimEntries);
            var seen = new HashSet<string>(Standard, StringComparer.OrdinalIgnoreCase);
            for (int j = 0; j < extras; j++)
            {
                string name = j < labels.Length ? labels[j].Trim('<', '>').Trim().ToUpperInvariant() : "";
                if (name.Length == 0) name = "DATA" + j.ToString(Culture);
                if (name.IndexOfAny(['<', '>', '\r', '\n']) >= 0 || !seen.Add(name))
                    throw new ArgumentException("Use distinct column names without line breaks or angle brackets.", nameof(Header));
                names.Add(name);
            }
        }
        return string.Join(Delimeter, names.Select(s => $"<{s}>"));
    }

    private void Write(ISecurity source, int count, int extras, Func<int, int, double> read)
    {
        if (string.IsNullOrEmpty(Delimeter) || Delimeter.IndexOfAny(['\r', '\n']) >= 0)
            throw new ArgumentException("Specify a nonempty field delimiter.", nameof(Delimeter));
        var symbol = source.Symbol;
        if (string.IsNullOrWhiteSpace(symbol) || symbol.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            symbol.Contains(Delimeter, StringComparison.Ordinal))
            throw new ArgumentException("The ticker must be a valid file name without the field delimiter.");
        var interval = source.IntervalInstance;
        var period = interval.Base == DataIntervals.MINUTE ? interval.Value.ToString(Culture) : interval.ToString();
        var header = MakeHeader(extras);
        string folder = Path.GetFullPath(Environment.ExpandEnvironmentVariables(DirPath));
        Directory.CreateDirectory(folder);
        string target = Path.Combine(folder, $"{symbol}_{interval}.txt");
        string temp = Path.Combine(folder, Path.GetRandomFileName());
        // Build a complete snapshot before replacing the previous export.
        var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (stream)
            using (var writer = new StreamWriter(stream, new UTF8Encoding(false), 16384))
            {
                writer.WriteLine(header);
                var row = new StringBuilder(160);
                void Field(double number)
                {
                    row.Append(Delimeter);
                    Span<char> buffer = stackalloc char[64];
                    ReadOnlySpan<char> text = number.TryFormat(buffer, out int n, RealFormat, Culture)
                        ? buffer[..n] : number.ToString(RealFormat, Culture).AsSpan();
                    if (text.IndexOfAny('\r', '\n') >= 0 || text.Contains(Delimeter, StringComparison.Ordinal))
                        throw new FormatException("The number format conflicts with the field delimiter.");
                    row.Append(text);
                }
                var bars = source.Bars;
                for (int i = 0; i < count; i++)
                {
                    var b = bars[i];
                    row.Clear().Append(symbol).Append(Delimeter).Append(period).Append(Delimeter);
                    row.Append(Culture, $"{b.Date:yyyyMMdd}").Append(Delimeter).Append(Culture, $"{b.Date:HHmmss}");
                    Field(b.Open);
                    Field(b.High);
                    Field(b.Low);
                    Field(b.Close);
                    Field(b.Volume);
                    for (int j = 0; j < extras; j++) Field(read(i, j));
                    writer.WriteLine(row);
                }
            }
            File.Move(temp, target, overwrite: true);
        }
        finally { File.Delete(temp); }
    }
}
