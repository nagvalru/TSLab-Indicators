using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Trading Status", "Статус торгов из архива FinInfo")]
[HelperName("Archived Trading Status", Language = Constants.En)]
[HelperName("Статус торгов из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderIsTradingEnabled))]
[BlockHelperDescription(nameof(FinInfoReaderIsTradingEnabled), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderIsTradingEnabled), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.BOOL)]
public sealed class FinInfoReaderIsTradingEnabled : IBar2BoolsHandler
{
    [BlockParameterName("FinInfoReaderIsTradingEnabled.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderIsTradingEnabled.DataPath")]
    [BlockHelperDescription("FinInfoReaderIsTradingEnabled.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderIsTradingEnabled.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<bool> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return FidArchive.ReadTradingStatus(source, DataPath);
    }
}

internal static partial class FidArchive
{
    // The v4 trading flag is a single byte between HighBid and LastPrice.
    internal static bool[] ReadTradingStatus(ISecurity source, string folder) =>
        ReadSeries<bool>(source, folder, static record => record[FlagOffset] == 1);
}
