using System.ComponentModel;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;
using TSLabIndicators;

[HandlerCategory("Position")]
[DisplayName("Есть активная позиция по имени")]
[HelperName("Has active position by name", Language = "en-us")]
[HelperName("Есть активная позиция по имени", Language = "ru-ru")]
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
    [DisplayName("Имя блока открытия")]
    [HelperName("Entry block name", "en-us")]
    [HelperName("Имя блока открытия", "ru-ru")]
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

[HandlerCategory("Position")]
[DisplayName("Есть активная позиция по имени")]
[HelperName("Has active position by name", Language = "en-us")]
[HelperName("Есть активная позиция по имени", Language = "ru-ru")]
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
    [DisplayName("Имя блока открытия")]
    [HelperName("Entry block name", "en-us")]
    [HelperName("Имя блока открытия", "ru-ru")]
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
        if (source?.Positions is null || string.IsNullOrEmpty(signalName))
            return false;

        var positions = source.Positions;
        var activePosition = positions.GetLastActiveForSignal(signalName, barNum);
        if (activePosition is not null)
            return true;

        if (!source.IsRealtime || source.SimulatePositionOrdering)
            return false;

        var lastForSignal = positions.GetLastForSignal(signalName, positions.BarsCount);
        return lastForSignal?.IsActiveForBar(barNum) == true;
    }
}
