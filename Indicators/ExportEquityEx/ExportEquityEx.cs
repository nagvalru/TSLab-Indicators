using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

public enum EquityExportPeriod { None, Hour, Day }

[HandlerCategory("Служебные элементы · TT")]
[LocalizedHandlerName("Profit Export with Point Value", "Выгрузка дохода с учётом цены пункта")]
[HelperName("Profit Export with Point Value", Language = Constants.En)]
[HelperName("Выгрузка дохода с учётом цены пункта", Language = Constants.Ru)]
[BlockDescription(nameof(ExportEquityEx))]
[BlockHelperDescription(nameof(ExportEquityEx), Constants.Ru)]
[BlockHelperDescription(nameof(ExportEquityEx), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[Input(1, TemplateTypes.DOUBLE, false, "Point value")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ExportEquityEx : IValuesHandlerWithNumber, IValuesHandler, ITwoSourcesHandler,
    ISecurityInput0, IDoubleInput1, IDoubleReturns
{
    private readonly List<double> pointValues = [];

    [BlockParameterName("ExportEquityEx.Compression")]
    [HelperName("Compression", Constants.En)]
    [HelperName("Сжатие", Constants.Ru)]
    [BlockDescription("ExportEquityEx.Compression")]
    [BlockHelperDescription("ExportEquityEx.Compression", Constants.Ru)]
    [BlockHelperDescription("ExportEquityEx.Compression", Constants.En)]
    [HandlerParameter(true, "Day", Name = nameof(Compression), NotOptimized = true)]
    public EquityExportPeriod Compression { get; set; } = EquityExportPeriod.Day;

    [BlockParameterName("ExportEquityEx.Enabled")]
    [HelperName("Enable export", Constants.En)]
    [HelperName("Включить запись", Constants.Ru)]
    [BlockDescription("ExportEquityEx.Enabled")]
    [BlockHelperDescription("ExportEquityEx.Enabled", Constants.Ru)]
    [BlockHelperDescription("ExportEquityEx.Enabled", Constants.En)]
    [HandlerParameter(true, "true", Name = nameof(Enabled), NotOptimized = true)]
    public bool Enabled { get; set; } = true;

    [BlockParameterName("ExportEquityEx.FilePath")]
    [HelperName("File path", Constants.En)]
    [HelperName("Путь к файлу", Constants.Ru)]
    [BlockDescription("ExportEquityEx.FilePath")]
    [BlockHelperDescription("ExportEquityEx.FilePath", Constants.Ru)]
    [BlockHelperDescription("ExportEquityEx.FilePath", Constants.En)]
    [HandlerParameter(true, @"C:\equity.csv", Name = nameof(FilePath), NotOptimized = true)]
    public string FilePath { get; set; } = @"C:\equity.csv";

    public double Execute(ISecurity source, double pointPrice, int barNum)
    {
        if (!Enabled || barNum < 0 || barNum >= source.Bars.Count)
            return 0;

        // A recalculation may replace a suffix or extend the same handler instance.
        if (barNum < pointValues.Count)
            pointValues.RemoveRange(barNum, pointValues.Count - barNum);
        if (pointValues.Count != barNum)
            throw new InvalidOperationException("The point value series must start at the first bar.");
        if (!double.IsFinite(pointPrice) || pointPrice <= 0)
            throw new ArgumentOutOfRangeException(nameof(pointPrice), "Point values must be finite and positive.");
        pointValues.Add(pointPrice);
        if (barNum != source.Bars.Count - 1)
            return 0;

        var positions = source.Positions.GetClosedOrActiveForBar(barNum).ToArray();
        if (positions.Length == 0)
            return 0;
        EquityCsv.Write(FilePath, source.Symbol, file => WriteSeries(file, source, positions));
        return 1;
    }

    private DateTime Timestamp(DateTime date) => Compression switch
    {
        EquityExportPeriod.Day => date.Date,
        EquityExportPeriod.Hour => date.Date.AddHours(date.Hour),
        EquityExportPeriod.None => date,
        _ => throw new ArgumentOutOfRangeException(nameof(Compression))
    };

    private void WriteSeries(TextWriter file, ISecurity source, IPosition[] positions)
    {
        var bars = source.Bars;
        int count = bars.Count;
        var cash = new double[count];
        var units = new double[count];

        // Convert every fill at its own bar's point value. Positive quantities are purchases.
        void Fill(int bar, double lots, double price, double commission)
        {
            double quantity = lots * source.LotSize;
            cash[bar] -= (quantity * price + commission) * pointValues[bar];
            units[bar] += quantity;
        }

        foreach (var position in positions)
        {
            if (position.EntryBarNum < 0 || position.EntryBarNum >= count)
                continue;
            int side = position.IsShort ? -1 : 1;
            double size = side * Math.Abs(position.SharesOrigin);
            Fill(position.EntryBarNum, size, position.EntryPrice, position.EntryCommission);
            foreach (var change in position.ChangeInfos)
            {
                bool increase = change.EntryBarNum >= 0;
                int bar = increase ? change.EntryBarNum : change.ExitBarNum;
                if (bar < position.EntryBarNum || bar >= count)
                    continue;
                double delta = (increase ? side : -side) * Math.Abs(change.SharesChange);
                Fill(bar, delta, increase ? change.EntryPrice : change.ExitPrice,
                    increase ? change.EntryCommission : change.ExitCommission);
                size += delta;
            }
            if (!position.IsActive && position.ExitBarNum >= position.EntryBarNum && position.ExitBarNum < count)
                Fill(position.ExitBarNum, -size, position.ExitPrice, position.ExitCommission);
        }

        var previous = Timestamp(bars[0].Date);
        EquityCsv.Row(file, previous, bars[0].Open, 0);
        double balance = 0, held = 0;
        for (int i = 1; i < count; ++i)
        {
            int bar = i - 1;
            balance += cash[bar];
            held += units[bar];
            var stamp = Timestamp(bars[i].Date);
            if (Compression != EquityExportPeriod.None && stamp == previous)
                continue;
            previous = stamp;
            // Do not look up a future exit when marking the quantity still held.
            double close = bars[bar].Close;
            double profit = balance + held * close * pointValues[bar];
            if (!double.IsFinite(profit))
                throw new ArithmeticException("The calculated profit is not finite.");
            EquityCsv.Row(file, stamp, close, profit == 0 ? 0 : profit);
        }
    }
}
