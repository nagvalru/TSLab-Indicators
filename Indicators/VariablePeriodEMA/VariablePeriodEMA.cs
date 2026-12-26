using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Variable-Period EMA", "EMA с переменным периодом")]
[HelperName("Variable-Period EMA", Language = Constants.En)]
[HelperName("EMA с переменным периодом", Language = Constants.Ru)]
[BlockDescription(nameof(VariablePeriodEMA))]
[BlockHelperDescription(nameof(VariablePeriodEMA), Constants.Ru)]
[BlockHelperDescription(nameof(VariablePeriodEMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Period")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class VariablePeriodEMA : IStreamHandler, ITwoSourcesHandler, IDoubleReturns, IValuesHandlerWithNumber
{
    public IList<double> Execute(IList<double> source, IList<double> period)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(period);
        if (source.Count != period.Count)
            throw new ArgumentException("Both inputs must have the same number of bars.", nameof(period));
        if (source.Count == 0) return Array.Empty<double>();
        var output = new double[source.Count];
        var states = new Dictionary<int, State>();
        for (int i = 0; i < output.Length; i++)
            output[i] = Calculate(states, source, i, Length(period[i]));
        return output;
    }

    private readonly List<double> _history = new();
    private readonly Dictionary<int, State> _states = new();

    public double Execute(double source, double period, int barNum)
    {
        if (barNum < 0 || barNum > _history.Count)
            throw new ArgumentOutOfRangeException(nameof(barNum), "Supply bars in order starting at zero.");
        int n = Length(period);
        if (barNum < _history.Count)
        {
            // A repeated current bar has not entered any cached prefix.
            // Replaying older bars invalidates all later prefixes.
            if (barNum < _history.Count - 1 || barNum == 0) _states.Clear();
            _history.RemoveRange(barNum, _history.Count - barNum);
        }
        _history.Add(source);
        return Calculate(_states, _history, barNum, n);
    }

    private static int Length(double value) => Math.Max(1, Convert.ToInt32(value));

    private readonly record struct State(int Index, double Value);

    private static double Calculate(Dictionary<int, State> states, IList<double> source, int i, int n)
    {
        if (i == 0 || n == 1) return source[i];
        // Each period has its own EMA starting at bar zero. Advance through
        // skipped bars even when another period was selected on those bars.
        double alpha = 2.0 / (n + 1.0);
        if (!states.TryGetValue(n, out var state)) state = new(0, source[0]);
        double value = state.Value;
        for (int j = state.Index + 1; j < i; j++)
            value += alpha * (source[j] - value);
        states[n] = new(i - 1, value);
        return value + alpha * (source[i] - value);
    }
}
