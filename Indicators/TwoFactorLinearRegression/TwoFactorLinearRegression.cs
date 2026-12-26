using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Two-Factor Linear Regression", "Линейная регрессия по двум факторам")]
[HelperName("Two-Factor Linear Regression", Language = Constants.En)]
[HelperName("Линейная регрессия по двум факторам", Language = Constants.Ru)]
[BlockDescription(nameof(TwoFactorLinearRegression))]
[BlockHelperDescription(nameof(TwoFactorLinearRegression), Constants.Ru)]
[BlockHelperDescription(nameof(TwoFactorLinearRegression), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(3)]
[Input(0, TemplateTypes.DOUBLE, false, "X")]
[Input(1, TemplateTypes.DOUBLE, false, "Y")]
[Input(2, TemplateTypes.DOUBLE, false, "Z")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class TwoFactorLinearRegression : IStreamHandler, IThreeSourcesHandler, IDoubleReturns, IValuesHandlerWithNumber
{
    private int _depth = 50;
    private readonly Window _window = new();

    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(TwoFactorLinearRegression) + "." + nameof(Depth))]
    [BlockHelperDescription(nameof(TwoFactorLinearRegression) + "." + nameof(Depth), Constants.Ru)]
    [BlockHelperDescription(nameof(TwoFactorLinearRegression) + "." + nameof(Depth), Constants.En)]
    [HandlerParameter(true, "50", Min = "3", Step = "1", Name = "Depth", NotOptimized = false)]
    public int Depth
    {
        get => _depth;
        set => _depth = value >= 3 ? value : throw new ArgumentOutOfRangeException(nameof(Depth));
    }

    public IList<double> Execute(IList<double> x, IList<double> y, IList<double> z)
    {
        ArgumentNullException.ThrowIfNull(x);
        ArgumentNullException.ThrowIfNull(y);
        ArgumentNullException.ThrowIfNull(z);
        if (x.Count != y.Count || x.Count != z.Count)
            throw new ArgumentException("The three input series must have the same length.");
        var result = new double[x.Count];
        if (x.Count <= Depth) return result;
        var window = new Window();
        for (int i = 0; i < result.Length; i++)
            result[i] = window.Add(x[i], y[i], z[i], i, Depth);
        return result;
    }

    public double Execute(double x, double y, double z, int barNum)
        => _window.Add(x, y, z, barNum, Depth);

    private readonly record struct Observation(double X, double Y, double Z);

    private sealed class Window
    {
        private Observation[] _buffer = [];
        private int _last = -1;
        private int _period;

        public double Add(double x, double y, double z, int bar, int n)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(bar);
            if (bar == 0)
            {
                _last = -1;
                _period = n;
            }
            if (_period != n || bar < _last || bar > _last + 1)
                throw new InvalidOperationException("Recalculate from bar zero after a gap, rewind or period change.");

            // Keep the current row separately from its n predecessors. A repeated
            // update of an unfinished bar replaces only that row.
            if (bar >= _buffer.Length && _buffer.Length <= n)
            {
                int size = (int)Math.Min(n + 1L, Math.Max(16L, 2L * _buffer.Length));
                Array.Resize(ref _buffer, size);
            }
            int head = bar % _buffer.Length;
            _buffer[head] = new(x, y, z);
            _last = bar;
            if (bar < n) return 0;
            return Predict(_buffer, head, n);
        }

        // Each row pairs the previous X and Y with the following Z. Z at the
        // current bar is the last observed target, never a future input.
        private static double Predict(Observation[] data, int head, int n)
        {
            var current = data[head];
            if (!double.IsFinite(current.X) || !double.IsFinite(current.Y)) return double.NaN;
            double sx = 0, sy = 0, sz = 0;
            int k = head;
            for (int j = 0; j < n; j++)
            {
                sz = Math.Max(sz, Math.Abs(data[k].Z));
                if (--k < 0) k = data.Length - 1;
                sx = Math.Max(sx, Math.Abs(data[k].X));
                sy = Math.Max(sy, Math.Abs(data[k].Y));
            }
            if (!double.IsFinite(sx) || !double.IsFinite(sy) || !double.IsFinite(sz)) return double.NaN;
            if (sz == 0 || (sx == 0 && sy == 0)) return 0;
            if (sx == 0) sx = 1;
            if (sy == 0) sy = 1;

            double xx = 0, yy = 0, xy = 0, xz = 0, yz = 0;
            k = head;
            for (int j = 0; j < n; j++)
            {
                double z = data[k].Z / sz;
                if (--k < 0) k = data.Length - 1;
                double x = data[k].X / sx, y = data[k].Y / sy;
                xx += x * x;
                yy += y * y;
                xy += x * y;
                xz += x * z;
                yz += y * z;
            }
            double x0 = current.X / sx, y0 = current.Y / sy;
            if (xx == 0) return (yz / yy * y0) * sz;
            if (yy == 0) return (xz / xx * x0) * sz;

            // Orthogonalize Y against X without subtracting nearly equal
            // squared norms. The residual correction compensates for roundoff
            // in the first projection when high and low prices are close.
            double q = xy / xx, a = xz / xx;
            double rr = 0, rx = 0, rz = 0;
            k = head;
            for (int j = 0; j < n; j++)
            {
                double z = data[k].Z / sz;
                if (--k < 0) k = data.Length - 1;
                double x = data[k].X / sx;
                double r = Math.FusedMultiplyAdd(-q, x, data[k].Y / sy);
                rr += r * r;
                rx += r * x;
                rz += r * Math.FusedMultiplyAdd(-a, x, z);
            }
            double correction = rx / xx;
            double norm = Math.FusedMultiplyAdd(-correction, rx, rr);
            // Proportional columns share the fit equally after normalization.
            if (norm <= 1e-26 * yy) return 0.5 * (a * x0 + yz / yy * y0) * sz;
            double r0 = Math.FusedMultiplyAdd(-q, x0, y0) - correction * x0;
            return Math.FusedMultiplyAdd(rz / norm, r0, a * x0) * sz;
        }
    }
}
