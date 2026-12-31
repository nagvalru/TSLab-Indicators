using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Consecutive Declines", "Снижения подряд")]
[HelperName("Consecutive Declines", Language = Constants.En)]
[HelperName("Снижения подряд", Language = Constants.Ru)]
[BlockDescription(nameof(NBarsDown))]
[BlockHelperDescription(nameof(NBarsDown), Constants.Ru)]
[BlockHelperDescription(nameof(NBarsDown), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.BOOL)]
public sealed class NBarsDown : IStreamHandler, IOneSourceHandler, IDoubleInputs, IBooleanReturns
{
    [HelperName("Declines", Constants.En)]
    [HelperName("Число снижений", Constants.Ru)]
    [BlockDescription(nameof(NBarsDown) + "." + nameof(NBars))]
    [BlockHelperDescription(nameof(NBarsDown) + "." + nameof(NBars), Constants.Ru)]
    [BlockHelperDescription(nameof(NBarsDown) + "." + nameof(NBars), Constants.En)]
    [HandlerParameter(true, "3", Min = "3", Max = "10", Step = "1", EditorMin = "3", EditorMax = "10")]
    public int NBars { get; set; } = 3;

    public IList<bool> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int required = NBars;
        if (required is < 3 or > 10)
            throw new ArgumentOutOfRangeException(nameof(NBars));

        var result = new bool[source.Count];
        int declines = 0;
        // Count every adjacent pair from the start. N declines need N + 1 values.
        for (int i = 1; i < result.Length; ++i)
        {
            double previous = source[i - 1], current = source[i];
            declines = double.IsFinite(previous) && double.IsFinite(current) && current < previous
                ? declines + 1
                : 0;
            result[i] = declines >= required;
        }
        return result;
    }
}
