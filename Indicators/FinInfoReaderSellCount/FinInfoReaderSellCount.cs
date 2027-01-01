using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Служебные элементы · TT")]
[LocalizedHandlerName("Archived Sell Order Count", "Число заявок на продажу из архива FinInfo")]
[HelperName("Archived Sell Order Count", Language = Constants.En)]
[HelperName("Число заявок на продажу из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderSellCount))]
[BlockHelperDescription(nameof(FinInfoReaderSellCount), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderSellCount), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderSellCount : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderSellCount.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderSellCount.DataPath")]
    [BlockHelperDescription("FinInfoReaderSellCount.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderSellCount.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return FidArchive.ReadCounts(source, DataPath, FidArchive.SellCountOffset);
    }
}
