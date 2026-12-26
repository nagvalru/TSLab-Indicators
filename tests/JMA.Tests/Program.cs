using TSLabIndicators;

static void Require(bool ok, string error)
{
    if (!ok) throw new InvalidOperationException(error);
}
static void Near(double a, double b, double tolerance = 1e-9)
    => Require(Math.Abs(a-b) <= tolerance, $"Expected {b:R}, got {a:R}");

var block = new JMA();
Require(block.Length == 7 && block.Phase == 0, "defaults");
var x = Enumerable.Range(0,600).Select(i=>100d + i%17 - i%7 + (i>=175 ? 12 : 0)).ToArray();
var copy = x.ToArray();
var result = block.Execute(x);
Require(copy.SequenceEqual(x), "input mutated");
Require(result.Take(67).SequenceEqual(x.Take(67)), "warm-up");
Require(result[67]!=x[67], "smoothing did not start");
var changed = x.ToArray();
changed[113]+=10;
var revised = block.Execute(changed);
Require(result.Take(113).SequenceEqual(revised.Take(113)), "future price used");
Require(revised[113]!=result[113] && revised[114]!=result[114], "correction");
Require(result.SequenceEqual(block.Execute(x)), "revert");
int[] at = [60,67,110,140,249,599];
// Golden values from the original algorithm at the two phase endpoints and zero.
// Interior phases use real division and are checked by interpolation below.
foreach(var (n,phase,expected) in new (int,int,double[])[]{
    (0, -100, [105, 112, 103, 103.9999999992125, 119, 112]),
    (0, 0, [105, 112, 103, 103.9999999995275, 119, 112]),
    (0, 100, [105, 112, 103, 103.9999999998425, 119, 112]),
    (7, -100, [105, 112.0659193384513, 103.02035021730029, 100.2322130294774, 118.84770376946749, 112.0007854920695]),
    (7, 0, [105, 112.0659193384513, 103.09825089349694, 100.27644280984971, 119.23083809383252, 111.64519760254468]),
    (7, 100, [105, 112.0659193384513, 103.1761515696936, 100.32067259022202, 119.61397241819756, 111.28960971301987]),
    (50, -100, [105, 112, 103.08884652721834, 104.88471475514496, 115.36210780473824, 117.1720194451742]),
    (50, 0, [105, 112, 103.08884652721834, 104.80986995916949, 115.23305640009117, 117.23233531470507]),
    (50, 100, [105, 112, 103.08884652721834, 104.73502516319402, 115.10400499544411, 117.29265118423592]),
    (80, -100, [105, 112, 103, 96.96345065811313, 116.31362225750648, 117.7713117104597]),
    (80, 0, [105, 112, 103, 96.9780545966934, 116.56035594542853, 117.9837858040609]),
    (80, 100, [105, 112, 103, 96.99265853527368, 116.80708963335056, 118.1962598976621]),
})
{
    var y = new JMA{Length=n,Phase=phase}.Execute(x);
    for(int k=0;k<at.Length;k++) Near(y[at[k]],expected[k]);
}
var impulse=Enumerable.Range(0,600).Select(i=>i==172?1d:0d).ToArray();
foreach(int n in new[]{0,1,2,7,10,20,50,80})
{
    var h = new JMA{Length=n,Phase=100};
    var plus = h.Execute(x);
    var minus = new JMA{Length=n,Phase=-100}.Execute(x);
    Require(plus.Take(n+60).SequenceEqual(x.Take(n+60)),"first bars");
    Require(h.Execute(impulse).Take(172).All(z=>z==0),"premature reaction");
    Require(h.Execute(impulse)[172]>0,"missing impulse");
    foreach(int phase in new[]{-99,-75,-50,-25,0,25,50,75,99})
    {
        var y = new JMA{Length=n,Phase=phase}.Execute(x);
        for(int i=0;i<x.Length;i++)
            Near(y[i], minus[i] + (plus[i]-minus[i]) * ((phase+100)/200d));
        if (n==7) Require(y[500] != plus[500] && y[500] != minus[500], "phase truncated");
    }
    foreach(int count in Enumerable.Range(0,160).Concat(new[]{174,175,176,220,425,599,600}))
        Require(h.Execute(x[..count]).SequenceEqual(plus.Take(count)),"history changed");
    var flat=h.Execute(Enumerable.Repeat(50_000d,600).ToArray());
    foreach(double v in flat) Near(v,50_000,1e-8);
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
Require(new JMA{Length=-1,Phase=-123}.Execute(x).SequenceEqual(
    new JMA{Length=0,Phase=-100}.Execute(x)), "lower bound");
Require(new JMA{Length=81,Phase=123}.Execute(x).SequenceEqual(
    new JMA{Length=80,Phase=100}.Execute(x)), "upper bound");
Console.WriteLine("OK JMA, 72 reference points, interpolation, boundaries, impulse, corrections, gaps and prefixes");
