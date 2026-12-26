namespace TSLabIndicators;

// Each calculation owns a separate window. Zero doubles as a vacant slot
// in the original algorithm, even after the initial fill.
internal readonly struct AdaptiveChangeWindow(int period)
{
    private readonly double[] changes = new double[period];

    public void Add(double delta)
    {
        int slot = Array.IndexOf(changes, 0.0);
        if (slot < 0)
        {
            Array.Copy(changes, 1, changes, 0, changes.Length - 1);
            slot = changes.Length - 1;
        }
        changes[slot] = delta;
    }

    public double Threshold(double factor)
    {
        double mean = 0;
        foreach (double change in changes)
            mean += change;
        mean /= changes.Length;

        double sum = 0;
        foreach (double change in changes)
            sum += Math.Pow(change - mean, 2);

        // All slots participate. Division by N is outside the root.
        return factor * (Math.Sqrt(sum) / changes.Length);
    }
}
