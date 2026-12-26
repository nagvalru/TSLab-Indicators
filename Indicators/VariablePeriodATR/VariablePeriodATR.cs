using System.Runtime.CompilerServices;
using TSLab.Script.Helpers;
using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Variable-Period ATR", "ATR с переменным периодом")]
[HelperName("Variable-Period ATR", Language = Constants.En)]
[HelperName("ATR с переменным периодом", Language = Constants.Ru)]
[BlockDescription(nameof(VariablePeriodATR))]
[BlockHelperDescription(nameof(VariablePeriodATR), Constants.Ru)]
[BlockHelperDescription(nameof(VariablePeriodATR), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(2)]
[Input(0, TemplateTypes.SECURITY, false, "Source")]
[Input(1, TemplateTypes.DOUBLE, false, "Period")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class VariablePeriodATR : IStreamHandler, ITwoSourcesHandler, IDoubleReturns, IValuesHandlerWithNumber, IContextUses
{
    // Each period selects a point from a separate fixed-period Wilder series.
    // The full pass keeps only its last value, not one whole array per period.
    public IList<double> Execute(ISecurity source, IList<double> period)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(period);
        var bars = source.Bars;
        if (bars.Count != period.Count || source.ClosePrices.Count != period.Count)
            throw new ArgumentException("The instrument and the period series must have the same number of bars.", nameof(period));
        if (bars.Count == 0) return Array.Empty<double>();

        var tr = Series.TrueRange(bars);
        var result = new double[bars.Count];
        var initial = new double[bars.Count];
        var states = new Dictionary<int, (int Index, double Value)>();
        initial[0] = tr[0];
        for (int i = 0; i < result.Length; i++)
        {
            int n = Normalize(period[i]);
            // TSLab averages the first n + 1 ranges, including bar zero.
            // Keep the SDK's evaluation order even on the first two bars at n = 1.
            if (i > 0) initial[i] = (initial[i - 1] * i + tr[i]) / (i + 1);
            if (i <= n)
            {
                result[i] = initial[i];
                continue;
            }

            // Advance this period through every intervening bar, including
            // those on which the other input selected a different period.
            if (!states.TryGetValue(n, out var state)) state = (n, initial[n]);
            double value = state.Value;
            for (int j = state.Index + 1; j <= i; j++)
                value = ((n - 1) * value + tr[j]) / n;
            states[n] = (i, value);
            result[i] = value;
        }
        return result;
    }

    // The scalar contract supplies only the current period. Let TSLab cache
    // the corresponding SDK series in the calculation context. Two distinct
    // securities can have the same text label, so use object identity.
    private readonly ConditionalWeakTable<ISecurity, Key> _keys = new();
    private sealed class Key
    {
        internal readonly string Prefix = nameof(VariablePeriodATR) + "." + Guid.NewGuid().ToString("N");
    }

    public IContext? Context { private get; set; }

    public double Execute(ISecurity source, double period, int barNum)
    {
        ArgumentNullException.ThrowIfNull(source);
        int n = Normalize(period);
        if (Context == null) return Series.AverageTrueRange(source.Bars, n)[barNum];
        string key = _keys.GetOrCreateValue(source).Prefix + "." + n;
        var values = Context.GetData(key, Array.Empty<string>(),
            () => Series.AverageTrueRange(source.Bars, n));
        return values[barNum];
    }

    // Preserve ties to even and the overflow exception for nonfinite input.
    private static int Normalize(double value) => Math.Max(1, Convert.ToInt32(value));
}
