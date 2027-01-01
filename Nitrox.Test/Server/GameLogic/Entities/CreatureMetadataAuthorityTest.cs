using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Test.Server.GameLogic;
using static Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata.CreatureMetadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

[TestClass]
public sealed class CreatureMetadataAuthorityTest
{
    private static readonly NitroxVector3 leash = new(100f, -250f, 40f);
    private static readonly NitroxVector3 newLeash = new(5f, -30f, 7f);
    private static readonly NitroxId id = new();

    public static IEnumerable<object?[]> Updates =>
    [
        // An infection leaves the creature's own state alone
        [new StayAtLeashPositionMetadata(leash, 1f), new CreatureInfectionMetadata(0f), new StayAtLeashPositionMetadata(leash, 0f)],
        [new SeaTreaderMetadata(true, 1234f, leash, UNDECIDED), new CreatureInfectionMetadata(1f), new SeaTreaderMetadata(true, 1234f, leash, 1f)],
        [new WaterParkCreatureMetadata(0.5f, 300d, 200f, true, 1f), new CreatureInfectionMetadata(0.1f), new WaterParkCreatureMetadata(0.5f, 300d, 200f, true, 0.1f)],
        [new LavaLarvaMetadata(true, id, 1, UNDECIDED), new CreatureInfectionMetadata(0f), new LavaLarvaMetadata(true, id, 1, 0f)],
        [new StalkerMetadata(id, 1500d, 1f), new CreatureInfectionMetadata(0f), new StalkerMetadata(id, 1500d, 0f)],
        [new CuteFishMetadata(true, id, UNDECIDED), new CreatureInfectionMetadata(0f), new CuteFishMetadata(true, id, 0f)],
        [new StayAtLeashPositionMetadata(leash, 0.2f).WithSize(0.3f), new CreatureInfectionMetadata(1f), new StayAtLeashPositionMetadata(leash, 1f).WithSize(0.3f)],
        // The creature's own state leaves its infection, leash and size alone
        [new CreatureInfectionMetadata(0.6f), new StalkerMetadata(id, 900d, UNDECIDED), new StalkerMetadata(id, 900d, 0.6f)],
        [new SeaTreaderMetadata(false, 0f, leash, 1f), new SeaTreaderMetadata(true, 500f, leash, UNDECIDED), new SeaTreaderMetadata(true, 500f, leash, 1f)],
        [new StayAtLeashPositionMetadata(leash, 1f).WithSize(0.7f), new LavaLarvaMetadata(true, id, 3, UNDECIDED), new LavaLarvaMetadata(true, id, 3, 1f).WithLeash(leash).WithSize(0.7f)],
        [new StayAtLeashPositionMetadata(leash, UNDECIDED), new StalkerMetadata(id, 900d, UNDECIDED), new StalkerMetadata(id, 900d, UNDECIDED).WithLeash(leash)],
        [new CreatureInfectionMetadata(UNDECIDED), new WaterParkCreatureMetadata(0f, 300d, 200f, false, 0.4f), new WaterParkCreatureMetadata(0f, 300d, 200f, false, 0.4f)],
        // A hero peeper keeps its infection when its enzyme is sent, and the later end of its enzyme
        [new CreatureInfectionMetadata(0.5f), new CreatureInfectionMetadata(UNDECIDED, 1060f), new CreatureInfectionMetadata(0.5f, 1060f)],
        [new CreatureInfectionMetadata(1f, 1060f), new CreatureInfectionMetadata(0f), new CreatureInfectionMetadata(0f, 1060f)],
        [new CreatureInfectionMetadata(0f, 1060f), new CreatureInfectionMetadata(0f, 2000f), new CreatureInfectionMetadata(0f, 2000f)],
        [new WaterParkCreatureMetadata(0.5f, 300d, 200f, true, 0f, LASTING_ENZYME), new WaterParkCreatureMetadata(0.6f, 300d, 200f, true, UNDECIDED), new WaterParkCreatureMetadata(0.6f, 300d, 200f, true, 0f, LASTING_ENZYME)],
        // A Sea Emperor baby's drops only add up
        [new SeaEmperorBabyMetadata(2.02f, 3, 5, 0f, 1060f), new SeaEmperorBabyMetadata(2.02f, 2, 5, UNDECIDED), new SeaEmperorBabyMetadata(2.02f, 3, 5, 0f, 1060f)],
        [new SeaEmperorBabyMetadata(2.02f, 3, 5, UNDECIDED), new SeaEmperorBabyMetadata(2.02f, 4, 5, UNDECIDED), new SeaEmperorBabyMetadata(2.02f, 4, 5, UNDECIDED)],
        // The simulating player may move the leash; a size is decided once, another client's roll does not change it
        [new StayAtLeashPositionMetadata(leash, 0.2f), new CreatureInfectionMetadata(UNDECIDED).WithLeash(newLeash).WithSize(0.7f), new StayAtLeashPositionMetadata(newLeash, 0.2f).WithSize(0.7f)],
        [new StalkerMetadata(id, 0d, UNDECIDED).WithSize(0.1f), new CreatureInfectionMetadata(UNDECIDED).WithSize(0.4f), new StalkerMetadata(id, 0d, UNDECIDED).WithSize(0.1f)],
        [new WarpedInCreatureMetadata(5030d, UNDECIDED), new CreatureInfectionMetadata(UNDECIDED).WithLeash(leash), new WarpedInCreatureMetadata(5030d, UNDECIDED).WithLeash(leash)],
        // Health only comes with CreatureHealthChanged
        [new CreatureInfectionMetadata(1f, health: 120f, tempDamage: 30f), new StalkerMetadata(id, 900d, 1f, health: 300f), new StalkerMetadata(id, 900d, 1f, health: 120f, tempDamage: 30f)],
        [new CreatureInfectionMetadata(1f, health: 120f, tempDamage: 30f), new CreatureInfectionMetadata(0f, health: 300f), new CreatureInfectionMetadata(0f, health: 120f, tempDamage: 30f)],
        [null, new CreatureInfectionMetadata(1f, health: 50f), new CreatureInfectionMetadata(1f)],
        [null, new StalkerMetadata(id, 0d, 1f, health: 50f, tempDamage: 10f), new StalkerMetadata(id, 0d, 1f)]
    ];

