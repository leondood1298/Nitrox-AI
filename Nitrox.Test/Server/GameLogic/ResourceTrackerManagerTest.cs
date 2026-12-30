using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic;

namespace Nitrox.Test.Server.GameLogic;

[TestClass]
public class ResourceTrackerManagerTest
{
    [TestMethod]
    public void OnlyTheFirstReportOfAResourceIsNews()
    {
        ResourceTrackerManager manager = new();
        TrackedResource quartz = new(new NitroxId(), new NitroxTechType("Quartz"), new NitroxVector3(1f, -2f, 3f));

        manager.TryAdd(quartz).Should().BeTrue();
        manager.TryAdd(new TrackedResource(quartz.Id, quartz.TechType, NitroxVector3.Zero)).Should().BeFalse();
        manager.GetResources().Should().ContainSingle().Which.Should().BeSameAs(quartz);

        manager.Remove(quartz.Id).Should().BeTrue();
        manager.Remove(quartz.Id).Should().BeFalse();
        manager.GetResources().Should().BeEmpty();
    }
}
