using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Last Trade Time", "Время последней сделки из архива FinInfo")]
[HelperName("Archived Last Trade Time", Language = Constants.En)]
[HelperName("Время последней сделки из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderLastTradeUpdate))]
[BlockHelperDescription(nameof(FinInfoReaderLastTradeUpdate), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderLastTradeUpdate), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderLastTradeUpdate : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderLastTradeUpdate.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderLastTradeUpdate.DataPath")]
    [BlockHelperDescription("FinInfoReaderLastTradeUpdate.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderLastTradeUpdate.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return FidArchive.ReadLastTradeTime(source, DataPath);
    }
}

internal static partial class FidArchive
{
    internal static double[] ReadLastTradeTime(ISecurity source, string folder) =>
        ReadSeries<double>(source, folder, TradeTimeSeconds, includeTradeTime: true);

    private static double TradeTimeSeconds(ReadOnlySpan<byte> record)
    {
        var utc = DateTime.FromBinary(ReadStamp(record[TradeTimeOffset..]));
        var local = TimeZoneInfo.ConvertTimeFromUtc(utc, Exchange);
        if (local.Year < 2000) return 0;

        // Converting the full tick count to double first can shift the result by one ULP.
        long seconds = Math.DivRem(local.Ticks, TimeSpan.TicksPerSecond, out long fraction);
        return seconds + fraction / (double)TimeSpan.TicksPerSecond;
    }
}
