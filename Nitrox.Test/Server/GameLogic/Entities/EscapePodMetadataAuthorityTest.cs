using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

[TestClass]
public sealed class EscapePodMetadataAuthorityTest
{
    [TestMethod]
    public void AcceptsIndependentPodAndRadioRepairs()
    {
        EscapePodMetadata podRepaired = EscapePodMetadataAuthority.Merge(new(false, false, false, false), new(true, false, false, false));
        EscapePodMetadata bothRepaired = EscapePodMetadataAuthority.Merge(podRepaired, new(false, true, false, false));

        Assert.IsTrue(bothRepaired.PodRepaired);
        Assert.IsTrue(bothRepaired.RadioRepaired);
    }

    [TestMethod]
    public void NeverRegressesPersistedRepairs()
    {
        EscapePodMetadata accepted = EscapePodMetadataAuthority.Merge(new(true, true, false, false), new(false, false, false, false));

        Assert.IsTrue(accepted.PodRepaired);
        Assert.IsTrue(accepted.RadioRepaired);
    }

    [TestMethod]
    public void KeepsUsedHatches()
    {
        EscapePodMetadata bottomUsed = EscapePodMetadataAuthority.Merge(new(false, false, false, false), new(false, false, true, false));
        EscapePodMetadata accepted = EscapePodMetadataAuthority.Merge(bottomUsed, new(true, false, false, true));

        Assert.IsTrue(accepted.BottomHatchUsed);
        Assert.IsTrue(accepted.TopHatchUsed);
    }

    [TestMethod]
    public void SupportsLegacyMissingMetadata()
    {
        EscapePodMetadata accepted = EscapePodMetadataAuthority.Merge(null, new(true, false, false, false));

        Assert.IsTrue(accepted.PodRepaired);
        Assert.IsFalse(accepted.RadioRepaired);
    }
}
