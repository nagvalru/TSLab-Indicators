using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Seller Margin", "Гарантийное обеспечение продавца из архива FinInfo")]
[HelperName("Archived Seller Margin", Language = Constants.En)]
[HelperName("Гарантийное обеспечение продавца из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderSellDeposit))]
[BlockHelperDescription(nameof(FinInfoReaderSellDeposit), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderSellDeposit), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderSellDeposit : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderSellDeposit.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderSellDeposit.DataPath")]
    [BlockHelperDescription("FinInfoReaderSellDeposit.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderSellDeposit.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Version 4 stores SellDeposit between SellCount and SellSqty.
        return FidArchive.ReadValues(source, DataPath, FidArchive.SellDepositOffset);
    }
}

internal static partial class FidArchive
{
    internal const int SellDepositOffset = 113;
}
