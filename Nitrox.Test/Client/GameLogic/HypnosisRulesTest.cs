using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class HypnosisRulesTest
{
    private const string PLAYER_B = "00000000-0000-0000-0000-00000000000b";
    private const string PLAYER_C = "00000000-0000-0000-0000-00000000000c";

    [TestMethod]
    [DataRow(null, PLAYER_B, false, true)]
    // Evaluate clears the target before StopPerform: the end is told on that first clearing
    [DataRow(PLAYER_B, null, true, false)]
    [DataRow(null, null, false, false)]
    [DataRow(PLAYER_B, PLAYER_B, false, false)]
    [DataRow(PLAYER_B, PLAYER_C, true, true)]
    public void EachPlayerIsToldOnceThatItsHypnosisStartsAndEnds(string? hypnotizedBefore, string? targetNow, bool end, bool start)
    {
        NitroxId? before = hypnotizedBefore == null ? null : new NitroxId(hypnotizedBefore);
        NitroxId? now = targetNow == null ? null : new NitroxId(targetNow);

        HypnosisRules.Messages(before, now).Should().Be((end, start));
    }
}
