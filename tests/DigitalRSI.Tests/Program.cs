using TSLabIndicators;

var block = new DigitalRSI();
if (block.RSIperiod != 14) throw new Exception("default period");
long checks = 0;
void Check(double value, double expected, double tolerance = 0)
{
    if (double.IsNaN(expected) ? !double.IsNaN(value) :
        !double.IsFinite(value) || Math.Abs(value - expected) > tolerance)
        throw new Exception($"bar check {checks}: {value:R} vs {expected:R}");
    checks++;
}

// Independent calculation with separate means and the two original passes.
static double[] Reference(double[] source, int period)
{
    decimal[] first = [
        0.433154403793m, 0.364936248838m, 0.2483161287091m, 0.1159127094262m,
        0.001920177025782m, -0.069061915935m, -0.0890366343384m, -0.0670352313955m,
        -0.02354570920082m, 0.01860246173456m, 0.042676156901m, 0.0429876844454m,
        0.02477765082083m, -0.0001576627378414m, -0.01967662445848m, -0.02646547548004m,
        -0.02024560032283m, -0.00623702818584m, 0.00780018663194m, 0.01584087110996m,
        0.01529850741755m, 0.00776771039355m, -0.002822554123202m, -0.01184238041638m,
        -0.01459330298226m, -0.00702238938753m, 0.01182599304835m, 0.02754073932338m,
        -0.02827477612793m, 0.0066596554738m
    ];
    decimal[] second = [
        0.462339155006m, 0.380746443532m, 0.243591169064m, 0.0930418466471m,
        -0.02835684040755m, -0.0928288862464m, -0.095652836168m, -0.0539388169505m,
        0.002654987501491m, 0.0454612622799m, 0.0580001102616m, 0.0402785468641m,
        0.00614866359189m, -0.02531425814679m, -0.0395272802058m, -0.032128140471m,
        -0.00999834894376m, 0.01411758199119m, 0.02799907845255m, 0.02616839245397m,
        0.01148168026699m, -0.00716063840872m, -0.02000122316853m, -0.02129591639566m,
        -0.01171727150172m, 0.002714077142857m, 0.01417503605156m, 0.01719491293035m,
        0.0111562843653m, 0.0001091928592001m, -0.00982781479638m, -0.01370579701559m,
        -0.01021209353832m, -0.001840552264328m, 0.00662015497002m, 0.01084278724001m,
        0.00907911490258m, 0.002807403486449m, -0.00430091936446m, -0.00853651829218m,
        -0.00797780175591m, -0.00331517566666m, 0.002697670688571m, 0.00685111113574m,
        0.00709078390938m, 0.00353516270592m, -0.001722941012513m, -0.00584447134884m,
        -0.00662609869769m, -0.00365461380634m, 0.001483708889269m, 0.00592939018204m,
        0.00693617932732m, 0.00340198228418m, -0.003034976534982m, -0.00826283181286m,
        -0.0076635448456m, 0.000368305995778m, 0.01089806279931m, 0.01226998232534m,
        -0.00558538690631m, -0.02808106424832m, 0.02711041260296m, -0.00718757578535m
    ];
    var values = new decimal[source.Length];
    var output = new double[source.Length];
    int age = 0;
    decimal gain = 0, loss = 0, rsi = 50;
    for (int i = 0; i < source.Length; i++)
    {
        if (!double.IsFinite(source[i]))
        {
            age = 0;
            gain = loss = 0;
            rsi = 50;
            output[i] = double.NaN;
            continue;
        }
        decimal change = age == 0 ? 0 : (decimal)source[i] - (decimal)source[i - 1];
        decimal a = age < period ? 1m / (age + 1) : 2m / (period + 1);
        gain += a * (Math.Max(0, change) - gain);
        loss += a * (Math.Max(0, -change) - loss);
        if (change != 0) rsi = 100 * gain / (gain + loss);
        decimal value = rsi;
        if (age >= 64)
        {
            foreach (var weights in new[] { first, second })
            {
                decimal sum = value * weights[0];
                for (int k = 1; k < weights.Length; k++) sum += weights[k] * values[i - k];
                value = sum;
            }
        }
        values[i] = value;
        output[i] = (double)value;
        age++;
    }
    return output;
}

