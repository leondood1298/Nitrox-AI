using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

/// <summary>
///     How long a game's word that it cannot simulate a vehicle counts.
/// </summary>
[TestClass]
public sealed class SimulationRefusalsTest
{
    private static readonly NitroxId vehicleId = new();
    private static readonly NitroxVector3 playerPlace = new(0f, -5f, 0f);
    private static readonly NitroxVector3 vehiclePlace = new(0f, -60f, 0f);

    [TestMethod]
    public void RefusalHoldsWhileNeitherThePlayerNorTheVehicleHasMovedTheThreshold()
    {
        SimulationRefusals refusals = new();
        refusals.Refuse(vehicleId, playerPlace, vehiclePlace);
        float under = EntitySimulation.MOVED_THRESHOLD - 1f;

        Assert.IsTrue(refusals.HasRefused(vehicleId, playerPlace + new NitroxVector3(under, under, -under), vehiclePlace + new NitroxVector3(0f, -under, 0f)));
        Assert.IsFalse(refusals.HasRefused(new NitroxId(), playerPlace, vehiclePlace));
    }

    [TestMethod]
    public void RefusalIsForgottenOnceThePlayerHasMoved()
    {
        SimulationRefusals refusals = new();
        refusals.Refuse(vehicleId, playerPlace, vehiclePlace);

        Assert.IsFalse(refusals.HasRefused(vehicleId, playerPlace + new NitroxVector3(0f, -EntitySimulation.MOVED_THRESHOLD, 0f), vehiclePlace));
        Assert.IsFalse(refusals.Contains(vehicleId));
    }

    [TestMethod]
    public void RefusalIsForgottenOnceTheVehicleHasMoved()
    {
        SimulationRefusals refusals = new();
        refusals.Refuse(vehicleId, playerPlace, vehiclePlace);

        Assert.IsFalse(refusals.HasRefused(vehicleId, playerPlace, vehiclePlace + new NitroxVector3(EntitySimulation.MOVED_THRESHOLD, 0f, 0f)));
        Assert.IsFalse(refusals.Contains(vehicleId));
    }

    [TestMethod]
    public void ClearForgetsEverything()
    {
        SimulationRefusals refusals = new();
        refusals.Refuse(vehicleId, playerPlace, vehiclePlace);

        refusals.Clear();

        Assert.IsFalse(refusals.HasRefused(vehicleId, playerPlace, vehiclePlace));
    }
}
