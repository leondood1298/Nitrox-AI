using Nitrox.Model.DataStructures;

namespace NitroxClient.GameLogic;

/// <summary>
///     A battery taken out of a slot is sent once, as an inventory item; its arrival in the inventory right after is not
///     sent again as a move.
/// </summary>
[TestClass]
public sealed class RecreatedInventoryItemsTest
{
    private readonly NitroxId cell = new();
    private readonly NitroxId player = new();

    [TestMethod]
    public void TheArrivalOfAnItemJustSentToThatOwnerIsTheSameMove()
    {
        RecreatedInventoryItems items = new();
        items.Remember(cell, player);

        items.TakeArrival(cell, player).Should().BeTrue();
    }

    [TestMethod]
    public void OnlyTheFirstArrivalIsTheSameMove()
    {
        RecreatedInventoryItems items = new();
        items.Remember(cell, player);
        items.TakeArrival(cell, player);

        items.TakeArrival(cell, player).Should().BeFalse();
    }

    [TestMethod]
    public void AnArrivalInAnotherContainerIsAMoveOfItsOwn()
    {
        RecreatedInventoryItems items = new();
        items.Remember(cell, player);

        items.TakeArrival(cell, new NitroxId()).Should().BeFalse();
    }

    [TestMethod]
    public void AnotherItemsArrivalIsAMoveOfItsOwn()
    {
        RecreatedInventoryItems items = new();
        items.Remember(cell, player);

        items.TakeArrival(new NitroxId(), player).Should().BeFalse();
    }

    [TestMethod]
    public void NothingRememberedMeansEveryArrivalIsAMove()
    {
        new RecreatedInventoryItems().TakeArrival(cell, player).Should().BeFalse();
    }
}
