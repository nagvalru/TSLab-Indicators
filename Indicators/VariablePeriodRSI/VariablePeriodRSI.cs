using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Variable-Period RSI", "RSI с переменным периодом")]
[HelperName("Variable-Period RSI", Language = Constants.En)]
[HelperName("RSI с переменным периодом", Language = Constants.Ru)]
[BlockDescription(nameof(VariablePeriodRSI))]
[BlockHelperDescription(nameof(VariablePeriodRSI), Constants.Ru)]
[BlockHelperDescription(nameof(VariablePeriodRSI), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Period")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class VariablePeriodRSI : IStreamHandler, ITwoSourcesHandler, IDoubleReturns, IValuesHandlerWithNumber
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

    private readonly record struct State(int Index, double Up, double Down, double? FlatRsi);

    private static double Calculate(Dictionary<int, State> states, IList<double> source, int i, int n)
    {
        if (i == 0) return 100;
        if (n == 1)
            return double.IsFinite(source[i]) && double.IsFinite(source[i - 1]) &&
                   source[i] < source[i - 1] ? 0 : 100;

        // Each period has a separate pair of EMAs. Advance it through all
        // changes since the last selection, including bars with other periods.
        double alpha = 2.0 / (n + 1.0);
        states.TryGetValue(n, out var state);
        double up = state.Up, down = state.Down;
        double? flatRsi = state.FlatRsi;
        for (int j = state.Index + 1; j < i; j++)
            Advance(source[j] - source[j - 1], alpha, ref up, ref down, ref flatRsi);

        // Only closed bars belong to the cache. A new tick can replace bar i.
        states[n] = new(i - 1, up, down, flatRsi);
        Advance(source[i] - source[i - 1], alpha, ref up, ref down, ref flatRsi);

        return flatRsi ?? Value(up, down);
    }

    private static double Value(double up, double down)
    {
        // Equal, positive averages imply RS = 1, so RSI = 50.
        if (down == 0) return 100;
        return 100 - 100 / (1 + up / down);
    }

    private static void Advance(double change, double alpha, ref double up, ref double down, ref double? flatRsi)
    {
        // With no movement both averages decay by the same factor. Preserve
        // their ratio even on a flat stretch long enough for both to underflow.
        // Keep decaying the averages for the first new movement after the pause.
        if (!double.IsFinite(change)) change = 0;
        if (change == 0) flatRsi ??= Value(up, down);
        else flatRsi = null;
        up += alpha * ((change > 0 ? change : 0) - up);
        down += alpha * ((change < 0 ? -change : 0) - down);
    }
}
