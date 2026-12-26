using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Variable-Period Sum", "Сумма с переменным периодом")]
[HelperName("Variable-Period Sum", Language = Constants.En)]
[HelperName("Сумма с переменным периодом", Language = Constants.Ru)]
[BlockDescription(nameof(VariablePeriodSum))]
[BlockHelperDescription(nameof(VariablePeriodSum), Constants.Ru)]
[BlockHelperDescription(nameof(VariablePeriodSum), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Period")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class VariablePeriodSum : IStreamHandler, ITwoSourcesHandler, IDoubleReturns, IValuesHandlerWithNumber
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

    // Each one-based Fenwick node covers the last j & -j bars ending at j.
    // Keep its final value separately to split a node at the left edge of a window.
    private readonly record struct Group(double Last, double Sum, double Correction)
    {
        public Group Add(double term)
        {
            // Neumaier summation retains small terms even if large terms cancel.
            double next = Sum + term;
            double error = Math.Abs(Sum) >= Math.Abs(term)
                ? (Sum - next) + term
                : (term - next) + Sum;
            return new(Last, next, Correction + error);
        }

        public Group Add(Group part) => Add(part.Sum).Add(part.Correction);
    }

    private static double Calculate(Group[] history, int i, double value, int n)
    {
        int end = i + 1;
        int start = end - (end & -end);
        var single = new Group(value, value, 0);
        var node = single;
        for (int j = i; j > start; j -= j & -j)
            node = node.Add(history[j - 1]);
        history[i] = node;

        // Select disjoint groups inside the window. Subtracting two cumulative
        // sums here could lose the entire window after a large value expires.
        int first = Math.Max(0, end - n);
        var window = single;
        for (int j = i; j > first;)
        {
            int size = j & -j;
            var part = history[j - 1];
            if (size <= j - first)
            {
                window = window.Add(part);
                j -= size;
            }
            else
            {
                window = window.Add(part.Last);
                j--;
            }
        }
        return window.Sum + window.Correction;
    }
}
