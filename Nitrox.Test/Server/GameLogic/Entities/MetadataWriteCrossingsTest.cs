using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

[TestClass]
public sealed class MetadataWriteCrossingsTest
{
    private static readonly SessionId playerA = 1;
    private static readonly SessionId playerB = 2;

    private FakeTimeProvider time;
    private MetadataWriteCrossings crossings;

    [TestInitialize]
    public void Init()
    {
        time = new FakeTimeProvider();
        crossings = new MetadataWriteCrossings(time);
    }

    [TestMethod]
    public void AFirstChangeCrossedNothing()
    {
        Assert.IsFalse(crossings.Kept(new NitroxId(), playerA));
    }

    [TestMethod]
    public void AChangeRightAfterAnotherPlayersChangeOfTheSameEntityCrossedIt()
    {
        NitroxId beacon = new();
        crossings.Kept(beacon, playerB);
        time.Advance(TimeSpan.FromMilliseconds(50));

        Assert.IsTrue(crossings.Kept(beacon, playerA));
    }

    [TestMethod]
    public void ThePlayersOwnEarlierChangeIsNoCrossing()
    {
        NitroxId beacon = new();
        crossings.Kept(beacon, playerA);

        Assert.IsFalse(crossings.Kept(beacon, playerA));
    }

    [TestMethod]
    public void AnotherPlayersChangeLongAgoHadReachedTheSenderAlready()
    {
        NitroxId beacon = new();
        crossings.Kept(beacon, playerB);
        time.Advance(MetadataWriteCrossings.CROSSING_TIME);

        Assert.IsFalse(crossings.Kept(beacon, playerA));
    }

    [TestMethod]
    public void ChangesOfOtherEntitiesDoNotCross()
    {
        crossings.Kept(new NitroxId(), playerB);

        Assert.IsFalse(crossings.Kept(new NitroxId(), playerA));
    }

    private sealed class FakeTimeProvider : TimeProvider
    {
        private DateTimeOffset now = DateTimeOffset.UnixEpoch;

        public override DateTimeOffset GetUtcNow() => now;

        public void Advance(TimeSpan duration) => now += duration;
    }
}
