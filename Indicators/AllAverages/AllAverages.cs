using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Moving Average by Method", "Скользящая средняя с выбором метода")]
[HelperName("Moving Average by Method", Language = Constants.En)]
[HelperName("Скользящая средняя с выбором метода", Language = Constants.Ru)]
[BlockDescription(nameof(AllAverages))]
[BlockHelperDescription(nameof(AllAverages), Constants.Ru)]
[BlockHelperDescription(nameof(AllAverages), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class AllAverages : IStreamHandler, IOneSourceHandler, IDoubleReturns
{
    [HelperName("Method code", Constants.En)]
    [HelperName("Код метода", Constants.Ru)]
    [BlockDescription(nameof(AllAverages) + "." + nameof(MAType))]
    [BlockHelperDescription(nameof(AllAverages) + "." + nameof(MAType), Constants.Ru)]
    [BlockHelperDescription(nameof(AllAverages) + "." + nameof(MAType), Constants.En)]
    [HandlerParameter(true, "2", Min = "0", Max = "25", Step = "1", Name = "MAType", NotOptimized = false)]
    public int MAType { get; set; } = 2;

    [HelperName("Period", Constants.En)]
    [HelperName("Период", Constants.Ru)]
    [BlockDescription(nameof(AllAverages) + "." + nameof(MaPeriod))]
    [BlockHelperDescription(nameof(AllAverages) + "." + nameof(MaPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(AllAverages) + "." + nameof(MaPeriod), Constants.En)]
    [HandlerParameter(true, "10", Min = "1", Max = "20", Step = "1", Name = "MaPeriod", NotOptimized = false)]
    public int MaPeriod { get; set; } = 10;

    [HelperName("SMMA shift", Constants.En)]
    [HelperName("Сдвиг SMMA", Constants.Ru)]
    [BlockDescription(nameof(AllAverages) + "." + nameof(MaPeriod2))]
    [BlockHelperDescription(nameof(AllAverages) + "." + nameof(MaPeriod2), Constants.Ru)]
    [BlockHelperDescription(nameof(AllAverages) + "." + nameof(MaPeriod2), Constants.En)]
    [HandlerParameter(true, "0", Min = "1", Max = "20", Step = "1", Name = "MaPeriod2", NotOptimized = false)]
    public int MaPeriod2 { get; set; }

    [HelperName("Parameter 1", Constants.En)]
    [HelperName("Параметр 1", Constants.Ru)]
    [BlockDescription(nameof(AllAverages) + "." + nameof(MaParam1))]
    [BlockHelperDescription(nameof(AllAverages) + "." + nameof(MaParam1), Constants.Ru)]
    [BlockHelperDescription(nameof(AllAverages) + "." + nameof(MaParam1), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "10", Step = "1", Name = "MaParam1", NotOptimized = false)]
    public double MaParam1 { get; set; }

    [HelperName("Parameter 2", Constants.En)]
    [HelperName("Параметр 2", Constants.Ru)]
    [BlockDescription(nameof(AllAverages) + "." + nameof(MaParam2))]
    [BlockHelperDescription(nameof(AllAverages) + "." + nameof(MaParam2), Constants.Ru)]
    [BlockHelperDescription(nameof(AllAverages) + "." + nameof(MaParam2), Constants.En)]
    [HandlerParameter(true, "0", Min = "0", Max = "10", Step = "1", Name = "MaParam2", NotOptimized = false)]
    public double MaParam2 { get; set; }

    // Each run owns its state. Changing the method or the source cannot reuse another line.
    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (source.Count == 0) return Array.Empty<double>();
        int n = Math.Max(1, MaPeriod);
        double a = MaParam1, b = MaParam2;
        return MAType switch
        {
            1 => Simple(source, n, Math.Max(0, MaPeriod2)),
            2 or 10 or 19 => Exponential(source, n, MAType),
            3 => Weighted(source, n),
            4 => PhaseAverage(source, n, Round(a)),
            5 => Hull(source, n),
            6 => Adaptive(source, n),
            7 => Regression(source, n),
            8 => GaussianWeights(source, n, a, b),
            9 => Bezier(source, n, a),
            11 => Regularized(source, n, a),
            12 => GaussianFilter(source, n, Math.Clamp(a == 0 ? 2 : Round(a), 1, 12)),
            13 => Kalman(source, a <= 0 ? 1 : a, b <= 0 ? 1 : b),
            14 => Momentum(source, a),
            15 => Natural(source, n, a <= 0 ? 1 : Round(a)),
            16 => NonLag(source, n, a, b),
            17 => Quick(source, n),
            18 => Sine(source, n),
            20 => TillsonT3.Calculate(source, n, a),
            21 => Variable(source, n, a == 0 ? 30 : Math.Max(1, Round(a))),
            22 => Wilder(source, n),
            23 => ZeroLag(source, n),
            25 => RelativeStrength(source, n, a),
            _ => Simple(source, n, 0) // Both 0 and 24 select SMA.
        };
    }

    private static int Round(double x) => (int)Math.Clamp(Math.Round(x), int.MinValue, int.MaxValue);

    private static double[] Simple(IList<double> x, int n, int delay)
    {
        var y = new double[x.Count];
        // An odd shift in the old padding could copy the second price to the first bar.
        // Leave the entire unavailable prefix empty instead.
        Array.Fill(y, double.NaN, 0, Math.Min(delay, y.Length));
        double sum = 0;
        for (int i = 0; i < y.Length - delay; ++i)
        {
            if (n < 4)
            {
                sum = 0;
                for (int j = Math.Max(0, i - n + 1); j <= i; ++j) sum += x[j];
                y[i + delay] = sum / Math.Min(i + 1, n);
            }
            else if (i < n)
            {
                sum += x[i];
                y[i + delay] = sum / (i + 1);
            }
            else y[i + delay] = y[i + delay - 1] + (x[i] - x[i - n]) / n;
        }
        return y;
    }

    private static double[] Exponential(IList<double> x, int n, int method)
    {
        var y = new double[x.Count];
        double k = 2.0 / (n + 1.0), e1 = x[0], e2 = e1, e3 = e1;
        for (int i = 0; i < y.Length; i++)
        {
            if (i > 0) e1 += k * (x[i] - e1);
            if (method == 2) { y[i] = e1; continue; }
            if (i > 0) e2 += k * (e1 - e2);
            if (method == 10)
            {
                // In this variant DEMA returns the input through index n.
                y[i] = i <= n ? x[i] : 2 * e1 - e2;
                continue;
            }
            if (i > 0) e3 += k * (e2 - e3);
            y[i] = 3 * e1 - 3 * e2 + e3;
        }
        return y;
    }

    private static double Wma(IList<double> x, int i, int n)
    {
        double total = 0;
        for (int k = 1; k <= n; k++) total += k * x[i - n + k];
        return total / (n * (n + 1.0) / 2);
    }

    private static double[] Weighted(IList<double> x, int n)
    {
        var y = new double[x.Count];
        for (int i = n; i < y.Length; i++) y[i] = Wma(x, i, n);
        return y;
    }

    private static double[] Regression(IList<double> x, int n)
    {
        var y = Weighted(x, n);
        double[] mean = Simple(x, n, 0);
        for (int i = n; i < y.Length; i++) y[i] = 3 * y[i] - 2 * mean[i];
        return y;
    }

    private static double[] Hull(IList<double> x, int n)
    {
        int half = Round(n / 2.0), width = Round(Math.Sqrt(n));
        var y = new double[x.Count];
        // The intermediate series was backfilled from x[n]. Do not publish that
        // seed until bar n exists. On and after bar n the same seed is causal.
        Array.Fill(y, double.NaN, 0, Math.Min(n, y.Length));
        if (n >= y.Length) return y;
        var ring = new double[width];
        Array.Fill(ring, x[n]);
        for (int i = n; i < y.Length; i++)
        {
            ring[i % width] = 2 * Wma(x, i, half) - Wma(x, i, n);
            double sum = 0;
            for (int j = 1; j <= width; ++j) sum += j * ring[(i - width + j) % width];
            y[i] = sum / (width * (width + 1.0) / 2);
        }
        return y;
    }

    private static double[] Adaptive(IList<double> x, int n)
    {
        var y = new double[x.Count];
        for (int i = 0; i < y.Length; ++i)
        {
            if (i - 1 <= n) { y[i] = x[i]; continue; }
            double path = 1e-9;
            for (int k = i; k > i - n; k--) path += Math.Abs(x[k] - x[k - 1]);
            double rate = Math.Abs(x[i] - x[i - n]) / path * 0.60215 + 0.06452;
            y[i] = y[i - 1] + Math.Pow(rate, 2) * (x[i] - y[i - 1]);
        }
        return y;
    }

    private static double[] GaussianWeights(IList<double> x, int n, double sigma, double offset)
    {
        var y = new double[x.Count];
        if (n >= y.Length) return y;
        double center = Math.Floor(offset * (n - 1)), width = n / sigma, sum = 0;
        var weights = new double[n];
        for (int k = 0; k < n; k++)
        {
            double d = k - center;
            sum += weights[k] = Math.Exp(-(d * d) / (2 * width * width));
        }
        for (int k = 0; k < n; k++) weights[k] /= sum;
        for (int i = n; i < y.Length; i++)
            for (int k = 0; k < n; k++) y[i] += weights[k] * x[i - n + 1 + k];
        return y;
    }

    private static double[] Bezier(IList<double> x, int n, double t)
    {
        var y = new double[x.Count];
        if (n >= y.Length) return y;
        // Bernstein polynomial. Compute the basis only once per run.
        var choose = new double[n + 1];
        var left = new double[n + 1];
        var right = new double[n + 1];
        choose[0] = 1;
        for (int k = 0; k <= n; k++)
        {
            if (k > 0) choose[k] = choose[k - 1] * (n + 1 - k) / k;
            left[k] = Math.Pow(t, k);
            right[k] = Math.Pow(1 - t, n - k);
        }
        for (int i = n; i < y.Length; i++)
            for (int k = n; k >= 0; k--) y[i] += x[i - k] * choose[k] * left[k] * right[k];
        return y;
    }

    private static double[] Regularized(IList<double> x, int n, double lambda)
    {
        var y = new double[x.Count];
        // Keep the original seed on each uninterrupted segment. Writing the
        // recurrence as a change preserves a constant price exactly.
        int seed = Math.Max(4, n), start = 0;
        double alpha = 2.0 / (n + 1.0);
        double divisor = 1.0 + lambda;
        for (int i = 0; i < y.Length; i++)
        {
            double price = x[i];
            if (!double.IsFinite(price))
            {
                y[i] = double.NaN;
                start = i + 1;
                continue;
            }
            if (i - start < seed || (n == 1 && lambda == 0))
            {
                y[i] = price;
                continue;
            }
            double last = y[i - 1], prior = y[i - 2];
            double change = (alpha * (price - last) + lambda * (last - prior)) / divisor;
            y[i] = last + change;
            if (double.IsFinite(y[i])) continue;

            // An intermediate difference may overflow even for a finite result.
            double scale = Math.Max(Math.Abs(price), Math.Max(Math.Abs(last), Math.Abs(prior)));
            double normalized = (alpha * (price / scale) + (1 + 2 * lambda - alpha) * (last / scale)
                                 - lambda * (prior / scale)) / divisor;
            y[i] = normalized * scale;
            if (!double.IsFinite(y[i]))
            {
                y[i] = double.NaN;
                start = i + 1;
            }
        }
        return y;
    }

    private static double[] GaussianFilter(IList<double> x, int n, int order)
    {
        var y = new double[x.Count];
        double beta = (1 - Math.Cos(2 * Math.PI / Math.Max(2, n))) / (Math.Pow(Math.Sqrt(2), 2.0 / order) - 1);
        double a = Math.Sqrt(beta * beta + 2 * beta) - beta;
        double weight = Math.Pow(a, order);
        Span<double> coef = stackalloc double[13];
        int c = 1;
        for (int k = 1; k <= order; k++)
        {
            c = c * (order - k + 1) / k;
            coef[k] = (k % 2 == 0 ? -c : c) * Math.Pow(1 - a, k);
        }
        for (int i = order; i < y.Length; ++i)
        {
            y[i] = weight * x[i];
            for (int k = 1; k <= order; ++k) y[i] += coef[k] * y[i - k];
        }
        return y;
    }

    private static double[] Kalman(IList<double> x, double k, double sharpness)
    {
        // Method 13 also covers the standalone Kalman filter. Its zero at index 0
        // is intentional. Every deviation uses the first sample, including after
        // a price step. Replacing the anchor with y[i - 1] would change saved scripts.
        // Sharpness only scales the current deviation. K also scales the running sum.
        double anchor = x[0], gain = Math.Sqrt(sharpness * k / 100), drift = 0;
        var y = new double[x.Count];
        for (int i = 1; i < y.Length; i++)
        {
            double distance = x[i] - anchor;
            drift += distance * k / 100;
            y[i] = anchor + distance * gain + drift;
        }
        return y;
    }

    private static double[] Momentum(IList<double> x, double factor)
    {
        // Method 14 shares MaParam1 with other methods. Zero selects the MEMA
        // default. Only this method uses the original factor range 0.01..1.
        factor = !double.IsFinite(factor) || factor <= 0 ? 0.1 : Math.Clamp(factor, 0.01, 1);
        double persistence = 1 - Math.Sqrt(factor);
        var y = new double[x.Count];
        int start = 0;
        for (int i = 0; i < y.Length; i++)
        {
            double value = x[i];
            if (!double.IsFinite(value))
            {
                y[i] = double.NaN;
                start = i + 1;
                continue;
            }

            // Each uninterrupted segment starts with two unfiltered samples.
            // At factor 1 the previous step has no influence, even at extremes.
            if (i - start < 2 || factor == 1)
            {
                y[i] = value;
                continue;
            }

            double prev = y[i - 1], older = y[i - 2];
            // Retain a fraction of the previous movement. A temporary
            // overshoot after a price jump is part of the filter response.
            double next = factor * (value - prev) + persistence * (prev - older) + prev;
            if (!double.IsFinite(next))
            {
                // Opposite signs can overflow a difference even when the
                // final value fits. Evaluate the same expression at 1/8 scale.
                double p = prev * 0.125;
                next = (factor * (value * 0.125 - p) + persistence * (p - older * 0.125) + p) * 8;
                if (!double.IsFinite(next))
                {
                    next = double.NaN;
                    start = i + 1;
                }
            }
            y[i] = next;
        }
        return y;
    }

    private static double[] Natural(IList<double> x, int n, int smooth)
    {
        var y = new double[x.Count];
        int width = Math.Min(n, x.Count);
        var weights = new double[width];
        var moves = new double[width];
        for (int k = 0; k < width; k++)
            weights[k] = 1 / (Math.Sqrt(k + 1) + Math.Sqrt(k));

        // Smooth the raw NMA with the original 3-, 4- or 6-bar kernel.
        ReadOnlySpan<int> kernel = smooth switch
        {
            <= 0 => [1],
            1 => [1, 1, 1],
            2 => [1, 2, 2, 1],
            _ => [1, 2, 3, 3, 2, 1]
        };
        Span<double> recent = stackalloc double[6];
        int count = 0, head = 0;
        double previous = 0, level = 0;
        for (int i = 0; i < x.Count; i++)
        {
            double price = x[i];
            if (!(price > 0) || !double.IsFinite(price))
            {
                y[i] = double.NaN;
                count = head = 0;
                continue;
            }

            if (count == 0) level = price;
            else
            {
                // For nearby prices, subtracting logarithms can erase the move.
                // Evaluate log(high/low) via atanh without overflowing high + low.
                double high = Math.Max(price, previous), low = Math.Min(price, previous);
                double fraction = (high - low) / high;
                moves[head] = fraction < 0.5
                    ? 2 * Math.Atanh(fraction / (2 - fraction))
                    : Math.Log(high) - Math.Log(low);

                double total = 0, weighted = 0;
                int index = head;
                for (int k = 0; k < Math.Min(count, width); k++)
                {
                    double move = moves[index];
                    total += move;
                    weighted += move * weights[k];
                    if (--index < 0) index = width - 1;
                }
                if (++head == width) head = 0;
                // The latest move has weight one. Never round either sum.
                // A window with no change holds the last raw value.
                if (total > 0)
                    level = weighted == total ? price : level + (price - level) * (weighted / total);
            }
            previous = price;
            count++;
            int used = Math.Min(count, kernel.Length);
            recent[..(used - 1)].CopyTo(recent[1..]);
            recent[0] = level;
            // Normalize only the available samples. An incremental mean
            // also avoids overflow when the input approaches double.MaxValue.
            double mean = level;
            int sum = kernel[0];
            for (int j = 1; j < used; j++)
            {
                sum += kernel[j];
                mean += (recent[j] - mean) * ((double)kernel[j] / sum);
            }
            y[i] = mean;
        }
        return y;
    }

    private const double WindowPi = 3.1415926535;

    private static double[] NonLag(IList<double> x, int n, double filter, double deviation)
    {
        var y = new double[x.Count];
        // The cosine's initial phase spans n - 2 steps. With no positive
        // span the non-lag average passes the input through unchanged.
        long warmup = 5L * n - 1;
        if (n < 3 || warmup >= x.Count)
        {
            for (int i = 0; i < y.Length; i++)
                y[i] = double.IsFinite(x[i]) ? x[i] : double.NaN;
            return y;
        }

        // The dynamic-filter variant uses 5*n-2 nonzero weight slots.
        // Its first calculated value follows 5*n-1 input values.
        int width = (int)warmup;
        var w = new double[width - 1];
        double sum = 0;
        for (int j = 0; j < w.Length; ++j)
        {
            double t = j <= n - 2 ? (double)j / (n - 2) : 1 + (j - n + 2) * 7.0 / (4.0 * n - 1);
            double scale = t <= 0.5 ? 1 : 1 / (3 * WindowPi * t + 1);
            sum += w[j] = scale * Math.Cos(WindowPi * t);
        }
        var changes = filter > 0 ? new double[n] : Array.Empty<double>();
        var errors = filter > 0 ? new double[n] : Array.Empty<double>();
        int start = 0;
        for (int i = 0; i < y.Length; i++)
        {
            double price = x[i];
            if (!double.IsFinite(price))
            {
                y[i] = double.NaN;
                start = i + 1;
                continue;
            }
            if (i - start < width)
            {
                y[i] = price;
                continue;
            }

            // Center on the current price so a flat input stays exactly flat.
            double total = 0;
            for (int j = 1; j < w.Length; j++) total += w[j] * (x[i - j] - price);
            y[i] = (1 + deviation / 100) * (price + total / sum);
            if (!(filter > 0)) continue;
            // Each residual uses the mean that was available on its own bar.
            // Ignore slots from before a gap until all n have been replaced.
            int used = Math.Min(n, i - start - width + 1);
            double diff = Math.Abs(y[i] - y[i - 1]), mean = 0, variance = 0;
            changes[i % n] = diff;
            for (int j = 0; j < used; j++) mean += changes[(i - j) % n];
            errors[i % n] = Math.Pow(diff - mean / n, 2);
            for (int j = 0; j < used; j++) variance += errors[(i - j) % n];
            if (diff < filter * Math.Sqrt(variance / n)) y[i] = y[i - 1];
        }
        return y;
    }

    private static double[] Quick(IList<double> x, int n)
    {
        var y = new double[x.Count];
        if (n == 1 || n > y.Length)
        {
            for (int i = 0; i < y.Length; i++)
                y[i] = double.IsFinite(x[i]) ? x[i] : double.NaN;
            return y;
        }

        // The triangle peaks at n/3. Its first weight belongs to the current bar.
        double peak = n / 3.0, sum = 0;
        var weights = new double[n];
        for (int lag = 0; lag < n; lag++)
        {
            double k = lag + 1;
            double weight = k <= peak ? k / peak : (n + 1.0 - k) / (n + 1.0 - peak);
            weights[lag] = weight;
            sum += weight;
        }

        return ApplyPositiveWeights(x, y, weights, sum);
    }

    private static double[] Sine(IList<double> x, int n)
    {
        var y = new double[x.Count];
        if (n == 1 || n > y.Length)
        {
            for (int i = 0; i < y.Length; i++)
                y[i] = double.IsFinite(x[i]) ? x[i] : double.NaN;
            return y;
        }

        // sin(pi * k / (n + 1)), k = 1..n. The two endpoints have
        // equal nonzero weights. Mirror the first half to keep exact symmetry.
        var weights = new double[n];
        double sum = 0;
        for (int j = 0; j <= (n - 1) / 2; j++)
        {
            double weight = double.SinPi((j + 1.0) / (n + 1.0));
            int mirror = n - 1 - j;
            weights[j] = weights[mirror] = weight;
            sum += j == mirror ? weight : 2 * weight;
        }
        return ApplyPositiveWeights(x, y, weights, sum);
    }

    private static double[] ApplyPositiveWeights(IList<double> x, double[] y, double[] weights, double sum)
    {
        int n = weights.Length;
        int start = 0;
        for (int i = 0; i < y.Length; i++)
        {
            double price = x[i];
            if (!double.IsFinite(price))
            {
                y[i] = double.NaN;
                start = i + 1;
                continue;
            }
            if (i - start < n - 1)
            {
                y[i] = price;
                continue;
            }

            // Accumulate deviations to preserve a constant input exactly.
            double delta = 0;
            for (int lag = 1; lag < n; lag++) delta += weights[lag] * (x[i - lag] - price);
            y[i] = price + delta / sum;
            if (double.IsFinite(y[i])) continue;

            // Opposite signs at the limits of double can overflow the difference.
            double scaled = 0;
            for (int lag = 0; lag < n; lag++) scaled += weights[lag] * (x[i - lag] / double.MaxValue);
            y[i] = Math.Clamp(scaled / sum, -1, 1) * double.MaxValue;
        }
        return y;
    }

    private static double[] Variable(IList<double> x, int n, int length)
    {
        var y = new double[x.Count];
        int warmup = Math.Max(n, length);
        double k = 2.0 / (length + 1.0);
        // Sum the absolute changes in two parts. Rebuild the trailing part
        // once per n bars so a large move leaving the window cannot cancel
        // the smaller moves that remain. Only earlier prices are read here.
        var tail = warmup < x.Count ? new double[n] : Array.Empty<double>();
        int start = 0, slot = 0;
        double recent = 0;
        for (int i = 0; i < y.Length; i++)
        {
            double price = x[i];
            if (!double.IsFinite(price))
            {
                start = i + 1;
                slot = 0;
                y[i] = double.NaN;
                continue;
            }
            if (i - start < warmup)
            {
                y[i] = price;
                continue;
            }
            if (slot == 0)
            {
                recent = 0;
                for (int j = n - 1; j > 0; --j)
                    tail[j - 1] = tail[j] + Math.Abs(x[i - n + j] - x[i - n + j - 1]);
            }
            recent += Math.Abs(price - x[i - 1]);
            double total = recent + tail[slot];
            if (++slot == n) slot = 0;

            // Up - down telescopes to the net change. No movement means CMO = 0.
            double net = Math.Abs(price - x[i - n]);
            if (double.IsInfinity(total))
            {
                double scale = 0;
                for (int j = i - n; j <= i; j++) scale = Math.Max(scale, Math.Abs(x[j]));
                net = Math.Abs(price / scale - x[i - n] / scale);
                total = 0;
                for (int j = i - n + 1; j <= i; j++)
                    total += Math.Abs(x[j] / scale - x[j - 1] / scale);
            }
            double weight = total == 0 ? 0 : k * Math.Min(1, net / total);
            double previous = y[i - 1];
            double difference = price - previous;
            y[i] = weight == 1 ? price : double.IsFinite(difference)
                ? previous + weight * difference
                : previous * (1 - weight) + weight * price;
        }
        return y;
    }

    private static double[] Wilder(IList<double> x, int n)
    {
        var y = new double[x.Count];
        int count = 0;
        for (int i = 0; i < y.Length; i++)
        {
            double price = x[i];
            if (!double.IsFinite(price))
            {
                y[i] = double.NaN;
                count = 0;
                continue;
            }

            // Start with the mean of all available prices, including the first.
            // From the first full window onward Wilder's weight stays at 1/n.
            if (count < n) count++;
            if (count == 1)
            {
                y[i] = price;
                continue;
            }
            double previous = y[i - 1];
            double delta = price - previous;
            y[i] = double.IsFinite(delta)
                ? previous + delta / count
                : previous + (price / count - previous / count);
        }
        return y;
    }

    private static double[] ZeroLag(IList<double> x, int n)
    {
        var y = new double[x.Count];
        double k = 2.0 / (n + 1.0);
        int lag = (n - 1) / 2;
        // For zero lag, seed an ordinary EMA with the first price instead of indexing -1.
        if (lag == 0) return Exponential(x, n, 2);
        for (int i = lag; i < y.Length; i++)
            y[i] = y[i - 1] + k * (x[i] + (x[i] - x[i - lag]) - y[i - 1]);
        return y;
    }

    // Method 25. Seed with the source, then weight each move by the
    // distance of the EMA-based RSI from 50. A gap starts a new segment.
    private static double[] RelativeStrength(IList<double> x, int n, double speed)
    {
        var y = new double[x.Count];
        double up = 0, down = 0, k = 2.0 / (n + 1.0);
        int start = 0;
        bool scaled = false;
        for (int i = 0; i < y.Length; i++)
        {
            double price = x[i];
            if (!double.IsFinite(price))
            {
                y[i] = double.NaN;
                start = i + 1;
                up = down = 0;
                scaled = false;
                continue;
            }

            int age = i - start;
            if (age == 0)
            {
                y[i] = price;
                continue;
            }

            double change = price - x[i - 1];
            // If opposite extremes overflow, halve both EMA states and all
            // subsequent changes. The common scale cancels from the ratio.
            if (!scaled && !double.IsFinite(change))
            {
                up *= 0.5;
                down *= 0.5;
                scaled = true;
            }
            if (scaled) change = price * 0.5 - x[i - 1] * 0.5;
            double gain = Math.Max(change, 0), loss = Math.Max(-change, 0);
            if (age < n)
            {
                // Initial arithmetic means include the first zero change.
                up += (gain - up) / (age + 1.0);
                down += (loss - down) / (age + 1.0);
                y[i] = price;
                continue;
            }

            up = n == 1 ? gain : up + k * (gain - up);
            down = n == 1 ? loss : down + k * (loss - down);
            // |RSI / 100 - 0.5| = |up - down| / (2 * (up + down)).
            // Use a ratio bounded by 1 to avoid overflowing the denominator.
            double larger = Math.Max(up, down);
            double ratio = larger == 0 ? 1 : Math.Min(up, down) / larger;
            double weight = Math.Clamp(speed * (0.5 * (1 - ratio) / (1 + ratio)), 0, 1);
            double last = y[i - 1];
            if (weight == 0 || last == price) y[i] = last;
            else if (weight == 1) y[i] = price;
            else if ((last < 0) != (price < 0)) y[i] = (1 - weight) * last + weight * price;
            else y[i] = last + weight * (price - last);
        }
        return y;
    }

    // The JMA variant tracks the distance to a pair of adaptive envelopes.
    // It passes through n + 60 prices, estimating volatility over the last 30.
    private static double[] PhaseAverage(IList<double> x, int n, int phase)
    {
        var y = new double[x.Count];
        int start = (int)Math.Min(y.Length, n + 30L);
        for (int i = 0; i < start; i++) y[i] = x[i];
        if (start == y.Length) return y;
        double half = n == 1 ? 1e-10 : (n - 1) / 2.0;
        double ceiling = Math.Max(0, Math.Log(Math.Sqrt(half)) / Math.Log(2) + 2);
        double exponent = Math.Max(0.5, ceiling - 2);
        double width = Math.Sqrt(half) * ceiling;
        double decay = width / (width + 1), beta = half * 0.9 / (half * 0.9 + 2);
        // Keep integer division: parameter values from 0 to 10 yield the same phase.
        double correction = 1.5 + Math.Clamp(phase, -100, 100) / 100;
        double top = 0, bottom = 0, trend = 0, level = 0, velocity = 0;
        var volatility = new RankWindow();
        for (int i = start; i < y.Length; i++)
        {
            double price = x[i], hi = price - top, lo = price - bottom;
            double distance = Math.Max(Math.Abs(hi), Math.Abs(lo));
            double normal = volatility.Push(distance + 1e-10);
            int age = i - start + 1;
            double ratio = Math.Pow(distance / normal, exponent);
            double power = Math.Max(1, ratio <= ceiling ? ratio : ceiling);
            double retain = age <= 30 ? decay : Math.Pow(decay, Math.Sqrt(power));
            top = hi > 0 ? price : price - hi * retain;
            bottom = lo < 0 ? price : price - lo * retain;
            if (age <= 30)
            {
                level = y[i] = price;
                if (age == 30)
                {
                    double left = Math.Max(Math.Floor(width), 1), right = Math.Max(Math.Ceiling(width), 1);
                    double fraction = left == right ? 1 : (width - left) / (right - left);
                    velocity = (price - x[i - (int)Math.Min(29, left)]) * (1 - fraction) / left
                             + (price - x[i - (int)Math.Min(29, right)]) * fraction / right;
                }
                continue;
            }
            double alpha = Math.Pow(beta, power);
            level = (1 - alpha) * price + alpha * level;
            trend = (price - level) * (1 - beta) + beta * trend;
            double target = correction * trend + level;
            velocity = (target - y[i - 1]) * (-2 * alpha + alpha * alpha + 1) + alpha * alpha * velocity;
            y[i] = y[i - 1] + velocity;
        }
        return y;
    }

    private sealed class RankWindow
    {
        // One-based ranks. Before the window fills, remove slot t on sample t.
        private readonly double[] _ranks = new double[128];
        private readonly double[] _history = new double[127];
        private readonly double[] _recent = new double[10];
        private int _count;
        private double _sum, _middle;

        private int Locate(double value, bool insert)
        {
            int rank = 64;
            for (int step = 32; step > 0; step /= 2)
            {
                if (insert ? _ranks[rank] >= value && _ranks[rank - 1] <= value : _ranks[rank] == value)
                    return rank;
                rank += _ranks[rank] < value ? step : -step;
            }
            return insert && rank == 127 && value > _ranks[rank] ? 128 : rank;
        }

        public double Push(double value)
        {
            int slot = _count % 10, oldest = _count % 127;
            _sum = _sum + value - _recent[slot];
            _recent[slot] = value;
            double mean = _sum / Math.Min(++_count, 10);
            int remove = _count <= 127 ? _count : Locate(_history[oldest], false);
            _history[oldest] = mean;
            int insert = Locate(mean, true);
            int target = insert > remove ? insert - 1 : insert;
            // Adjust the sum of ranks 32..96 by the entering and leaving terms.
            if (_count > 127)
            {
                if (target is >= 32 and <= 96) _middle += mean;
                else if (target < 32 && remove >= 32) _middle += _ranks[31];
                else if (target > 96 && remove <= 96) _middle += _ranks[97];
                if (remove is >= 32 and <= 96) _middle -= _ranks[remove];
                else if (remove < 32 && target >= 32) _middle -= _ranks[32];
                else if (remove > 96 && target <= 96) _middle -= _ranks[96];
            }
            if (remove < target) Array.Copy(_ranks, remove + 1, _ranks, remove, target - remove);
            if (remove > target) Array.Copy(_ranks, target, _ranks, target + 1, remove - target);
            _ranks[target] = mean;
            int end = Math.Min(96, _count);
            if (_count <= 127)
            {
                _middle = 0;
                for (int j = 32; j <= end; ++j) _middle += _ranks[j];
            }
            return _middle / (end - 31);
        }
    }
}
