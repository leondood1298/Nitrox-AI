using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

[TestClass]
public sealed class EscapePodMetadataAuthorityTest
{
    public static IEnumerable<object?[]> Repairs =>
    [
        [new EscapePodMetadata(true, false), new EscapePodMetadata(false, true), new EscapePodMetadata(true, true)],
        [new EscapePodMetadata(true, true), new EscapePodMetadata(false, false), new EscapePodMetadata(true, true)],
        [null, new EscapePodMetadata(true, false), new EscapePodMetadata(true, false)]
    ];

    [TestMethod]
    [DynamicData(nameof(Repairs))]
    public void Merge_ARepairIsNeverUndone(EscapePodMetadata? stored, EscapePodMetadata requested, EscapePodMetadata expected)
    {
        EscapePodMetadataAuthority.Merge(stored, requested).Should().BeEquivalentTo(expected);
    }
}
