using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Unchanged Values", "Значение без изменений")]
[HelperName("Unchanged Values", Language = Constants.En)]
[HelperName("Значение без изменений", Language = Constants.Ru)]
[BlockDescription(nameof(NBarsEqual))]
[BlockHelperDescription(nameof(NBarsEqual), Constants.Ru)]
[BlockHelperDescription(nameof(NBarsEqual), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.BOOL)]
public sealed class NBarsEqual : IStreamHandler, IOneSourceHandler, IDoubleInputs, IBooleanReturns
{
    [HelperName("Matches", Constants.En)]
    [HelperName("Число совпадений", Constants.Ru)]
    [BlockDescription(nameof(NBarsEqual) + "." + nameof(NBars))]
    [BlockHelperDescription(nameof(NBarsEqual) + "." + nameof(NBars), Constants.Ru)]
    [BlockHelperDescription(nameof(NBarsEqual) + "." + nameof(NBars), Constants.En)]
    [HandlerParameter(true, "3", Min = "3", Max = "10", Step = "1", EditorMin = "3", EditorMax = "10")]
    public int NBars { get; set; } = 3;

    [HelperName("Shift", Constants.En)]
    [HelperName("Сдвиг", Constants.Ru)]
    [BlockDescription(nameof(NBarsEqual) + "." + nameof(Shift))]
    [BlockHelperDescription(nameof(NBarsEqual) + "." + nameof(Shift), Constants.Ru)]
    [BlockHelperDescription(nameof(NBarsEqual) + "." + nameof(Shift), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "3", Step = "1", EditorMin = "0", EditorMax = "3")]
    public int Shift { get; set; }

    public IList<bool> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int required = NBars;
        int shift = Shift;
        if (required is < 3 or > 10)
            throw new ArgumentOutOfRangeException(nameof(NBars));
        if (shift is < 0 or > 3)
            throw new ArgumentOutOfRangeException(nameof(Shift));

        var result = new bool[source.Count];
        int matches = 0;
        // N consecutive matches require N + 1 equal values. Shift delays only the output.
        for (int i = shift + 1; i < result.Length; ++i)
        {
            int end = i - shift;
            double current = source[end];
            matches = double.IsFinite(current) && current == source[end - 1]
                ? matches + 1
                : 0;
            result[i] = matches >= required;
        }
        return result;
    }
}
