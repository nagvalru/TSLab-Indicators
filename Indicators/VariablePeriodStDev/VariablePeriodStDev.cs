using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Variable-Period Standard Deviation", "Стандартное отклонение с переменным периодом")]
[HelperName("Variable-Period Standard Deviation", Language = Constants.En)]
[HelperName("Стандартное отклонение с переменным периодом", Language = Constants.Ru)]
[BlockDescription(nameof(VariablePeriodStDev))]
[BlockHelperDescription(nameof(VariablePeriodStDev), Constants.Ru)]
[BlockHelperDescription(nameof(VariablePeriodStDev), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Period")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class VariablePeriodStDev : IStreamHandler, ITwoSourcesHandler, IDoubleReturns, IValuesHandlerWithNumber
{
    public IList<double> Execute(IList<double> source, IList<double> period)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(period);
        if (source.Count != period.Count)
            throw new ArgumentException("Both inputs must have the same number of bars.", nameof(period));
        if (source.Count == 0) return Array.Empty<double>();
        var output = new double[source.Count];
        var history = new Group[source.Count];
        for (int i = 0; i < output.Length; i++)
            output[i] = Calculate(history, i, source[i], Length(period[i]));
        return output;
    }

    private Group[] _history = [];
    private int _count;

    public double Execute(double source, double period, int barNum)
    {
        if (barNum < 0 || barNum > _count)
            throw new ArgumentOutOfRangeException(nameof(barNum), "Supply bars in order starting at zero.");
        int n = Length(period);
        if (barNum == _history.Length)
            Array.Resize(ref _history, Math.Max(16, 2 * _history.Length));
        // A repeated bar replaces its entry. Later entries are ignored on rewind.
        double result = Calculate(_history, barNum, source, n);
        _count = barNum + 1;
        return result;
    }

    private static int Length(double value) => Math.Max(1, Convert.ToInt32(value));

    // The mean is Last + Offset. Keeping the offset separate preserves
    // small changes on a large price base. M2 is the sum of squared deviations.
    private readonly record struct Group(int Count, double Last, double Offset, double M2)
    {
        public Group Prepend(Group earlier)
        {
            int count = Count + earlier.Count;
            double delta = (earlier.Last - Last) + (earlier.Offset - Offset);
            double weight = (double)earlier.Count / count;
            return new(count, Last, Offset + delta * weight,
                M2 + earlier.M2 + delta * delta * (Count * weight));
        }
    }

    private static double Calculate(Group[] history, int i, double value, int n)
    {
        if (!double.IsFinite(value)) value = double.NaN;
        // As in the variable Bollinger bands, each one-based index j
        // stores the last j & -j observations as a single Fenwick tree node.
        int end = i + 1;
        int start = end - (end & -end);
        var single = new Group(1, value, 0, 0);
        var group = single;
        for (int j = i; j > start; j -= j & -j)
            group = group.Prepend(history[j - 1]);
        history[i] = group;

        int first = Math.Max(0, end - n);
        if (first == i) return 0;
        var window = single;
        for (int j = i; j > first;)
        {
            // At a boundary use the last price alone if the node extends
            // beyond the selected period. Never include an older missing price.
            var part = history[j - 1];
            if (part.Count > j - first) part = new Group(1, part.Last, 0, 0);
            window = window.Prepend(part);
            j -= part.Count;
        }
        // Sample deviation uses the actual number of available observations.
        return Math.Sqrt(window.M2 / (window.Count - 1));
    }
}
