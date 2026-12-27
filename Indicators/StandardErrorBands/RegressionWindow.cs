namespace TSLabIndicators;

internal static class RegressionWindow
{
    internal static (double Endpoint, double Error) Fit(IList<double> source, int last, int n)
    {
        // Fit deviations from the last observation to preserve small differences
        // at high price levels. The abscissas are centered on the window midpoint.
        int first = last - n + 1;
        double origin = source[last], mid = (n - 1) * 0.5;
        double sum = 0, cross = 0;
        for (int j = 0; j < n; ++j)
        {
            double delta = source[first + j] - origin;
            sum += delta;
            cross += (j - mid) * delta;
        }
        double mean = sum / n;
        double slope = cross / (n * ((double)n * n - 1) / 12);
        // Combine mean + slope*mid before division. Rounding them separately
        // can turn an exactly zero endpoint into a tiny nonzero denominator.
        double endpoint = origin + ((n + 1.0) * sum + 6 * cross) / (n * (n + 1.0));

        // Compute residuals explicitly. Subtracting explained variance from
        // total variance loses precision when prices follow a nearly straight line.
        double squares = 0;
        for (int j = 0; j < n; ++j)
        {
            double residual = (source[first + j] - origin - mean) - slope * (j - mid);
            squares += residual * residual;
        }
        // Estimating the intercept and slope consumes two degrees of freedom.
        return (endpoint, Math.Sqrt(squares / (n - 2)));
    }
}
