namespace TSLabIndicators;

internal sealed class VariableBollingerCalculation(bool upper)
{
    internal IList<double> Execute(IList<double> source, IList<double> period, double width)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(period);
        if (source.Count != period.Count)
            throw new ArgumentException("Both inputs must have the same number of bars.", nameof(period));
        CheckWidth(width);
        if (source.Count == 0) return Array.Empty<double>();
        var output = new double[source.Count];
        var history = new Node[source.Count];
        for (int i = 0; i < output.Length; i++)
            output[i] = Calculate(history, i, source[i], Length(period[i]), width);
        return output;
    }

    private Node[] _history = [];
    private int _count;

    internal double Execute(double source, double period, int barNum, double width)
    {
        // TSLab can call the current bar again. Only the prefix before it
        // belongs to this pass. Bar zero starts a new calculation.
        if (barNum < 0 || barNum > _count)
            throw new ArgumentOutOfRangeException(nameof(barNum), "Supply bars in order starting at zero.");
        CheckWidth(width);
        int n = Length(period);
        if (barNum == _history.Length)
            Array.Resize(ref _history, Math.Max(16, 2 * _history.Length));
        double value = Calculate(_history, barNum, source, n, width);
        _count = barNum + 1;
        return value;
    }

    private static void CheckWidth(double width)
    {
        if (!double.IsFinite(width) || width <= 0)
            throw new ArgumentOutOfRangeException(nameof(VariableBollingerLower.Width), "Width must be finite and positive.");
    }

    // Match the source handler's ties-to-even rounding and minimum period.
    private static int Length(double value) => Math.Max(1, Convert.ToInt32(value));

    private readonly record struct Moments(int Count, double Mean, double M2)
    {
        // Merge two adjacent groups without subtracting nearly equal sums
        // of squares. M2 is the sum of squared deviations from the mean.
        public Moments Then(Moments next)
        {
            int count = Count + next.Count;
            double delta = next.Mean - Mean;
            double weight = (double)next.Count / count;
            return new(count, Mean + delta * weight,
                M2 + next.M2 + delta * delta * (Count * weight));
        }
    }

    private readonly record struct Node(double Value, Moments Group);

    private double Calculate(Node[] history, int i, double value, int period, double width)
    {
        if (!double.IsFinite(value)) value = double.NaN;
        // Fenwick tree. The one-based index j ends a group of j & -j bars.
        // Store one group per bar, regardless of how many periods are used.
        int end = i + 1;
        int start = end - (end & -end);
        var group = new Moments(1, value, 0);
        for (int j = i; j > start; j -= j & -j)
            group = history[j - 1].Group.Then(group);
        history[i] = new(value, group);

        int first = Math.Max(0, end - period);
        if (first == i) return value;
        // Take only groups fully inside the current window. At the left
        // boundary, peel off one value if the group extends too far back.
        // A missing value therefore affects only windows that include it.
        var window = new Moments(1, value, 0);
        for (int j = i; j > first;)
        {
            var node = history[j - 1];
            var part = node.Group.Count <= j - first
                ? node.Group : new Moments(1, node.Value, 0);
            window = part.Then(window);
            j -= part.Count;
        }
        // TSLab uses sample deviation, even while the window is filling.
        double distance = width * Math.Sqrt(window.M2 / (window.Count - 1));
        return upper ? window.Mean + distance : window.Mean - distance;
    }
}
