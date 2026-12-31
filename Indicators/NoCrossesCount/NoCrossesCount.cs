using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Торговая математика · TT")]
[LocalizedHandlerName("Bars Without a Cross", "Бары без пересечения")]
[HelperName("Bars Without a Cross", Language = Constants.En)]
[HelperName("Бары без пересечения", Language = Constants.Ru)]
[BlockDescription(nameof(NoCrossesCount))]
[BlockHelperDescription(nameof(NoCrossesCount), Constants.Ru)]
[BlockHelperDescription(nameof(NoCrossesCount), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.DOUBLE, false, "X")]
[Input(1, TemplateTypes.DOUBLE, false, "Y")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class NoCrossesCount : IStreamHandler, ITwoSourcesHandler, IDoubleReturns, IDoubleInputs
{
    public IList<double> Execute(IList<double> x, IList<double> y)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        if (x.Count != y.Count)
            throw new ArgumentException("Both input series must have the same number of bars.", nameof(y));

        var result = new double[x.Count];
        bool hasPrevious = false;
        int previous = 0, count = 0;
        for (int i = 0; i < result.Length; ++i)
        {
            double first = x[i], second = y[i];
            if (!double.IsFinite(first) || !double.IsFinite(second))
            {
                // A gap breaks continuity. Restart at zero on the next valid bar.
                hasPrevious = false;
                count = 0;
                continue;
            }

            // Compare directly, without rounding. Like CrossOver and CrossUnder,
            // count a cross when the series leave equality, not when they meet.
            int side = first > second ? 1 : first < second ? -1 : 0;
            bool crossed = side != 0 && side != previous;
            count = !hasPrevious || crossed ? 0 : count + 1;
            result[i] = count;
            previous = side;
            hasPrevious = true;
        }
        return result;
    }
}
