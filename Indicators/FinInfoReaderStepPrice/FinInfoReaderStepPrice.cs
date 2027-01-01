using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Tick Value", "Стоимость шага цены из архива FinInfo")]
[HelperName("Archived Tick Value", Language = Constants.En)]
[HelperName("Стоимость шага цены из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderStepPrice))]
[BlockHelperDescription(nameof(FinInfoReaderStepPrice), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderStepPrice), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderStepPrice : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderStepPrice.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderStepPrice.DataPath")]
    [BlockHelperDescription("FinInfoReaderStepPrice.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderStepPrice.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Version 4 stores the provider's tick value between SellSqty and SumQty.
        return FidArchive.ReadValues(source, DataPath, FidArchive.StepPriceOffset);
    }
}

internal static partial class FidArchive
{
    internal const int StepPriceOffset = 121;
}
