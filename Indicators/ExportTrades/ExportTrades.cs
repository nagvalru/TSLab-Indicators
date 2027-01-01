using System.Globalization;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Служебные элементы · TT")]
[LocalizedHandlerName("Closed Position Export", "Выгрузка закрытых позиций")]
[HelperName("Closed Position Export", Language = Constants.En)]
[HelperName("Выгрузка закрытых позиций", Language = Constants.Ru)]
[BlockDescription(nameof(ExportTrades))]
[BlockHelperDescription(nameof(ExportTrades), Constants.Ru)]
[BlockHelperDescription(nameof(ExportTrades), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ExportTrades : IValuesHandler, IOneSourceHandler, ISecurityInput0, IDoubleReturns
{
    [BlockParameterName("ExportTrades.Enabled")]
    [HelperName("Enable export", Constants.En)]
    [HelperName("Включить запись", Constants.Ru)]
    [BlockDescription("ExportTrades.Enabled")]
    [BlockHelperDescription("ExportTrades.Enabled", Constants.Ru)]
    [BlockHelperDescription("ExportTrades.Enabled", Constants.En)]
    [HandlerParameter(true, "true", Name = nameof(Enabled), NotOptimized = true)]
    public bool Enabled { get; set; } = true;

    [BlockParameterName("ExportTrades.FilePath")]
    [HelperName("File path", Constants.En)]
    [HelperName("Путь к файлу", Constants.Ru)]
    [BlockDescription("ExportTrades.FilePath")]
    [BlockHelperDescription("ExportTrades.FilePath", Constants.Ru)]
    [BlockHelperDescription("ExportTrades.FilePath", Constants.En)]
    [HandlerParameter(true, @"C:\trades.csv", Name = nameof(FilePath), NotOptimized = true)]
    public string FilePath { get; set; } = @"C:\trades.csv";

    private const string Header =
        "EntryDate;EntryPrice;EntrySignal;ExitDate;ExitPrice;ExitSignal;Direction;Shares;Profit;BarsHeld;MAE;MFE";

    public double Execute(ISecurity source, int barNum)
    {
        if (!Enabled || barNum < 0 || barNum != source.Bars.Count - 1)
            return 0;

        var positions = source.Positions;
        if (!positions.GetClosedOrActiveForBar(barNum).Any())
            return 0;

        EquityCsv.WriteWithHeader(FilePath, Header, file =>
        {
            foreach (var p in positions.GetClosedForBar(barNum))
            {
                if (p.ExitBarNum > barNum)
                    continue;
                string direction = p.IsLong ? "Long" : "Short";
                file.WriteLine(string.Create(CultureInfo.InvariantCulture,
                    $"{p.EntryBar.Date:yyyy-MM-dd HH:mm:ss};{p.EntryPrice:0.000000};{Escape(p.EntrySignalName)};" +
                    $"{p.ExitBar.Date:yyyy-MM-dd HH:mm:ss};{p.ExitPrice:0.000000};{Escape(p.ExitSignalName)};" +
                    $"{direction};{p.Shares};{p.Profit():0.000000};{p.BarsHeld};{p.MAE():0.000000};{p.MFE():0.000000}"));
            }
        });
        return 1;
    }

    private static string Escape(string? signal)
    {
        if (string.IsNullOrEmpty(signal))
            return string.Empty;
        return signal.IndexOfAny([';', '"', '\r', '\n']) < 0
            ? signal
            : "\"" + signal.Replace("\"", "\"\"") + "\"";
    }
}
