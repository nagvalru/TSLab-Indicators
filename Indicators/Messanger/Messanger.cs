using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Служебные элементы · TT")]
[LocalizedHandlerName("Last Closed Bar Message", "Сообщение на последнем закрытом баре")]
[HelperName("Last Closed Bar Message", Language = Constants.En)]
[HelperName("Сообщение на последнем закрытом баре", Language = Constants.Ru)]
[BlockDescription(nameof(Messanger))]
[BlockHelperDescription(nameof(Messanger), Constants.Ru)]
[BlockHelperDescription(nameof(Messanger), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.BOOL, false, "Signal")]
[OutputsCount(1)]
[OutputType(TemplateTypes.BOOL)]
public sealed class Messanger : IOneSourceHandler, IBooleanInputs, IValuesHandlerWithNumber,
    IBooleanReturns, IContextUses
{
    public IContext Context { private get; set; } = null!;

    [BlockParameterName("Messanger.Message")]
    [HelperName("Message text", Constants.En)]
    [HelperName("Текст сообщения", Constants.Ru)]
    [BlockDescription("Messanger.Message")]
    [BlockHelperDescription("Messanger.Message", Constants.Ru)]
    [BlockHelperDescription("Messanger.Message", Constants.En)]
    [HandlerParameter(true, "message", Name = nameof(Message), NotOptimized = true)]
    public string Message { get; set; } = "message";

    public bool Execute(bool signal, int barNum)
    {
        if (signal && barNum >= 0)
        {
            int lastClosed = Context.BarsCount - (Context.IsLastBarClosed ? 1 : 2);
            if (barNum == lastClosed)
                Context.Log(Message, MessageType.Info);
        }
        return signal;
    }
}
