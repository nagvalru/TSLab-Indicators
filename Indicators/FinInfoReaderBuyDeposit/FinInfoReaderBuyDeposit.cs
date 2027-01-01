using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Buyer Margin", "Гарантийное обеспечение покупателя из архива FinInfo")]
[HelperName("Archived Buyer Margin", Language = Constants.En)]
[HelperName("Гарантийное обеспечение покупателя из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderBuyDeposit))]
[BlockHelperDescription(nameof(FinInfoReaderBuyDeposit), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderBuyDeposit), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderBuyDeposit : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderBuyDeposit.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderBuyDeposit.DataPath")]
    [BlockHelperDescription("FinInfoReaderBuyDeposit.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderBuyDeposit.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        return FidArchive.ReadValues(source, DataPath, FidArchive.BuyDepositOffset);
    }
}

internal static partial class FidArchive
{
    // BuyDeposit follows BuyCount in a version 4 record. SellDeposit has its own field.
    internal const int BuyDepositOffset = 40;
}
