using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Consecutive Increases", "Рост подряд")]
[HelperName("Consecutive Increases", Language = Constants.En)]
[HelperName("Рост подряд", Language = Constants.Ru)]
[BlockDescription(nameof(NBarsUp))]
[BlockHelperDescription(nameof(NBarsUp), Constants.Ru)]
[BlockHelperDescription(nameof(NBarsUp), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.BOOL)]
public sealed class NBarsUp : IStreamHandler, IOneSourceHandler, IDoubleInputs, IBooleanReturns
{
    [HelperName("Increases", Constants.En)]
    [HelperName("Число повышений", Constants.Ru)]
    [BlockDescription(nameof(NBarsUp) + "." + nameof(NBars))]
    [BlockHelperDescription(nameof(NBarsUp) + "." + nameof(NBars), Constants.Ru)]
    [BlockHelperDescription(nameof(NBarsUp) + "." + nameof(NBars), Constants.En)]
    [HandlerParameter(true, "3", Min = "3", Max = "10", Step = "1", EditorMin = "3", EditorMax = "10")]
    public int NBars { get; set; } = 3;

    public IList<bool> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int required = NBars;
        if (required is < 3 or > 10)
            throw new ArgumentOutOfRangeException(nameof(NBars));

        var result = new bool[source.Count];
        int increases = 0;
        // Count every adjacent pair from the start. N increases need N + 1 values.
        for (int i = 1; i < result.Length; ++i)
        {
            double previous = source[i - 1], current = source[i];
            increases = double.IsFinite(previous) && double.IsFinite(current) && current > previous
                ? increases + 1
                : 0;
            result[i] = increases >= required;
        }
        return result;
    }
}
