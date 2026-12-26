using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Flat Oscillator", "Осциллятор флета")]
[HelperName("Flat Oscillator", Language = Constants.En)]
[HelperName("Осциллятор флета", Language = Constants.Ru)]
[BlockDescription(nameof(FlatOscillator))]
[BlockHelperDescription(nameof(FlatOscillator), Constants.Ru)]
[BlockHelperDescription(nameof(FlatOscillator), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class FlatOscillator : IBar2DoubleHandler
{
    private int _period = 20;

    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(FlatOscillator) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(FlatOscillator) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(FlatOscillator) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "20", Min = "10", Max = "100", Step = "5")]
    public int Period
    {
        get => _period;
        set => _period = Math.Max(1, value);
    }

    public IList<double> Execute(ISecurity source)
    {
        ArgumentNullException.ThrowIfNull(source);
        var bars = source.Bars;
        int n = Period;
        var output = new double[bars.Count];
        // The first n bars are zero, even when the previous bar alone would suffice.
        if (bars.Count <= n) return output;

        var highs = new Candidates(n);
        var lows = new Candidates(n);
        double step = 100.0 / n;
        for (int i = 0; i < output.Length; i++)
        {
            var bar = bars[i];
            int upper = highs.PreviousAtLeast(i, bar.High);
            // Negating lows lets both queues use the same comparison, including ties.
            int lower = lows.PreviousAtLeast(i, -bar.Low);
            if (i < n || upper < 0 || lower < 0) continue;

            // Both bounds must be covered, possibly by different bars. The older
            // match gives the shortest lookback k. A one-bar match scores 100.
            int k = i - Math.Min(upper, lower);
            output[i] = 100.0 - step * (k - 1);
        }
        return output;
    }

    // Monotone circular buffer. Each candidate enters and leaves at most once.
    // Time O(bars), extra space O(period), no shared state between instruments.
    private sealed class Candidates(int period)
    {
        private readonly (int Index, double Value)[] _items = new (int, double)[period];
        private int _next, _count;

        public int PreviousAtLeast(int index, double value)
        {
            if (double.IsNaN(value)) return -1;
            int match = -1;
            while (_count != 0)
            {
                int last = _next == 0 ? _items.Length - 1 : _next - 1;
                var candidate = _items[last];
                if (candidate.Index < index - _items.Length)
                {
                    _count = 0; // All remaining entries are even older.
                    break;
                }
                if (candidate.Value >= value)
                {
                    match = candidate.Index;
                    break;
                }
                // A higher and more recent observation supersedes this one.
                _next = last;
                --_count;
            }
            // When full, overwrite the oldest entry only after testing this bar.
            _items[_next] = (index, value);
            if (++_next == _items.Length) _next = 0;
            if (_count < _items.Length) ++_count;
            return match;
        }
    }
}
