using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Helper;

namespace Nitrox.Test.Model.Subnautica;

[TestClass]
public sealed class SimulationWhitelistTest
{
    [TestMethod]
    [DataRow("Bleeder")]
    [DataRow("ReefbackBaby")]
    [DataRow("SkyrayNonRoosting")]
    [DataRow("Crash")]
    public void ServerSpawnedCreaturesAreSimulated(string techType)
    {
        WorldEntity creature = new(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One, new NitroxTechType(techType), 0, "creature", true, new NitroxId(), null);

        Assert.IsTrue(SimulationWhitelist.ShouldSimulateEntity(creature));
        Assert.IsTrue(SimulationWhitelist.ShouldSimulateEntityMovement(creature));
    }

    [TestMethod]
    public void RespawnersAreNotGivenInTheBackground()
    {
        // A client spawns a respawner only once it is due, and then asks for its lock itself
        CreatureRespawnEntity respawner = new(new NitroxTransform(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One), 0, "respawn", false, new NitroxId(),
                                              new NitroxTechType("None"), null, null, [], 100f, new NitroxTechType("Stalker"), []);

        Assert.IsFalse(SimulationWhitelist.ShouldSimulateEntity(respawner));
    }
}
