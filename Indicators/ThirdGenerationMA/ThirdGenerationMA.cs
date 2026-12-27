using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Third Generation Moving Average", "Скользящая средняя третьего поколения")]
[HelperName("Third Generation Moving Average", Language = Constants.En)]
[HelperName("Скользящая средняя третьего поколения", Language = Constants.Ru)]
[BlockDescription(nameof(ThirdGenerationMA))]
[BlockHelperDescription(nameof(ThirdGenerationMA), Constants.Ru)]
[BlockHelperDescription(nameof(ThirdGenerationMA), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class ThirdGenerationMA : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Method", Constants.En)]
    [HelperName("Метод", Constants.Ru)]
    [BlockDescription(nameof(ThirdGenerationMA) + "." + nameof(MA_Method))]
    [BlockHelperDescription(nameof(ThirdGenerationMA) + "." + nameof(MA_Method), Constants.Ru)]
    [BlockHelperDescription(nameof(ThirdGenerationMA) + "." + nameof(MA_Method), Constants.En)]
    [HandlerParameter(true, "2", Min = "0", Max = "3", Step = "1", Name = "MA_Method", NotOptimized = false)]
    public int MA_Method { get; set; } = 2;

    [HelperName("First period", Constants.En)]
    [HelperName("Первый период", Constants.Ru)]
    [BlockDescription(nameof(ThirdGenerationMA) + "." + nameof(MA_Period))]
    [BlockHelperDescription(nameof(ThirdGenerationMA) + "." + nameof(MA_Period), Constants.Ru)]
    [BlockHelperDescription(nameof(ThirdGenerationMA) + "." + nameof(MA_Period), Constants.En)]
    [HandlerParameter(true, "220", Min = "5", Max = "300", Step = "1", Name = "MA_Period", NotOptimized = false)]
    public int MA_Period { get; set; } = 220;

    [HelperName("Second period", Constants.En)]
    [HelperName("Второй период", Constants.Ru)]
    [BlockDescription(nameof(ThirdGenerationMA) + "." + nameof(MA_Sampling_Period))]
    [BlockHelperDescription(nameof(ThirdGenerationMA) + "." + nameof(MA_Sampling_Period), Constants.Ru)]
    [BlockHelperDescription(nameof(ThirdGenerationMA) + "." + nameof(MA_Sampling_Period), Constants.En)]
    [HandlerParameter(true, "50", Min = "5", Max = "50", Step = "1", Name = "MA_Sampling_Period", NotOptimized = false)]
    public int MA_Sampling_Period { get; set; } = 50;

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Count == 0) return Array.Empty<double>();
        int n = Math.Max(2, MA_Period), m = Math.Max(2, MA_Sampling_Period);
        int mode = MA_Method;

        // For lambda = n / m, lambda * (n - 1) / (n - lambda)
        // simplifies to this ratio. Integer division would lose the fraction.
        double factor = (n - 1.0) / (m - 1.0);
        // Keep the source block's method codes. In TSLab, method 1 uses
        // a delayed SMA at both stages. Never pad it with future values.
        int lag = mode == 1 ? m : 0, extra = lag / 2;
        double[] y = new double[source.Count];
        if ((long)lag + extra >= y.Length)
        {
            Array.Fill(y, double.NaN);
            return y;
        }
        var a = new Average(n, mode, y.Length);
        var b = new Average(m, mode, y.Length);
        var delay = extra > 0 ? new double[extra] : Array.Empty<double>();
        int run = 0;
        for (int i = 0; i < y.Length; i++)
        {
            double price = source[i];
            if (!double.IsFinite(price))
            {
                a.Reset();
                b.Reset();
                run = 0;
                y[i] = double.NaN;
                continue;
            }

            int pos = run++ - lag;
            if (pos < 0)
            {
                y[i] = double.NaN;
                continue;
            }
            double first = a.Add(lag == 0 ? price : source[i - lag]);
            double second = b.Add(first);
            if (extra != 0)
            {
                int slot = pos % extra;
                double prior = delay[slot];
                delay[slot] = second;
                if (pos < extra)
                {
                    y[i] = double.NaN;
                    continue;
                }
                second = prior;
            }
            y[i] = first + factor * (first - second);
        }
        return y;
    }

    private struct Average
    {
        private readonly int _period, _mode;
        private readonly double[] _values;
        private readonly double _k;
        private int _count, _head;
        private double _origin, _sum, _weighted;

        public Average(int period, int mode, int length)
        {
            _period = period;
            _mode = mode;
            _values = mode == 2 ? Array.Empty<double>() : new double[Math.Min(period, length)];
            _k = 2.0 / (period + 1.0);
        }

        public void Reset()
        {
            _count = _head = 0;
            _origin = _sum = _weighted = 0;
        }

        public double Add(double x)
        {
            if (_mode == 2)
            {
                if (_count == 0) { _count = 1; return _origin = x; }
                double delta = x - _origin;
                return _origin = double.IsFinite(delta)
                    ? _origin + _k * delta : (1 - _k) * _origin + _k * x;
            }
            // Grow both windows from available prices. Once per turn of
            // the ring, recenter the sums to limit floating-point drift.
            if (_head == 0)
            {
                _origin = x;
                _sum = _weighted = 0;
                for (int j = 0; j < _count; j++)
                {
                    double diff = _values[j] - _origin;
                    _sum += diff;
                    _weighted += (j + 1.0) * diff;
                }
            }
            if (_count == _period)
            {
                _weighted -= _sum;
                _sum -= _values[_head] - _origin;
            }
            else _count++;
            _values[_head] = x;
            if (++_head == _period) _head = 0;
            _sum += x - _origin;
            _weighted += _count * (x - _origin);
            return _origin + (_mode == 3
                ? _weighted / (_count * (_count + 1.0) / 2)
                : _sum / _count);
        }
    }
}
