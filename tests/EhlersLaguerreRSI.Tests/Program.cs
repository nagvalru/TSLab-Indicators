using TSLabIndicators;

int checks = 0;
double maxError = 0;
void Check(bool ok, string why)
{
    if (!ok) throw new Exception(why);
    checks++;
}
var block = new EhlersLaguerreRSI();
Check(block.Gamma == .8 && block.PreSmooth == 0 && block.PostSmooth == 0 && !block.Percent && !block.HoldPrevious, "Defaults");
foreach (var bad in new (double g, int pre, int post)[]{(-.01,0,0),(1.01,0,0),(double.NaN,0,0),(double.PositiveInfinity,0,0),(.5,21,0),(.5,0,21),(.8,-1,0),(.8,0,-1)})
{
    try { new EhlersLaguerreRSI { Gamma = bad.g, PreSmooth = bad.pre, PostSmooth = bad.post }.Execute([]); throw new Exception("Accepted"); }
    catch (ArgumentOutOfRangeException) { checks++; }
}
try { block.Execute(null!); throw new Exception("Null"); }
catch (ArgumentNullException) { checks++; }
static IList<double> Filter(IList<double> data, int n) => n == 0 ? data : new JMA {Length = n, Phase = 100}.Execute(data);
static IList<double> Reference(IList<double> source, EhlersLaguerreRSI x)
{
    var data = Filter(source, x.PreSmooth);
    var values = new double[data.Count];
    decimal g = (decimal)x.Gamma;
    decimal[] last = Enumerable.Repeat((decimal)data[0],4).ToArray();
    decimal r = x.HoldPrevious ? 0m : .5m;
    for (int i = 0; i < values.Length; ++i)
    {
        decimal up = 0, down = 0;
        var state = new decimal[4];
        state[0] = (1-g)*(decimal)data[i]+g*last[0];
        for (int j = 1; j < 4; ++j)
        {
            state[j] = last[j-1] + g*(last[j] - state[j-1]);
            decimal d = state[j-1] - state[j];
            if (d > 0) up += d;
            else down -= d;
        }
        last = state;
        if (up+down != 0) r = up/(up+down);
        else if (!x.HoldPrevious) r = .5m;
        values[i] = (double)r * (x.Percent ? 100 : 1);
    }
    return Filter(values,x.PostSmooth);
}
var prices = Enumerable.Range(0,320).Select(i=> (double)(100+(i*17%11)+(i*53%29))).ToArray();
foreach (double g in new double[]{0,.1,.2,.3,.4,.5,.6,.7,.8,.9,1,.375})
foreach (var (pre,post) in new[]{(0,0),(1,1),(3,0),(0,5),(5,5),(20,20),(9,2)})
foreach (bool hold in new[]{false,true})
foreach (bool pct in new[]{false,true})
{
    var x = new EhlersLaguerreRSI{Gamma = g, PreSmooth = pre, PostSmooth = post, HoldPrevious = hold, Percent = pct};
    Check(x.Execute([]).Count == 0,"Empty");
    var actual = x.Execute(prices);
    var expected = Reference(prices,x);
    for (int i = 0; i < actual.Count; i++)
    {
        double err = Math.Abs(actual[i] - expected[i]);
        maxError = Math.Max(maxError,err);
        Check(err < 1e-8,$"Error {g} {pre} {post} {i} {err} {actual[i]} {expected[i]}");
    }
    foreach (int i in new[]{1,2,20,60,61,65,66,79,80,81,172,297})
        Check(x.Execute(prices[..i]).SequenceEqual(actual.Take(i)), "Look ahead");
    Check(x.Execute([..prices, double.NaN, ..prices]).Skip(prices.Length+1).SequenceEqual(actual),"Restart");
}
var gap = block.Execute([1,2,double.NaN,5,double.NegativeInfinity,8]);
Check(double.IsNaN(gap[2]) && double.IsNaN(gap[4]) && gap[3]==.5 && gap[5]==.5,"Gaps");
Check(block.Execute(Enumerable.Repeat(50d,2000).ToArray()).All(x=>x==.5),"Flat");
Check(block.Execute([10,20,10]).SequenceEqual(block.Execute([5,15,5])),"Offset");
var basic = new EhlersLaguerreRSI{ Gamma = 0 };
foreach(double v in new[]{1,1e-14,double.Epsilon,double.MaxValue})
{
    Check(basic.Execute([0,v,v,v,v]).SequenceEqual(new[]{.5,1d,1d,1d,.5}),"Zero movement");
    Check(basic.Execute([0,-v,-v,-v,-v]).SequenceEqual(new[]{.5,0d,0d,0d,.5}),"Negative");
}
Check(basic.Execute([1,Math.BitIncrement(1d)])[1]==1 && basic.Execute([1,Math.BitDecrement(1d)])[1]==0,"Neighbours");
Check(basic.Execute([double.MaxValue, -double.MaxValue])[1] == 0,"Overflow");
var keep = new EhlersLaguerreRSI{Gamma=0,HoldPrevious=true,Percent=true};
Check(keep.Execute([0,1,1,1,1]).SequenceEqual(new double[]{0,100,100,100,100}),"Hold");
var longRun = block.Execute([0,10,..Enumerable.Repeat(10d,12000)]);
Check(longRun.All(x=>double.IsFinite(x)&&x>=0&&x<=1) && longRun.Last()==1,"Long run");
var steps = new EhlersLaguerreRSI();
foreach (int dir in new[]{-1,1,-1})
{
    int end = dir == 1 ? 10 : steps.Gamma == .8 ? 0 : 8;
    int start = (int)Math.Round(steps.Gamma*10);
    for(int j=start; j!=end; j+=dir)
    {
        steps.Gamma+=dir*.1;
        Check(steps.Execute(prices).SequenceEqual(new EhlersLaguerreRSI{Gamma=(j+dir)/10d}.Execute(prices)),"Gamma tick");
    }
}
Check(!new EhlersLaguerreRSI{Gamma=.85}.Execute(prices).SequenceEqual(block.Execute(prices)),"Off-grid");
Console.WriteLine($"Laguerre RSI passed {checks} checks. Maximum absolute error {maxError:G6}.");
