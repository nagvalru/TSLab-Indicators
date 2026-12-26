namespace TSLabIndicators;

// EMA and MACD select points from the same family of fixed-period EMAs.
// MACD subtracts a second selection without allocating two full output arrays.
internal sealed class VariableEmaSeries
{
    internal static IList<double> Compute(IList<double> source, IList<double> period, IList<double>? subtract = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(period);
        if (source.Count != period.Count || (subtract != null && subtract.Count != source.Count))
            throw new ArgumentException("All inputs must have the same number of bars.");
        if (source.Count == 0) return Array.Empty<double>();
        var output = new double[source.Count];
        var states = new Dictionary<int, State>();
        for (int i = 0; i < output.Length; i++)
        {
            double first = Calculate(states, source, i, Length(period[i]));
            output[i] = subtract == null ? first : first - Calculate(states, source, i, Length(subtract[i]));
        }
        return output;
    }

    private readonly List<double> _history = new();
    private readonly Dictionary<int, State> _states = new();

    internal double Update(double source, double period, int barNum, double? subtract = null)
    {
        if (barNum < 0 || barNum > _history.Count)
            throw new ArgumentOutOfRangeException(nameof(barNum), "Supply bars in order starting at zero.");
        int n = Length(period);
        int other = subtract.HasValue ? Length(subtract.Value) : 0;
        if (barNum < _history.Count)
        {
            // A repeated current bar has not entered any cached prefix.
            // Replaying older bars invalidates all later prefixes.
            if (barNum < _history.Count - 1 || barNum == 0) _states.Clear();
            _history.RemoveRange(barNum, _history.Count - barNum);
        }
        _history.Add(source);
        double first = Calculate(_states, _history, barNum, n);
        return other == 0 ? first : first - Calculate(_states, _history, barNum, other);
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
