using TSLabIndicators;

int checks = 0;
void Check(bool ok)
{
    if (!ok) throw new Exception($"Failure at {checks + 1}");
    checks++;
}
void Reject(Action a)
{
    try { a(); } catch (ArgumentOutOfRangeException) { checks++; return; }
    throw new Exception("Invalid setting was accepted");
}

static double[] Run(double[] prices, int n = 10, double dev = 2, double risk = 1, int mode = 0) =>
    new BollingerBandStop { BBPeriod = n, StdDeviation = dev, MoneyRisk = risk, Output = mode }
        .Execute(prices).ToArray();

Check(Run([]).Length == 0);
foreach (double price in new[] { -100d, 0, 100, 1e12, 0.1 })
    Check(Run(Enumerable.Repeat(price, 100).ToArray()).All(y => y == 0));

double[] flat = Enumerable.Repeat(100d, 10).ToArray();
double[] drop = [.. flat, 80, 80, 80, 100, 125];
Check(Run(flat).All(y => y == 0));
Check(Run(drop, mode: 1)[10] == 0);
Check(Run(drop, mode: 2)[10] == 100);
Check(Run(drop)[11] == 100);
Check(Run([.. flat, 120], mode: 1)[10] == 100);
Check(Run([.. flat, 120], mode: 2)[10] == 0);
Check(Run([.. flat, 100, 100, 100]).All(v => v == 0));
Check(Run([.. flat, 120, 100, 99], mode: 1)[11] == 100);
Check(Run([.. flat, 120, 100, 99], mode: 2)[12] > 100);
Check(Run([.. flat, double.NaN, .. flat, 80])[21] == 100);
Check(double.IsNaN(Run([.. flat, double.PositiveInfinity])[10]));
Check(Run([.. flat, double.NaN, .. flat]).Skip(11).All(v => v == 0));
Reject(() => Run(flat, n: 0));
Reject(() => Run(flat, mode: 3));
Reject(() => Run(flat, dev: double.NaN));
Reject(() => Run(flat, dev: 0));
Reject(() => Run(flat, risk: 0.0999999));
Reject(() => Run(flat, risk: 3.000001));
Reject(() => Run(flat, risk: double.PositiveInfinity));

// Each window has mean p and population deviation d. A single machine
// step past p +/- 2d must trigger the first change, but a touch must not.
foreach (var (p,d) in new[] { (100d,1d), (1e13,0.125), (0.25,0.015625), (-100d,1d), (Math.ScaleB(1,800),Math.ScaleB(1,795)),
        (Math.ScaleB(1,-800),Math.ScaleB(1,-805)) })
{
    double[] a = Enumerable.Range(0, 10).Select(i => p + (i % 2 == 0 ? d : -d)).ToArray();
    foreach (var s in new[]{1,-1})
    {
        double edge = p + s*2*d;
        foreach (var v in new[]{Math.BitDecrement(edge),edge,Math.BitIncrement(edge)})
        {
            double[] probe = [..a,v];
            bool outside = s*(v-edge)>0;
            Check((Run(probe,mode:s==1?1:2)[10]!=0)==outside);
            Check(Run(probe,mode:s==1?2:1)[10]==0);
        }
    }
}

// Exercise the entire control grid in both directions. Values between
// ticks still affect the offset, but never the choice of direction.
var rng = new Random(262);
var bars = Enumerable.Range(0, 401).Select(i=>1000d + 40*Math.Sin(i/5d) + rng.NextDouble()*4).ToArray();
double knob=1;
for (int i=10;i>=1;i--,knob-=0.1) Check(Run(bars,risk:knob).SequenceEqual(Run(bars,risk:i/10d)));
knob=.1;
for (int i=1;i<=30;i++,knob+=0.1) Check(Run(bars,risk:knob).SequenceEqual(Run(bars,risk:i/10d)));
knob=3;
for (int i=30;i>=1;i--,knob-=0.1) Check(Run(bars,risk:knob).SequenceEqual(Run(bars,risk:i/10d)));
Check(!Run(bars,risk:.95).SequenceEqual(Run(bars,risk:1)));
foreach (int n in new[]{10,20,40})
foreach (double dev in new[]{1d,2d,5d})
{
    var reference = Run(bars,n,dev,1,1);
    foreach (double risk in new[]{0.1,0.95,1,1.1,3})
    {
        var up=Run(bars,n,dev,risk,1);
        var down=Run(bars,n,dev,risk,2);
        var both=Run(bars,n,dev,risk);
        for(int i=0;i<bars.Length;i++)
        {
            Check(up[i]==0 || down[i]==0);
            Check(up[i]+down[i]==both[i]);
            Check((reference[i]==0)==(up[i]==0));
            if (i<n) Check(both[i]==0);
            if (i>0 && up[i]!=0 && up[i-1]!=0) Check(up[i]>=up[i-1]);
            if (i>0 && down[i]!=0 && down[i-1]!=0) Check(down[i]<=down[i-1]);
        }
        foreach (int length in new[]{1,9,10,11,19,20,21,40,41,201,400})
            Check(Run(bars[..length],n,dev,risk).SequenceEqual(both.Take(length)));
    }
}
Console.WriteLine($"Bollinger Band Stop: {checks} checks passed.");
