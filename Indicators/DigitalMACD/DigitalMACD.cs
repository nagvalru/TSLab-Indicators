using TSLab.Script;
using TSLab.Script.Handlers;
using TSLab.Script.Handlers.Options;

namespace TSLabIndicators;

[HandlerCategory("Индикаторы · TT")]
[LocalizedHandlerName("Digital MACD Signal Line", "Сигнальная линия цифровой MACD")]
[HelperName("Digital MACD Signal Line", Language = Constants.En)]
[HelperName("Сигнальная линия цифровой MACD", Language = Constants.Ru)]
[BlockDescription(nameof(DigitalMACD))]
[BlockHelperDescription(nameof(DigitalMACD), Constants.Ru)]
[BlockHelperDescription(nameof(DigitalMACD), Constants.En)]
[TSVerseLink(Constants.Ru)]
[TSVerseLink(Constants.En)]
[InputsCount(1)]
[Input(0, TemplateTypes.DOUBLE, false, "Source")]
[OutputsCount(1)]
[OutputType(TemplateTypes.DOUBLE)]
public sealed class DigitalMACD : IStreamHandler
{
    [HelperName("Smoothing period", Constants.En)]
    [HelperName("Период сглаживания", Constants.Ru)]
    [BlockDescription(nameof(DigitalMACD) + "." + nameof(SignalMAPeriod))]
    [BlockHelperDescription(nameof(DigitalMACD) + "." + nameof(SignalMAPeriod), Constants.Ru)]
    [BlockHelperDescription(nameof(DigitalMACD) + "." + nameof(SignalMAPeriod), Constants.En)]
    [HandlerParameter(true, "5", Min = "3", Max = "20", Step = "1", EditorMin = "1", Name = "SignalMAPeriod")]
    public int SignalMAPeriod { get; set; } = 5;

    // Digital MACD FIR coefficients, newest sample first. The published slow
    // coefficients sum to 0.9999999999, so normalize before taking the difference.
    private static readonly double[] Weights = CreateWeights();

    private static double[] CreateWeights()
    {
        ReadOnlySpan<double> fast =
        [
            0.2149840610, 0.2065763732, 0.1903728890, 0.1675422436, 0.1397053150,
            0.1087951881, 0.0768869405, 0.0460244906, 0.0180517395, -0.0055294579,
            -0.0236660212, -0.0358140055, -0.0419497760, -0.0425331450, -0.0384279507,
            -0.0307917433, -0.0209443384, -0.0102335925, 0.0000932767, 0.0089950015,
            0.0157131144, 0.0198149331, 0.0211989019, 0.0200639819, 0.0168532934,
            0.0121825067, 0.0067474241, 0.0012444305, -0.0037087682, -0.0076300416,
            -0.0102110543, -0.0113306266, -0.0110462105, -0.0095662166, -0.0072080453,
            -0.0043494435, -0.0013771970, 0.0013575268, 0.0035760416, 0.0050946166,
            0.0058339574, 0.0058160431, 0.0051486631, 0.0039984014, 0.0025619380,
            0.0010531475, -0.0003481453, -0.0014937154, -0.0022905986, -0.0027000514,
            -0.0027359080, -0.0024543322, -0.0019409837, -0.0012957482, -0.0006179734,
            0.0000057542, 0.0005111297, 0.0008605279, 0.0010441921, 0.0010775684,
            0.0009966494, 0.0008537300, 0.0007142855, 0.0006599146, -0.0008151017
        ];
        ReadOnlySpan<double> slow =
        [
            0.0825641231, 0.0822783080, 0.0814249974, 0.0800166909, 0.0780735197,
            0.0756232268, 0.0727009740, 0.0693478349, 0.0656105823, 0.0615409157,
            0.0571939540, 0.0526285643, 0.0479025123, 0.0430785482, 0.0382152880,
            0.0333706133, 0.0286021160, 0.0239614376, 0.0194972056, 0.0152532583,
            0.0112682658, 0.0075745482, 0.0041980052, 0.0011588603, -0.0015292889,
            -0.0038593393, -0.0058303888, -0.0074473108, -0.0087203043, -0.0096645874,
            -0.0102995666, -0.0106483424, -0.0107374524, -0.0105952115, -0.0102516944,
            -0.0097377645, -0.0090838346, -0.0083237046, -0.0074804382, -0.0065902734,
            -0.0056742995, -0.0047554314, -0.0038574209, -0.0029983549, -0.0021924972,
            -0.0014513858, -0.0007848072, -0.0001995891, 0.0003009728, 0.0007162164,
            0.0010478905, 0.0012994016, 0.0014755433, 0.0015824007, 0.0016272598,
            0.0016185271, 0.0015648336, 0.0014747659, 0.0013569946, 0.0012193896,
            0.0010695971, 0.0009140878, 0.0007591540, 0.0016019033
        ];
        var weights = fast.ToArray();
        for (int i = 0; i < slow.Length; i++)
            weights[i] -= slow[i] / 0.9999999999;
        return weights;
    }

    public IList<double> Execute(IList<double> source)
    {
        ArgumentNullException.ThrowIfNull(source);
        int period = SignalMAPeriod;
        if (period < 1)
            throw new ArgumentOutOfRangeException(nameof(SignalMAPeriod));

        int count = source.Count;
        var output = new double[count];
        int lag = Weights.Length - 1;
        if (period > count - lag)
        {
            Array.Fill(output, double.NaN);
            return output;
        }

        // Copy once. Scaling by a power of two leaves room for signed sums even
        // near double.MaxValue. A missing sample affects only windows using it.
        for (int i = 0; i < count; i++)
        {
            double sample = source[i];
            output[i] = double.IsFinite(sample) ? sample * 0.125 : double.NaN;
        }

        // Both filters have unit gain on a constant series. Subtract the current
        // sample from each term to cancel the price level exactly on flat input.
        for (int i = count - 1; i >= lag; i--)
        {
            double anchor = output[i];
            double difference = 0;
            for (int j = 1; j <= lag; j++)
                difference += Weights[j] * (output[i - j] - anchor);
            output[i] = difference;
        }

        // Traverse backwards again so every term in the average is a raw
        // difference. Feeding previous signal values back would change the filter.
        int first = lag + period - 1;
        for (int i = count - 1; i >= first; i--)
        {
            double mean = 0;
            for (int j = 0; j < period; j++)
                mean += output[i - j] / period;
            output[i] = mean * 8;
        }
        Array.Fill(output, double.NaN, 0, first);
        return output;
    }
}