// BTCUSDT, 1 minute, 2026-12-10 13:00 to 15:10 UTC.
double[] real = [
    48255.2, 48237.1, 48275.3, 48350, 48497.6, 48416.1, 48309.1, 48364.1, 48346.4, 48355.3,
    48370.9, 48362.7, 48391.9, 48402.7, 48392, 48364.4, 48419, 48459.1, 48501.1, 48512.6,
    48493.7, 48459.1, 48435.8, 48415.2, 48460.9, 48431.1, 48448, 48345.4, 48421.8, 48479,
    48109.9, 48186.6, 48086.9, 48069.9, 48012.2, 48140.9, 48092.6, 48065.1, 48069.5, 48099,
    48037.1, 47930.2, 48008.8, 48069.8, 48045.5, 48118, 48136.9, 48064.7, 48101.6, 48000.2,
    47968.8, 47995.8, 48043.6, 48059.3, 48060.9, 48072.4, 48074.1, 48177, 48153.1, 48120.7,
    48151, 48169.3, 48154.6, 48290.4, 48327.1, 48221.8, 48144, 48264, 48299.4, 48211.8,
    48207.8, 48167.7, 48182.5, 48237, 48205, 48234.8, 48206.1, 48208.8, 48234.5, 48330.9,
    48386.8, 48338.5, 48326.6, 48395.7, 48344, 48360, 48278.7, 48317.6, 48314.1, 48338,
    48516.3, 48495.3, 48415.2, 48182.4, 48149.5, 48207.5, 48091.7, 48118.8, 48207.2, 48116.1,
    48196.2, 48184.5, 48258.3, 48205, 48128.6, 48219.9, 48141.8, 48075.7, 47985.5, 48123.9,
    48148.8, 48209.6, 48164.7, 48163.3, 48127.9, 48219.8, 48239.1, 48136.7, 47940.7, 47858.5,
    47912.2, 47629.1, 47541.8, 47501.5, 47611.4, 47576.4, 47461.5, 47436.3, 47455.9, 47630.5,
    47625.8
];
var random = new Random(221);
double[] noise = Enumerable.Range(0, 1000).Select(i => (double)random.Next(-20, 20)).ToArray();
double[] fall = Enumerable.Range(0, 250).Select(i => i < 100 ? (double)i : -5000).ToArray();
double[] rise = fall.Select(x => -x).ToArray();
double[] gaps = [..real, double.NaN, ..noise.Take(64), double.NegativeInfinity, double.PositiveInfinity, ..real];
for (int n = 2; n <= 30; n++)
{
    block.RSIperiod = n;
    foreach (var series in new[] { real, noise, fall, rise, gaps })
    {
        var actual = block.Execute(series);
        var expected = Reference(series, n);
        Check(actual.Count, expected.Length);
        for (int i = 0; i < expected.Length; i++) Check(actual[i], expected[i], 2e-8);
    }
    var day = block.Execute(real);
    foreach (int length in new[] { 0, 1, n, n + 1, 63, 64, 65, 66, 130 })
    {
        var prefix = block.Execute(real[..length]);
        Check(prefix.Count, length);
        for (int i = 0; i < length; i++) Check(prefix[i], day[i]);
    }
    foreach (var v in block.Execute(Enumerable.Repeat(42.0, 1000).ToArray())) Check(v, 50);
    foreach (double scale in new[] { double.Epsilon, double.MaxValue })
    {
        var pattern = Enumerable.Range(0, 400).Select(i => (double)(i % 3 - 1)).ToArray();
        var extreme = block.Execute(pattern.Select(v => v * scale).ToArray());
        var normal = block.Execute(pattern);
        for (int i = 0; i < normal.Count; i++) Check(extreme[i], normal[i], 1e-10);
    }
}
block.RSIperiod = 14;
if (block.Execute(fall).Min() >= 0 || block.Execute(rise).Max() <= 100) throw new Exception("clipping");
block.RSIperiod = 3;
Check(block.Execute([10,12,10])[2], 50);
Check(block.Execute([10,10,10,12,11])[4], 50);
var late = block.Execute([..Enumerable.Repeat(10.0, 501), 12, 11]);
Check(late[501], 50 + 50 * 0.20026424103678334, 1e-10);
Check(late[502], 50 + (late[501] - 50) * 0.5494707604508203, 1e-10);
var longFlat = block.Execute([0, 0, 0, 2, 1, ..Enumerable.Repeat(1.0, 5000), 0.0]);
Check(longFlat[^2], 50, 1e-9);
Check(longFlat[^1], 50 - 50 * 0.20026424103678334, 1e-9);

foreach (int p in new[] { 0, 1, 31 })
{
    try { new DigitalRSI { RSIperiod = p }.Execute(real); throw new Exception("period"); }
    catch (ArgumentOutOfRangeException) { }
}
try { block.Execute(null!); throw new Exception("null"); }
catch (ArgumentNullException) { }
Console.WriteLine($"DigitalRSI OK: {checks} checks, {real.Length} BTCUSDT closes, periods 2..30");
