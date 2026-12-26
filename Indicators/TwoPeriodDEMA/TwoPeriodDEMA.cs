using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Two-Period DEMA", "DEMA с двумя периодами")]
[HelperName("Two-Period DEMA", Language = Constants.En)]
[HelperName("DEMA с двумя периодами", Language = Constants.Ru)]
[BlockDescription(nameof(TwoPeriodDEMA))]
[BlockHelperDescription(nameof(TwoPeriodDEMA), Constants.Ru)]
[BlockHelperDescription(nameof(TwoPeriodDEMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TwoPeriodDEMA : IStreamHandler, IOneSourceHandler, IDoubleReturns, IValuesHandlerWithNumber
{
    private int _period = 7, _smoothPeriod = 15;
    private int _last = -1;
    private double _alpha, _beta;
    private Pair _previous, _current;

    [HelperName("First period", Constants.En)]
    [HelperName("Первый период", Constants.Ru)]
    [BlockDescription(nameof(TwoPeriodDEMA) + "." + nameof(Period))]
    [BlockHelperDescription(nameof(TwoPeriodDEMA) + "." + nameof(Period), Constants.Ru)]
    [BlockHelperDescription(nameof(TwoPeriodDEMA) + "." + nameof(Period), Constants.En)]
    [HandlerParameter(true, "7", Min = "1", Max = "100", Step = "1", Name = "Period", NotOptimized = false)]
    public int Period
    {
        get => _period;
        set => _period = value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(Period));
    }

    [HelperName("Second period", Constants.En)]
    [HelperName("Второй период", Constants.Ru)]
    [BlockDescription(nameof(TwoPeriodDEMA) + "." + nameof(SmoothPeriod))]
    [BlockHelperDescription(nameof(TwoPeriodDEMA) + "." + nameof(SmoothPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(TwoPeriodDEMA) + "." + nameof(SmoothPeriod), Constants.En)]
    [HandlerParameter(true, "15", Min = "1", Max = "100", Step = "1", Name = "SmoothPeriod", NotOptimized = false)]
    public int SmoothPeriod
    {
        get => _smoothPeriod;
        set => _smoothPeriod = value > 0 ? value : throw new ArgumentOutOfRangeException(nameof(SmoothPeriod));
    }

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Count == 0) return Array.Empty<double>();
        var output = new double[source.Count];
        double a = Weight(Period), b = Weight(SmoothPeriod);
        var pair = new Pair(source[0], source[0]);
        output[0] = pair.Value;
        for (int i = 1; i < output.Length; i++)
        {
            pair = pair.Next(source[i], a, b);
            output[i] = pair.Value;
        }
        return output;
    }

    public double Execute(double source, int barNum)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(barNum);
        if (barNum == 0)
        {
            _alpha = Weight(Period);
            _beta = Weight(SmoothPeriod);
            _current = new Pair(source, source);
        }
        else
        {
            if (_last < 0 || barNum < _last || barNum > _last + 1 ||
                _alpha != Weight(Period) || _beta != Weight(SmoothPeriod))
                throw new InvalidOperationException("Recalculate from bar zero after a gap, rewind or period change.");

            // Keep the last closed pair intact while the current bar is changing.
            if (barNum != _last) _previous = _current;
            _current = _previous.Next(source, _alpha, _beta);
        }
        _last = barNum;
        return _current.Value;
    }

    private static double Weight(int period) => 2.0 / (period + 1.0);

    // Both EMAs start at the first observation. For period 1 TSLab passes
    // through the input, even immediately after a missing value.
    private readonly record struct Pair(double First, double Second)
    {
        public double Value => 2 * First - Second;

        public Pair Next(double x, double a, double b)
        {
            double first = a == 1 ? x : First + a * (x - First);
            double second = b == 1 ? first : Second + b * (first - Second);
            return new Pair(first, second);
        }
    }
}
