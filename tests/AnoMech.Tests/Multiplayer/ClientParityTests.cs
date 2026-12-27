namespace AnoMech.Tests;

public class ClientParityTests
{
    [TestCase("eobj_spawn 2014529 Position=(-12.34,0.00,-1.98)", "eobj_spawn 2014529 Position=(-12.35,0.00,-1.98)", ExpectedResult = true)]
    [TestCase("eobj_spawn 2014529 Position=(-12.34,0.00,-1.98)", "eobj_spawn 2014529 Position=(-12.36,0.00,-1.98)", ExpectedResult = false)]
    [TestCase("eobj_spawn 2014529 Position=(-12.34,0.00,-1.98)", "eobj_spawn 2014530 Position=(-12.34,0.00,-1.98)", ExpectedResult = false)]
    public bool OnlyALastDigitRoundsApart(string host, string peer) => ClientParity.SameButForRounding(host, peer);
}
