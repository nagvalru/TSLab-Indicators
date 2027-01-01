using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Служебные элементы · TT")]
[LocalizedHandlerName("Save Script Result", "Записать результат скрипта")]
[HelperName("Save Script Result", Language = Constants.En)]
[HelperName("Записать результат скрипта", Language = Constants.Ru)]
[BlockDescription(nameof(SaveToScriptResult))]
[BlockHelperDescription(nameof(SaveToScriptResult), Constants.Ru)]
[BlockHelperDescription(nameof(SaveToScriptResult), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Value")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class SaveToScriptResult : IOneSourceHandler, IDoubleInputs, IStreamHandler, IValuesHandlerWithNumber,
    IDoubleReturns, IContextUses, INeedVariableVisual
{
    public IContext Context { private get; set; } = null!;

    public string VariableVisual { get; set; } = nameof(SaveToScriptResult);

    public IList<double> Execute(IList<double> source)
    {
        if (source.Count > 0)
            Context.ScriptResults[VariableVisual] = source[^1];
        return source;
    }

    public double Execute(double value, int barNum)
    {
        Context.ScriptResults[VariableVisual] = value;
        return value;
    }
}
