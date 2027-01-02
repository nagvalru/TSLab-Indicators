using TSLabIndicators;

var hp = new EhlersHighPass();
var decycler = new EhlersDecycler();
int checks = 0;
double maxError = 0, maxComplement = 0;
void Check(bool ok, string detail)
{
    if (!ok) throw new InvalidOperationException(detail);
    ++checks;
}

// Direct convolution with the impulse response of the repeated pole.
// This reference has no output feedback and uses a half-angle identity.
static double[] Convolve(double[] x, int n)
{
    double t = Math.Tan(0.707 * Math.PI / n);
    double b = (1 - t) / (1 + t);
    double gain = 1 / ((1 + t) * (1 + t));
    var kernel = new double[x.Length];
    for (int j = 0; j < kernel.Length; ++j)
        kernel[j] = gain * (j + 1) * Math.Pow(b, j);
    var y = new double[x.Length];
    for (int i = 2; i < x.Length; ++i)
    {
        double sum = 0, correction = 0;
        for (int k = 2; k <= i; ++k)
        {
            double diff = (x[k] - x[k - 1]) - (x[k - 1] - x[k - 2]);
            double add = diff * kernel[i - k] - correction;
            double temp = sum + add;
            correction = (temp - sum) - add;
            sum = temp;
        }
        y[i] = sum;
    }
    return y;
}

Check(hp.Period == 48, "Default");
foreach (int n in new[] { int.MinValue, -1, 0, 1 })
{
    hp.Period = n;
    try { hp.Execute(new double[1]); throw new Exception("Invalid length"); }
    catch (ArgumentOutOfRangeException) { ++checks; }
}
double[] x = Enumerable.Range(0, 512).Select(i =>
    i < 80 ? 17.5 : i < 250 ? 103.5 + 6 * Math.Sin(i * .49) + 10 * Math.Cos(.11 * i) :
    i < 351 ? 0 : (i % 7 - 3) * .125 + Math.Sin(i * .017)).ToArray();
foreach (int n in new[] { 2, 3, 4, 5, 10, 47, 48, 49, 100, 199, 200, 201, 5000, int.MaxValue })
{
    hp.Period = decycler.Period = n;
    var y = hp.Execute(x);
    var expected = Convolve(x,n);
    var trend = decycler.Execute(x);
    Check(y.Count == x.Length, "Size");
    for (int i = 0; i < x.Length; ++i)
    {
        double error = Math.Abs(y[i] - expected[i]);
        maxError = Math.Max(maxError, error);
        Check(error < 1e-8, $"Convolution {n} {i} {error}");
        double difference = Math.Abs(trend[i] + y[i] - x[i]);
        maxComplement = Math.Max(maxComplement, difference);
        Check(difference < 1e-11, "Complement");
    }
    foreach (int count in new[] { 0, 1, 2, 3, 16, 200, 511 })
        Check(hp.Execute(x[..count]).SequenceEqual(y.Take(count)), "Append");
    foreach (double value in new[] { 0d, 1.0, double.MaxValue, -1e308, 1e308, 1e-250 })
        Check(hp.Execute(Enumerable.Repeat(value,100).ToArray()).All(z => z == 0), "Constant");
    Check(hp.Execute(Enumerable.Range(0,300).Select(i => 12 + i * .125).ToArray()).All(z => z == 0), "Ramp");
    Check(hp.Execute([0,1,1]).Last() < 0 && hp.Execute([0,0,1]).Last() > 0, "Sign");
    Check(hp.Execute([1,1,Math.BitIncrement(1)]).Last() > 0 && hp.Execute([1,1,Math.BitDecrement(1)]).Last() < 0, "ULP");
    Check(hp.Execute([double.NaN, 1, 2, 3, double.NaN, 5]).SequenceEqual(hp.Execute([0,1,2,3,0,5])), "Missing");
    var large = hp.Execute([1e308, 1e308, 1.1e308, 1e308, 1.1e308]);
    var small = hp.Execute([1,1,1.1,1,1.1]);
    Check(large.Zip(small).All(v=>Math.Abs(v.First/1e308-v.Second)<1e-14), "Overflow");
}
hp.Period = 48;
Check(Math.Abs(hp.Execute([100,100,101])[2] - .9134451794894659) < 1e-15, "Step");
double Gain(int length)
{
    var wave = Enumerable.Range(0, 9600).Select(i => Math.Sin(2 * Math.PI * i / length)).ToArray();
    var y = hp.Execute(wave);
    return Math.Sqrt(y.Skip(4800).Sum(v=>v*v) / wave.Skip(4800).Sum(v=>v*v));
}
var fast = Gain(8);
var slow = Gain(192);
Check(fast > .95 && fast < 1 && slow < .12 && slow > 0, "Response");
Console.WriteLine($"HighPass passed {checks} checks. Error {maxError:G6}, complement {maxComplement:G6}, gains {fast:G9} and {slow:G9}.");
