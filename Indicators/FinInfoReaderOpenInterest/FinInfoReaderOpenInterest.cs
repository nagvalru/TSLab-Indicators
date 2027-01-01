using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Archived Open Interest", "Открытый интерес из архива FinInfo")]
[HelperName("Archived Open Interest", Language = Constants.En)]
[HelperName("Открытый интерес из архива FinInfo", Language = Constants.Ru)]
[BlockDescription(nameof(FinInfoReaderOpenInterest))]
[BlockHelperDescription(nameof(FinInfoReaderOpenInterest), Constants.Ru)]
[BlockHelperDescription(nameof(FinInfoReaderOpenInterest), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FinInfoReaderOpenInterest : IBar2DoubleHandler
{
    [BlockParameterName("FinInfoReaderOpenInterest.DataPath")]
    [HelperName("Folder", Constants.En)]
    [HelperName("Папка", Constants.Ru)]
    [BlockDescription("FinInfoReaderOpenInterest.DataPath")]
    [BlockHelperDescription("FinInfoReaderOpenInterest.DataPath", Constants.Ru)]
    [BlockHelperDescription("FinInfoReaderOpenInterest.DataPath", Constants.En)]
    [HandlerParameter(true, @"C:\Data", Name = nameof(DataPath), NotOptimized = true)]
    public string DataPath { get; set; } = @"C:\Data";

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        // Use the provider's open interest from each recorded update, independent of the loaded bars.
        return FidArchive.ReadValues(source, DataPath, FidArchive.OpenInterestOffset);
    }
}

internal static partial class FidArchive
{
    internal const int OpenInterestOffset = 85;
}
