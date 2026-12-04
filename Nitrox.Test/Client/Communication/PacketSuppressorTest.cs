using Nitrox.Model.Subnautica.Packets;

namespace NitroxClient.Communication;

[TestClass]
public class PacketSuppressorTest
{
    [TestMethod]
    public void SingleSuppress()
    {
        Assert.IsFalse(PacketSuppressor<BedEnter>.IsSuppressed);
        Assert.IsFalse(PacketSuppressor<FMODAssetPacket>.IsSuppressed);

        using (PacketSuppressor<BedEnter>.Suppress())
        {
            Assert.IsTrue(PacketSuppressor<BedEnter>.IsSuppressed);
            Assert.IsFalse(PacketSuppressor<FMODAssetPacket>.IsSuppressed);
        }

        Assert.IsFalse(PacketSuppressor<BedEnter>.IsSuppressed);
        Assert.IsFalse(PacketSuppressor<FMODAssetPacket>.IsSuppressed);
    }

    [TestMethod]
    public void MultipleSuppress()
    {
        Assert.IsFalse(PacketSuppressor<BedEnter>.IsSuppressed);
        Assert.IsFalse(PacketSuppressor<FMODAssetPacket>.IsSuppressed);
        Assert.IsFalse(PacketSuppressor<FMODEventInstancePacket>.IsSuppressed);
        Assert.IsFalse(PacketSuppressor<FMODCustomEmitterPacket>.IsSuppressed);
        Assert.IsFalse(PacketSuppressor<FootstepPacket>.IsSuppressed);
        Assert.IsFalse(PacketSuppressor<FMODStudioEmitterPacket>.IsSuppressed);

        using (PacketSuppressor<FMODAssetPacket, FMODEventInstancePacket, FMODCustomEmitterPacket, FootstepPacket, FMODStudioEmitterPacket>.Suppress())
        {
            Assert.IsFalse(PacketSuppressor<BedEnter>.IsSuppressed);

            Assert.IsTrue(PacketSuppressor<FMODAssetPacket>.IsSuppressed);
            Assert.IsTrue(PacketSuppressor<FMODEventInstancePacket>.IsSuppressed);
            Assert.IsTrue(PacketSuppressor<FMODCustomEmitterPacket>.IsSuppressed);
            Assert.IsTrue(PacketSuppressor<FootstepPacket>.IsSuppressed);
            Assert.IsTrue(PacketSuppressor<FMODStudioEmitterPacket>.IsSuppressed);
        }

        Assert.IsFalse(PacketSuppressor<BedEnter>.IsSuppressed);
        Assert.IsFalse(PacketSuppressor<FMODAssetPacket>.IsSuppressed);
        Assert.IsFalse(PacketSuppressor<FMODEventInstancePacket>.IsSuppressed);
        Assert.IsFalse(PacketSuppressor<FMODCustomEmitterPacket>.IsSuppressed);
        Assert.IsFalse(PacketSuppressor<FootstepPacket>.IsSuppressed);
        Assert.IsFalse(PacketSuppressor<FMODStudioEmitterPacket>.IsSuppressed);
    }

    [TestMethod]
    public void NestedSuppress()
    {
        Assert.IsFalse(PacketSuppressor<BedEnter>.IsSuppressed);

        using (PacketSuppressor<BedEnter>.Suppress())
        {
            Assert.IsTrue(PacketSuppressor<BedEnter>.IsSuppressed);

            using (PacketSuppressor<BedEnter>.Suppress())
            {
                Assert.IsTrue(PacketSuppressor<BedEnter>.IsSuppressed);
            }

            Assert.IsTrue(PacketSuppressor<BedEnter>.IsSuppressed);
        }

        Assert.IsFalse(PacketSuppressor<BedEnter>.IsSuppressed);
    }

    [TestMethod]
    public void LiftInsideNestedSuppress()
    {
        using (PacketSuppressor<BedEnter>.Suppress())
        using (PacketSuppressor<BedEnter>.Suppress())
        {
            using (PacketSuppressor<BedEnter>.Lift())
            {
                Assert.IsFalse(PacketSuppressor<BedEnter>.IsSuppressed);

                using (PacketSuppressor<BedEnter>.Suppress())
                {
                    Assert.IsTrue(PacketSuppressor<BedEnter>.IsSuppressed);
                }

                Assert.IsFalse(PacketSuppressor<BedEnter>.IsSuppressed);
            }

            Assert.IsTrue(PacketSuppressor<BedEnter>.IsSuppressed);
        }

        Assert.IsFalse(PacketSuppressor<BedEnter>.IsSuppressed);
    }
}