    [TestMethod]
    [DynamicData(nameof(Updates))]
    public void Merge_KeepsWhatTheUpdateDoesNotDecide(CreatureMetadata? stored, CreatureMetadata update, CreatureMetadata expected)
    {
        CreatureMetadata? accepted = CreatureMetadataAuthority.Merge(stored, update);

        accepted.Should().BeOfType(expected.GetType());
        accepted.Should().BeEquivalentTo(expected, options => options.RespectingRuntimeTypes());
    }

    [TestMethod]
    public void NothingReplacesACorpsesDecay()
    {
        CreatureMetadataAuthority.Merge(new EatableMetadata(50f), new CreatureInfectionMetadata(1f)).Should().BeNull();
        CreatureMetadataAuthority.WithReportedHealth(new EatableMetadata(50f), 100f, 0f).Should().BeNull();
    }

    [TestMethod]
    public void ReportedHealthIsKeptWithTheCreaturesOwnState()
    {
        CreatureMetadata? kept = CreatureMetadataAuthority.WithReportedHealth(new StalkerMetadata(id, 1500d, 1f), 120f, 30f);
        CreatureMetadata? withNothingStored = CreatureMetadataAuthority.WithReportedHealth(null, 19f, 0f);

        kept.Should().BeEquivalentTo(new StalkerMetadata(id, 1500d, 1f, health: 120f, tempDamage: 30f));
        withNothingStored.Should().BeEquivalentTo(new CreatureInfectionMetadata(UNDECIDED, health: 19f));
    }

    [TestMethod]
    public void OnlyTheSimulatingPlayersSessionSimulates()
    {
        Player holder = ServerScenarioFixture.CreatePlayer(1, 1, "Holder");

        CreatureMetadataAuthority.IsFromSimulatingPlayer(holder, holder).Should().BeTrue();
        CreatureMetadataAuthority.IsFromSimulatingPlayer(holder, ServerScenarioFixture.CreatePlayer(2, 2, "Other")).Should().BeFalse();
        CreatureMetadataAuthority.IsFromSimulatingPlayer(null, holder).Should().BeFalse();
        // Player == compares PeerId: a reconnected player must not pass for its previous session
        CreatureMetadataAuthority.IsFromSimulatingPlayer(holder, ServerScenarioFixture.CreatePlayer(1, 2, "Holder")).Should().BeFalse();
    }
}
