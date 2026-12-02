using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class RemoteHeldItemsTest
{
    private static readonly SessionId alice = 1;
    private static readonly SessionId bob = 2;

    [TestMethod]
    public void AnUpdateWaitingForItsItemIsStaleOnceANewerUpdateOfThatPlayerArrives()
    {
        RemoteHeldItems heldItems = new();

        long older = heldItems.Received(alice);
        long newer = heldItems.Received(alice);

        heldItems.IsNewest(alice, older).Should().BeFalse();
        heldItems.IsNewest(alice, newer).Should().BeTrue();
    }

    [TestMethod]
    public void AnotherPlayersUpdateDoesNotMakeAnUpdateStale()
    {
        RemoteHeldItems heldItems = new();

        long aliceUpdate = heldItems.Received(alice);
        heldItems.Received(bob);

        heldItems.IsNewest(alice, aliceUpdate).Should().BeTrue();
    }

    [TestMethod]
    public void ThePreviousItemIsTheOneThatSamePlayerHeld()
    {
        RemoteHeldItems heldItems = new();
        NitroxId aliceExtinguisher = new();
        NitroxId bobKnife = new();
        NitroxId aliceScanner = new();

        heldItems.Applied(alice, aliceExtinguisher).HasValue.Should().BeFalse();
        heldItems.Applied(bob, bobKnife).HasValue.Should().BeFalse();

        Optional<NitroxId> previous = heldItems.Applied(alice, aliceScanner);
        previous.HasValue.Should().BeTrue();
        previous.Value.Should().Be(aliceExtinguisher);
    }

    [TestMethod]
    public void APlayerWhoLeftHasNoNewestUpdateAndGivesBackWhatTheyHeld()
    {
        RemoteHeldItems heldItems = new();
        NitroxId extinguisher = new();
        heldItems.Applied(alice, extinguisher);
        long waiting = heldItems.Received(alice);

        Optional<NitroxId> held = heldItems.Forget(alice);

        held.HasValue.Should().BeTrue();
        held.Value.Should().Be(extinguisher);
        heldItems.IsNewest(alice, waiting).Should().BeFalse();
        heldItems.Applied(alice, new NitroxId()).HasValue.Should().BeFalse();
    }

    [TestMethod]
    public void AnUpdateOfAPlayerWhoLeftStaysStaleWhenTheirSessionIdIsGivenToSomeoneNew()
    {
        RemoteHeldItems heldItems = new();
        long waiting = heldItems.Received(alice);
        heldItems.Forget(alice);

        heldItems.Received(alice);

        heldItems.IsNewest(alice, waiting).Should().BeFalse();
    }
}
