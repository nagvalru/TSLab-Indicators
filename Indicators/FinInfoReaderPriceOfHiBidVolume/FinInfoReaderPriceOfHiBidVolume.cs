using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Price of the Largest Bid Level", "Цена уровня с наибольшим объёмом заявок на покупку из архива FinInfo")]
[HelperName("Archived Price of the Largest Bid Level", Language = Constants.En)]
[HelperName("Цена уровня с наибольшим объёмом заявок на покупку из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderPriceOfHiBidVolume))]
[BlockHelperDescription(nameof(FinInfoReaderPriceOfHiBidVolume), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderPriceOfHiBidVolume), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderPriceOfHiBidVolume : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderPriceOfHiBidVolume.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderPriceOfHiBidVolume.DataPath")]
    [BlockHelperDescription("FinInfoReaderPriceOfHiBidVolume.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderPriceOfHiBidVolume.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // The writer stores the price and quantity of the largest bid level separately.
        return FidArchive.ReadValues(source, DataPath, FidArchive.PriceOfHiBidVolumeOffset);
    }
}

internal static partial class FidArchive
{
    internal const int PriceOfHiBidVolumeOffset = 153;
}
