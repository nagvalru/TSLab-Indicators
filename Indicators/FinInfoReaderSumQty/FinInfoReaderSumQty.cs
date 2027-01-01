using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Trade Volume", "Объём сделок из архива FinInfo")]
[HelperName("Archived Trade Volume", Language = Constants.En)]
[HelperName("Объём сделок из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderSumQty))]
[BlockHelperDescription(nameof(FinInfoReaderSumQty), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderSumQty), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderSumQty : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderSumQty.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderSumQty.DataPath")]
    [BlockHelperDescription("FinInfoReaderSumQty.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderSumQty.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Version 4 stores volume in instrument units in SumQty and monetary turnover in SumVolume.
        return FidArchive.ReadValues(source, DataPath, FidArchive.SumQtyOffset);
    }
}

internal static partial class FidArchive
{
    internal const int SumQtyOffset = 125;
}
