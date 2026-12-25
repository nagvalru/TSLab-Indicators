using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;
using TSLabIndicators;

[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Has active position by name", "Есть активная позиция по имени")]
[HelperName("Has active position by name", Language = Constants.En)]
[HelperName("Есть активная позиция по имени", Language = Constants.Ru)]
[BlockDescription(nameof(HasActivePositionByName))]
[BlockHelperDescription(nameof(HasActivePositionByName), Constants.Ru)]
[BlockHelperDescription(nameof(HasActivePositionByName), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.BOOL)]
public sealed class HasActivePositionByName : IBar2BoolHandler
{
    [BlockParameterName(nameof(HasActivePositionByName) + "." + nameof(EntryBlockName))]
    [HelperName("Entry block name", Constants.En)]
    [HelperName("Имя блока открытия", Constants.Ru)]
    [BlockDescription(nameof(HasActivePositionByName) + "." + nameof(EntryBlockName))]
    [BlockHelperDescription(nameof(HasActivePositionByName) + "." + nameof(EntryBlockName), Constants.Ru)]
    [BlockHelperDescription(nameof(HasActivePositionByName) + "." + nameof(EntryBlockName), Constants.En)]
    [HandlerParameter(true, "openLong", Name = "EntryBlockName", NotOptimized = true)]
    public string EntryBlockName { get; set; } = "openLong";

    public bool Execute(ISecurity source, int barNum)
    {
        return ActivePositionByNameCore.Execute(source, barNum, EntryBlockName);
    }
}

// Keep the serialized Cyrillic type for existing scripts. Offer one block in the toolbox.
[HandlerInvisible]
[HandlerCategory("Позиция · TT")]
[LocalizedHandlerName("Has active position by name", "Есть активная позиция по имени")]
[HelperName("Has active position by name", Language = Constants.En)]
[HelperName("Есть активная позиция по имени", Language = Constants.Ru)]
[BlockDescription(nameof(ЕстьАктивнаяПозицияПоИмени))]
[BlockHelperDescription(nameof(ЕстьАктивнаяПозицияПоИмени), Constants.Ru)]
[BlockHelperDescription(nameof(ЕстьАктивнаяПозицияПоИмени), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, Name = "SECURITYSource")]
[OutputsCount(1)]
[OutputType(TemplateTypes.BOOL)]
public sealed class ЕстьАктивнаяПозицияПоИмени : IBar2BoolHandler
{
    [BlockParameterName(nameof(ЕстьАктивнаяПозицияПоИмени) + "." + nameof(EntryBlockName))]
    [HelperName("Entry block name", Constants.En)]
    [HelperName("Имя блока открытия", Constants.Ru)]
    [BlockDescription(nameof(ЕстьАктивнаяПозицияПоИмени) + "." + nameof(EntryBlockName))]
    [BlockHelperDescription(nameof(ЕстьАктивнаяПозицияПоИмени) + "." + nameof(EntryBlockName), Constants.Ru)]
    [BlockHelperDescription(nameof(ЕстьАктивнаяПозицияПоИмени) + "." + nameof(EntryBlockName), Constants.En)]
    [HandlerParameter(true, "openLong", Name = "EntryBlockName", NotOptimized = true)]
    public string EntryBlockName { get; set; } = "openLong";

    public bool Execute(ISecurity source, int barNum)
    {
        return ActivePositionByNameCore.Execute(source, barNum, EntryBlockName);
    }
}

internal static class ActivePositionByNameCore
{
    public static bool Execute(ISecurity source, int barNum, string entryBlockName)
    {
        var signalName = entryBlockName?.Trim();
        if (barNum < 0 || string.IsNullOrEmpty(signalName) || source?.Positions is not { } positions)
            return false;

        // Query the signal on this bar, not the most recent position for the whole chart.
        var activePosition = positions.GetLastActiveForSignal(signalName, barNum);
        if (activePosition is not null)
            return true;

        if (!source.IsRealtime || source.SimulatePositionOrdering)
            return false;

        // Preserve the live non-simulated fallback and check activity at the requested bar.
        var lastForSignal = positions.GetLastForSignal(signalName, positions.BarsCount);
        return lastForSignal?.IsActiveForBar(barNum) == true;
    }
}
