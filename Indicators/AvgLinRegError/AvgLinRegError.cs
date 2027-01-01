using System.Numerics;
using TSLab.DataSource;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

public enum RegressionCompression { None, Hour, Day }

[HandlerCategory("Счета · TT")]
[LocalizedHandlerName("Mean Relative Error of Linear Regression", "Средняя относительная ошибка линейной регрессии")]
[HelperName("Mean Relative Error of Linear Regression", Language = Constants.En)]
[HelperName("Средняя относительная ошибка линейной регрессии", Language = Constants.Ru)]
[BlockDescription(nameof(AvgLinRegError))]
[BlockHelperDescription(nameof(AvgLinRegError), Constants.Ru)]
[BlockHelperDescription(nameof(AvgLinRegError), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.SECURITY, false, "Instrument")]
[Input(1, TemplateTypes.DOUBLE, false, "Values")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AvgLinRegError : IStreamHandler, IValuesHandlerWithNumber, IValuesHandler,
    ITwoSourcesHandler, ISecurityInput0, IDoubleInput1, IDoubleReturns
{
    [BlockParameterName("AvgLinRegError.CompressMode")]
    [HelperName("Compression", Constants.En)]
    [HelperName("Сжатие", Constants.Ru)]
    [BlockDescription("AvgLinRegError.CompressMode")]
    [BlockHelperDescription("AvgLinRegError.CompressMode", Constants.Ru)]
    [BlockHelperDescription("AvgLinRegError.CompressMode", Constants.En)]
    [HandlerParameter(true, "None", Name = nameof(CompressMode), NotOptimized = true)]
    public RegressionCompression CompressMode { get; set; }

    [BlockParameterName("AvgLinRegError.Continuous")]
    [HelperName("Calculate on each bar", Constants.En)]
    [HelperName("Рассчитывать на каждом баре", Constants.Ru)]
    [BlockDescription("AvgLinRegError.Continuous")]
    [BlockHelperDescription("AvgLinRegError.Continuous", Constants.Ru)]
    [BlockHelperDescription("AvgLinRegError.Continuous", Constants.En)]
    [HandlerParameter(true, "false", Name = nameof(Continuous), NotOptimized = true)]
    public bool Continuous { get; set; }

    private readonly List<double> history = [];
    private readonly List<double> completed = [];
    private RegressionCompression previousMode;
    private bool previousContinuous;
    private double last;

    private void Validate(ISecurity source)
    {
        if (CompressMode == RegressionCompression.None) return;
        var interval = source.IntervalInstance;
        long seconds = interval.Base switch
        {
            DataIntervals.SECONDS => interval.Value,
            DataIntervals.MINUTE => interval.Value * 60L,
            DataIntervals.DAYS or DataIntervals.WEEKS or DataIntervals.MONTHS => 86400L,
            _ => 0
        };
        if (CompressMode == RegressionCompression.Hour && seconds >= 3600)
            throw new InvalidOperationException("Hourly compression requires an interval shorter than one hour.");
        if (CompressMode == RegressionCompression.Day && seconds >= 86400)
            throw new InvalidOperationException("Daily compression requires an interval shorter than one day.");
    }

    private bool Boundary(IReadOnlyList<IDataBar> bars, int i)
    {
        if (i == 0) return false;
        DateTime a = bars[i - 1].Date, b = bars[i].Date;
        return a.Date != b.Date || (CompressMode == RegressionCompression.Hour && a.Hour != b.Hour);
    }

    public IList<double> Execute(ISecurity source, IList<double> values)
    {
        var bars = source.Bars;
        if (values.Count != bars.Count)
            throw new ArgumentException("The instrument and the input series must cover the same bars.", nameof(values));
        Validate(source);
        var output = new double[values.Count];
        if (values.Count == 0) return output;
        var points = new List<double>(values.Count);
        double error = 0;
        for (int i = 0; i < values.Count; i++)
        {
            // A new group makes the last observation of the previous group available.
            bool direct = CompressMode == RegressionCompression.None;
            bool added = direct || Boundary(bars, i);
            if (added) points.Add(values[direct ? i : i - 1]);
            if (Continuous && added) error = Fit(points);
            if (Continuous) output[i] = error;
        }
        if (!Continuous) output[^1] = Fit(points);
        return output;
    }

    public double Execute(ISecurity source, double value, int barNum)
    {
        var bars = source.Bars;
        if (barNum < 0 || barNum >= bars.Count) return 0;
        if (barNum > history.Count)
            throw new InvalidOperationException("Calculate the input series starting with the first bar.");
        if (barNum == 0 || previousMode != CompressMode) Validate(source);

        // A repeated bar replaces the existing suffix. Rebuild only completed groups.
        bool rewind = barNum < history.Count || previousMode != CompressMode ||
            previousContinuous != Continuous || barNum == 0;
        if (rewind)
        {
            history.RemoveRange(barNum, history.Count - barNum);
            completed.Clear();
            if (CompressMode != RegressionCompression.None)
                for (int i = 1; i < barNum; i++)
                    if (Boundary(bars, i)) completed.Add(history[i - 1]);
            previousMode = CompressMode;
            previousContinuous = Continuous;
            last = 0;
        }
        history.Add(value);
        bool direct = CompressMode == RegressionCompression.None;
        bool added = direct || Boundary(bars, barNum);
        if (!direct && added) completed.Add(history[barNum - 1]);
        if (!Continuous && barNum < bars.Count - 1) return 0;
        if (!Continuous || added || rewind) last = Fit(direct ? history : completed);
        return last;
    }

    // Center x and subtract the first observation before fitting. Scale in powers
    // of two to avoid overflowing the sums without rounding typical price series.
    private static double Fit(List<double> points)
    {
        ReadOnlySpan<double> y = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(points);
        int n = y.Length;
        if (n < 3) return 0;
        int width = Vector<double>.Count;
        int end = n - n % width;
        var maxima = Vector<double>.Zero;
        for (int i = 0; i < end; i += width)
            maxima = Vector.Max(maxima, Vector.Abs(new Vector<double>(y[i..])));
        double max = 0;
        for (int j = 0; j < width; j++) max = Math.Max(max, maxima[j]);
        for (int i = end; i < n; i++) max = Math.Max(max, Math.Abs(y[i]));
        if (max == 0) return y.Contains(double.NaN) ? double.NaN : 0;
        if (!double.IsFinite(max)) return double.NaN;

        double scale = Math.ScaleB(1, Math.Clamp(-Math.ILogB(max), -1023, 1023));
        double center = (n - 1) * 0.5;
        double origin = y[0] * scale;
        var first = Vector<double>.Indices - new Vector<double>(center);
        var sums = Vector<double>.Zero;
        var products = Vector<double>.Zero;
        for (int i = 0; i < end; i += width)
        {
            var delta = new Vector<double>(y[i..]) * scale - new Vector<double>(origin);
            sums += delta;
            products += (first + new Vector<double>(i)) * delta;
        }
        double sum = Vector.Sum(sums), cross = Vector.Sum(products);
        for (int i = end; i < n; i++)
        {
            double delta = y[i] * scale - origin;
            sum += delta;
            cross += (i - center) * delta;
        }
        double mean = sum / n;
        double slope = cross / (n * ((double)n * n - 1) / 12);

        // A zero observation participates in the fit, but not in the relative error.
        var errors = Vector<double>.Zero;
        var zeros = Vector<long>.Zero;
        for (int i = 0; i < end; i += width)
        {
            var values = new Vector<double>(y[i..]);
            var actual = values * scale;
            var residual = actual - new Vector<double>(origin) - new Vector<double>(mean)
                - (first + new Vector<double>(i)) * slope;
            var mask = Vector.Equals(values, Vector<double>.Zero);
            zeros -= mask;
            errors += Vector.ConditionalSelect(mask, Vector<double>.Zero, Vector.Abs(residual / actual));
        }
        double total = Vector.Sum(errors);
        int valid = end - (int)Vector.Sum(zeros);
        for (int i = end; i < n; i++)
        {
            if (y[i] == 0) continue;
            double actual = y[i] * scale;
            double residual = (actual - origin) - mean - slope * (i - center);
            total += Math.Abs(residual / actual);
            valid++;
        }
        return valid == 0 ? 0 : total / valid;
    }
}
