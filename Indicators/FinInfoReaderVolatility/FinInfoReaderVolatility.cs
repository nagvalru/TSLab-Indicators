using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Volatility", "Волатильность из архива FinInfo")]
[HelperName("Archived Volatility", Language = Constants.En)]
[HelperName("Волатильность из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderVolatility))]
[BlockHelperDescription(nameof(FinInfoReaderVolatility), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderVolatility), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderVolatility : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderVolatility.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderVolatility.DataPath")]
    [BlockHelperDescription("FinInfoReaderVolatility.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderVolatility.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // FinInfo.Volatility is a fraction. Preserve it without scaling to percentage points.
        return FidArchive.ReadValues(source, DataPath, FidArchive.VolatilityOffset);
    }
}

internal static partial class FidArchive
{
    internal const int VolatilityOffset = 137;
}
