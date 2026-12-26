using TSLabIndicators;

static void Require(bool ok, string error)
{
    if (!ok) throw new InvalidOperationException(error);
}
static void Near(double a, double b, double tolerance = 1e-9)
    => Require(Math.Abs(a-b) <= tolerance, $"Expected {b:R}, got {a:R}");

var block = new JFatl();
Require(block.Length == 5 && block.Phase == 100, "defaults");
var x = Enumerable.Range(0,600).Select(i=>100d + i%17 - i%7 + (i>=175 ? 12 : 0)).ToArray();
var copy = x.ToArray();
var fatl = new FastAdaptiveTrendLine().Execute(x);
var result = block.Execute(x);
Require(copy.SequenceEqual(x), "input mutated");
Require(result.Take(39).SequenceEqual(x.Take(39)), "no backfill");
Require(result.Take(65).SequenceEqual(fatl.Take(65)), "FATL warm-up");
Require(result[65]!=fatl[65], "smoothing did not start");
var changed = x.ToArray();
changed[38]+=10;
var revised = block.Execute(changed);
Require(result.Take(38).SequenceEqual(revised.Take(38)), "future price used");
Require(revised[38]==changed[38] && revised[100]!=result[100], "seed");

int[] at = [65,110,194,249,500,599];
// Golden readings from the original calculation after its 39-bar seed.
// Only the two endpoints and the neutral phase avoid integer truncation.
foreach(var (n,phase,expected) in new (int,int,double[])[]{
    (1, -100, [111.23045301254571, 105.67409404547207, 115.99726615453999, 119.54906166308291, 118.1626170786303, 109.84017464358695]),
    (1, 0, [111.23045301264743, 105.67409404548324, 115.99726615460402, 119.54906166304974, 118.16261707873817, 109.84017464359216]),
    (1, 100, [111.23045301274915, 105.67409404549441, 115.99726615466805, 119.54906166301657, 118.16261707884603, 109.84017464359738]),
    (5, -100, [110.4168297185429, 105.18077139399614, 113.86077356837431, 119.77559936630881, 115.66358969125473, 110.43540318446493]),
    (5, 0, [110.54819125620922, 105.54997186645258, 114.47785337356137, 120.2998900690837, 116.47142385069526, 109.75172118711866]),
    (5, 100, [110.67955279387553, 105.91917233890901, 115.09493317874842, 120.8241807718586, 117.2792580101358, 109.0680391897724]),
    (50, -100, [111.23045301280001, 105.60655160622488, 115.27985494028842, 115.64811005027825, 115.01740930029725, 117.91328154033079]),
    (50, 0, [111.23045301280001, 105.60793346635546, 115.69577125669446, 115.42948838399913, 114.62283673852414, 117.93827107164093]),
    (50, 100, [111.23045301280001, 105.60931532648603, 116.1116875731005, 115.21086671772, 114.22826417675104, 117.96326060295104]),
})
{
    var y = new JFatl{Length=n,Phase=phase}.Execute(x);
    for(int k=0;k<at.Length;k++) Near(y[at[k]],expected[k]);
}
foreach(int n in new[]{1,5,9,10,20,50})
{
    var h = new JFatl{Length=n};
    var plus = h.Execute(x);
    var minus = new JFatl{Length=n,Phase=-100}.Execute(x);
    foreach(int phase in new[]{-99,-50,0,10,50,90,99})
    {
        var y = new JFatl{Length=n,Phase=phase}.Execute(x);
        for(int i=0;i<x.Length;i++)
            Near(y[i], minus[i] + (plus[i]-minus[i]) * ((phase+100)/200d));
        if (n==5) Require(y[500] != plus[500] && y[500] != minus[500], "phase truncated");
    }
    foreach(int count in Enumerable.Range(0,130).Concat(new[]{174,175,176,220,425,599,600}))
        Require(h.Execute(x[..count]).SequenceEqual(plus.Take(count)),"history changed");
    var flat=h.Execute(Enumerable.Repeat(50_000d,600).ToArray());
    foreach(double v in flat) Near(v,50_000,1e-5);
    foreach(double missing in new[]{double.NaN,double.NegativeInfinity,double.PositiveInfinity})
    {
        var input=x.ToArray();
        input[239]=input[240]=missing;
        var y=h.Execute(input);
        Require(double.IsNaN(y[239]) && double.IsNaN(y[240]), "gap");
        Require(y.Take(239).SequenceEqual(plus.Take(239)), "gap changed earlier bars");
        Require(y.Skip(241).SequenceEqual(h.Execute(x[241..])), "restart");
    }
    Require(h.Execute(x).SequenceEqual(plus),"state leaked");
}
Require(new JFatl{Length=0,Phase=-123}.Execute(x).SequenceEqual(
    new JFatl{Length=1,Phase=-100}.Execute(x)), "lower bound");
Require(new JFatl{Length=51,Phase=123}.Execute(x).SequenceEqual(
    new JFatl{Length=50,Phase=100}.Execute(x)), "upper bound");
Console.WriteLine("OK JFatl, 54 reference points, phase interpolation, boundaries, gaps and prefixes");
