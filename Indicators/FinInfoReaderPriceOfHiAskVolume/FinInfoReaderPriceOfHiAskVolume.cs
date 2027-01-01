using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Price of the Largest Ask Level", "Цена уровня с наибольшим объёмом заявок на продажу из архива FinInfo")]
[HelperName("Archived Price of the Largest Ask Level", Language = Constants.En)]
[HelperName("Цена уровня с наибольшим объёмом заявок на продажу из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderPriceOfHiAskVolume))]
[BlockHelperDescription(nameof(FinInfoReaderPriceOfHiAskVolume), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderPriceOfHiAskVolume), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderPriceOfHiAskVolume : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderPriceOfHiAskVolume.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderPriceOfHiAskVolume.DataPath")]
    [BlockHelperDescription("FinInfoReaderPriceOfHiAskVolume.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderPriceOfHiAskVolume.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // The writer stores the price and quantity of the largest ask level separately.
        return FidArchive.ReadValues(source, DataPath, FidArchive.PriceOfHiAskVolumeOffset);
    }
}

internal static partial class FidArchive
{
    internal const int PriceOfHiAskVolumeOffset = 149;
}
