using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Pearson Correlation", "Корреляция Пирсона")]
[HelperName("Pearson Correlation", Language = Constants.En)]
[HelperName("Корреляция Пирсона", Language = Constants.Ru)]
[BlockDescription(nameof(PearsonCorrelation))]
[BlockHelperDescription(nameof(PearsonCorrelation), Constants.Ru)]
[BlockHelperDescription(nameof(PearsonCorrelation), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.DOUBLE, false, "X")]
[Input(1, TemplateTypes.DOUBLE, false, "Y")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class PearsonCorrelation : IStreamHandler, ITwoSourcesHandler, IDoubleReturns, IDoubleInputs
{
    private int _depth = 50;

    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(PearsonCorrelation) + "." + nameof(Depth))]
    [BlockHelperDescription(nameof(PearsonCorrelation) + "." + nameof(Depth), Constants.Ru)]
    [BlockHelperDescription(nameof(PearsonCorrelation) + "." + nameof(Depth), Constants.En)]
    [HandlerParameter(true, "50", Min = "3", Step = "1", Name = "Depth", NotOptimized = false)]
    public int Depth
    {
        get => _depth;
        set => _depth = value >= 3 ? value : throw new ArgumentOutOfRangeException(nameof(Depth));
    }

    public IList<double> Execute(IList<double> x, IList<double> y)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        if (x.Count != y.Count)
            throw new ArgumentException("Both inputs must have the same number of bars.", nameof(y));

        int n = Depth;
        var output = new double[x.Count];
        // Preserve the original warm-up. The first window uses pairs 1..n inclusive.
        if (x.Count <= n) return output;

        // A rolling window spans the tail of the previous block and the beginning
        // of the current block. Combine their moments without removing old outliers
        // from a running sum of squares. O(count) time and O(n) temporary space.
        var tails = new Moments[n];
        for (int start = n; start < output.Length;)
        {
            var tail = new Moments();
            for (int j = n - 1; j > 0; --j)
            {
                int i = start - n + j;
                tail.Add(x[i], y[i]);
                tails[j] = tail;
            }

            var head = new Moments();
            int size = Math.Min(n, output.Length - start);
            for (int j = 0; j < size; ++j)
            {
                int i = start + j;
                head.Add(x[i], y[i]);
                output[i] = head.Correlation(tails[(j + 1) % n]);
            }
            start += size;
        }
        return output;
    }

    private struct Moments
    {
        private int _count;
        private double _originX, _originY, _meanX, _meanY, _xx, _yy, _xy;

        public void Add(double x, double y)
        {
            if (!double.IsFinite(x) || !double.IsFinite(y))
                throw new ArgumentException("Pearson correlation requires finite input pairs.");

            // Center on a nearby observation so a large price level does not
            // conceal small changes. Update both centered sums using Welford's rule.
            if (_count == 0) (_originX, _originY) = (x, y);
            double dx = (x - _originX) - _meanX;
            double dy = (y - _originY) - _meanY;
            double weight = (double)_count / (_count + 1);
            ++_count;
            _meanX += dx / _count;
            _meanY += dy / _count;
            _xx += weight * dx * dx;
            _yy += weight * dy * dy;
            _xy += weight * dx * dy;
        }

        public readonly double Correlation(in Moments other)
        {
            double xx = _xx, yy = _yy, xy = _xy;
            if (other._count != 0)
            {
                // Add the between-group contribution to each centered sum.
                double dx = (_originX - other._originX) + (_meanX - other._meanX);
                double dy = (_originY - other._originY) + (_meanY - other._meanY);
                double weight = (double)_count * other._count / (_count + other._count);
                xx += other._xx + weight * dx * dx;
                yy += other._yy + weight * dy * dy;
                xy += other._xy + weight * dx * dy;
            }
            // r = sum(dx*dy) / sqrt(sum(dx^2) * sum(dy^2)).
            // For a constant series, return the original block's sentinel.
            if (xx == 0 || yy == 0) return 0;
            return Math.Clamp(xy / Math.Sqrt(xx) / Math.Sqrt(yy), -1, 1);
        }
    }
}
