using NitroxClient.Communication;

namespace Nitrox.Test.Client.Communication;

[TestClass]
public sealed class ProcessedPacketTrailTest
{
    [TestMethod]
    public void OnlyThePacketsOfTheAskedFramesAreListed()
    {
        int frame = 3_000_000;
        ProcessedPacketTrail.Add(frame, "Early");
        ProcessedPacketTrail.Add(frame + 5, "PlayerStats");
        ProcessedPacketTrail.Add(frame + 6, "PlayerDeathEvent");

        List<string> listed = ProcessedPacketTrail.Since(frame + 5);
        listed.Should().ContainInOrder($"#{frame + 5} PlayerStats", $"#{frame + 6} PlayerDeathEvent");
        listed.Should().NotContain($"#{frame} Early");
    }

    [TestMethod]
    public void OnlyTheLastPacketsAreKept()
    {
        int frame = 2_000_000;
        for (int i = 0; i < ProcessedPacketTrail.CAPACITY + 10; i++)
        {
            ProcessedPacketTrail.Add(frame + i, "Packet");
        }

        List<string> kept = ProcessedPacketTrail.Since(0);
        kept.Should().HaveCountLessThanOrEqualTo(ProcessedPacketTrail.CAPACITY);
        kept.Should().NotContain($"#{frame + 9} Packet");
        kept.Should().Contain($"#{frame + ProcessedPacketTrail.CAPACITY + 9} Packet");
    }
}
