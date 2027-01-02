using TSLabIndicators;

var filter = new EhlersModifiedOptimumEllipticFilter();
int checks = 0;
double maxError = 0;
void Check(bool ok, string why)
{
    if (!ok) throw new Exception(why);
    checks++;
}
try { filter.Execute(null!); throw new Exception("Null"); }
catch (ArgumentNullException) { checks++; }
Check(filter.Execute([]).Count == 0,"Empty");
foreach(double level in new double[]{0,1,-1,100,81930,.125,1e-260,double.Epsilon,double.MaxValue,-double.MaxValue})
    Check(filter.Execute(Enumerable.Repeat(level,1500).ToArray()).All(y=>y==level),"Constant");
static double[] Expected(double[] x)
{
    var y=Array.ConvertAll(x,v=>(decimal)v);
    for(int i=6; i<x.Length; ++i)
    {
        // Expand the three compensated inputs into four ordinary price terms.
        y[i]=(.27570m*(decimal)x[i]-.13645m*(decimal)x[i-1]
            +.27500m*(decimal)x[i-2]-.13785m*(decimal)x[i-3])
            +1.21030m*y[i-1]-.48670m*y[i-2];
    }
    return Array.ConvertAll(y,z=>(double)z);
}
void Verify(double[] input)
{
    var copy=(double[])input.Clone();
    var y=filter.Execute(input);
    var expected=Expected(copy);
    Check(copy.SequenceEqual(input) && y.Count==input.Length,"Input");
    for(int j=0;j<input.Length;j++)
    {
        double error=Math.Abs(y[j]-expected[j]);
        maxError=Math.Max(maxError,error);
        Check(error<=2e-10,$"At {j} error {error}");
    }
    foreach(int count in new[]{1,2,3,4,5,6,7,8,9,10,50,100,125,186,299})
        Check(filter.Execute(input.Take(count).ToArray()).SequenceEqual(y.Take(count)), "Future");
}
double[] impulse=[0,0,0,0,0,0,1,0,0,0,0,0,0];
Check(filter.Execute(impulse)[6]==.2757,"Impulse");
Verify(impulse);
Verify([1,2,3,4,5,6,7,8,9,10,11,12,13]);
Verify([10,10,10,10,10,10,11,11,11,11,11,11,11]);
var random = new Random(456);
for (int i=0;i<32;++i)
    Verify(Enumerable.Range(0,3072).Select(j=>random.Next(-700000,700001)/8.0).ToArray());
var prices=Enumerable.Range(0,10000).Select(i=>81900d+((i*73)%171)).ToArray();
Verify(prices);
var first=filter.Execute(prices);
foreach (double gap in new[]{double.NaN,double.NegativeInfinity,double.PositiveInfinity})
{
    var q=filter.Execute([..prices, gap, ..prices]);
    Check(double.IsNaN(q[prices.Length]) && q.Skip(prices.Length+1).SequenceEqual(first),"Restart");
}
double[] large=[1,-1,1,-1,1,-1,.1,.4,.5,.5,.25,.125,0,-1,.5];
var normal=filter.Execute(large);
foreach (int power in new[]{-970,-400,400,1020})
{
    var y=filter.Execute(large.Select(price=>Math.ScaleB(price,power)).ToArray());
    Check(normal.SequenceEqual(y.Select(v=>Math.ScaleB(v,-power))),"Scaled");
}
var max=double.MaxValue;
var yMax=filter.Execute([max,-max,max,-max,max,-max,max,-max,max,-max]);
// The exact result at index 7 is -1.3936816 times MaxValue.
Check(double.IsNegativeInfinity(yMax[7]),"True overflow");
double[] extreme = [1,-1,1,-1,1,-1,1,-1,1,-1];
var ratios = Expected(extreme);
for(int i=6;i<ratios.Length;++i)
    if(i!=7) Check(Math.Abs(yMax[i]/max-ratios[i])<2e-15,"Extreme recovery");
var tail=filter.Execute([0,0,0,0,0,0,max,max,max,max,max,..new double[250]]);
Check(double.IsFinite(tail.Last()),"Internal state");
Console.WriteLine($"MOEF passed {checks} checks. Maximum absolute error {maxError:G6}.");
