using System.Globalization;
using System.Text;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Служебные элементы · TT")]
[LocalizedHandlerName("Hourly Profit Export", "Выгрузка дохода по часам")]
[HelperName("Hourly Profit Export", Language = Constants.En)]
[HelperName("Выгрузка дохода по часам", Language = Constants.Ru)]
[BlockDescription(nameof(ExportEquity))]
[BlockHelperDescription(nameof(ExportEquity), Constants.Ru)]
[BlockHelperDescription(nameof(ExportEquity), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ExportEquity : IValuesHandler, IOneSourceHandler, ISecurityInput0, IDoubleReturns
{
    [BlockParameterName("ExportEquity.Enabled")]
    [HelperName("Enable export", Constants.En)]
    [HelperName("Включить запись", Constants.Ru)]
    [BlockDescription("ExportEquity.Enabled")]
    [BlockHelperDescription("ExportEquity.Enabled", Constants.Ru)]
    [BlockHelperDescription("ExportEquity.Enabled", Constants.En)]
    [HandlerParameter(true, "true", Name = nameof(Enabled), NotOptimized = true)]
    public bool Enabled { get; set; } = true;

    [BlockParameterName("ExportEquity.FilePath")]
    [HelperName("File path", Constants.En)]
    [HelperName("Путь к файлу", Constants.Ru)]
    [BlockDescription("ExportEquity.FilePath")]
    [BlockHelperDescription("ExportEquity.FilePath", Constants.Ru)]
    [BlockHelperDescription("ExportEquity.FilePath", Constants.En)]
    [HandlerParameter(true, @"C:\equity.csv", Name = nameof(FilePath), NotOptimized = true)]
    public string FilePath { get; set; } = @"C:\equity.csv";

    public double Execute(ISecurity source, int barNum)
    {
        if (!Enabled || barNum < 0 || barNum != source.Bars.Count - 1)
            return 0;

        var positions = source.Positions.GetClosedOrActiveForBar(barNum).OrderBy(p => p.EntryBarNum).ToArray();
        if (positions.Length == 0)
            return 0;

        EquityCsv.Write(FilePath, source.Symbol, file => WriteSeries(file, source, positions));
        return 1;
    }

    private static void WriteSeries(TextWriter file, ISecurity source, IPosition[] positions)
    {
        var bars = source.Bars;
        EquityCsv.Row(file, bars[0].Date, bars[0].Open, 0);
        var active = new List<IPosition>();
        int next = 0;
        double closed = 0;
        for (int i = 1; i < bars.Count; ++i)
        {
            int bar = i - 1;
            if (bars[i].Date.Ticks / TimeSpan.TicksPerHour == bars[bar].Date.Ticks / TimeSpan.TicksPerHour)
                continue;

            // The timestamp belongs to the new hour. The price and all positions belong to the previous bar.
            while (next < positions.Length && positions[next].EntryBarNum <= bar)
                active.Add(positions[next++]);
            double open = 0;
            int keep = 0;
            for (int j = 0; j < active.Count; ++j)
            {
                var position = active[j];
                if (position.IsActiveForBar(bar))
                {
                    open += position.CurrentProfit(bar);
                    active[keep++] = position;
                }
                else
                    closed += position.Profit();
            }
            active.RemoveRange(keep, active.Count - keep);
            EquityCsv.Row(file, bars[i].Date, bars[bar].Close, Math.Round(closed + open, source.Decimals));
        }
    }
}

internal static class EquityCsv
{
    internal static void Write(string filePath, string symbol, Action<TextWriter> writeSeries)
    {
        WriteWithHeader(filePath, ";" + Escape(symbol) + ";Equity", writeSeries);
    }

    internal static void WriteWithHeader(string filePath, string header, Action<TextWriter> writeSeries)
    {
        string path = Environment.ExpandEnvironmentVariables(filePath);
        if (!Path.IsPathFullyQualified(path))
            throw new ArgumentException("Specify a full file path.", nameof(filePath));
        path = Path.GetFullPath(path);
        string directory = Path.GetDirectoryName(path)!;
        Directory.CreateDirectory(directory);
        bool replace = File.Exists(path);
        if (replace)
        {
            using var reader = File.OpenText(path);
            if (reader.ReadLine() != header)
                throw new IOException($"Unexpected CSV header in {path}.");
        }

        // Publish a complete snapshot only. A failed calculation must leave the previous export intact.
        string temporary = Path.Combine(directory, Path.GetRandomFileName());
        var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        try
        {
            using (var file = new StreamWriter(stream, new UTF8Encoding(false)))
            {
                file.WriteLine(header);
                writeSeries(file);
            }
            File.Move(temporary, path, replace);
        }
        finally
        {
            stream.Dispose();
            if (File.Exists(temporary))
                File.Delete(temporary);
        }
    }

    private static string Escape(string symbol)
    {
        if (symbol.IndexOfAny(['\r', '\n']) >= 0)
            throw new ArgumentException("Invalid instrument symbol.", nameof(symbol));
        return symbol.IndexOfAny([';', '"']) < 0 ? symbol : "\"" + symbol.Replace("\"", "\"\"") + "\"";
    }

    internal static void Row(TextWriter file, DateTime date, double price, double profit)
    {
        file.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{date:yyyy-MM-dd HH:mm:ss};{price:0.000000};{profit:0.000000}"));
    }
}
