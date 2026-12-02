using Nitrox.Model.Core;

namespace NitroxClient.GameLogic;

/// <summary>
///     The server tells a player its docking was refused by an undocking end about that player's own session; every other
///     undocking reaches only the other players.
/// </summary>
[TestClass]
public sealed class VehiclesTest
{
    private static readonly SessionId OWN = (ushort)3;
    private static readonly SessionId OTHER = (ushort)4;

    [TestMethod]
    public void AnUndockingEndAboutThisPlayersOwnSessionIsARefusedDocking()
    {
        Vehicles.IsRefusedDocking(OWN, OWN, undockingStart: false).Should().BeTrue();
    }

    [TestMethod]
    public void AnotherPlayersUndockingEndIsNotARefusedDocking()
    {
        Vehicles.IsRefusedDocking(OTHER, OWN, undockingStart: false).Should().BeFalse();
    }

    [TestMethod]
    public void AnUndockingStartIsNeverARefusedDocking()
    {
        Vehicles.IsRefusedDocking(OWN, OWN, undockingStart: true).Should().BeFalse();
    }
}
