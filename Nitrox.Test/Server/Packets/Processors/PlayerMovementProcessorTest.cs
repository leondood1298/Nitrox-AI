using System.Threading.Tasks;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Test.Server.Helper;
using NSubstitute;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     A walking player's place and facing. Both come in the world's, inside a base too, and are what the player is given
///     back on joining.
/// </summary>
[TestClass]
public sealed class PlayerMovementProcessorTest
{
    private static readonly NitroxQuaternion facingEast = NitroxQuaternion.FromEuler(0, 90, 0);
    private static readonly NitroxQuaternion facingSouth = NitroxQuaternion.FromEuler(0, 180, 0);

    private EntityRegistry entityRegistry;
    private IPacketSender packetSender;
    private PlayerMovementProcessor processor;
    private Player sender;
    private PlayerEntity senderEntity;

    [TestInitialize]
    public void Init()
    {
        ConnectedPlayers players = new();
        entityRegistry = new EntityRegistry(NullLogger<EntityRegistry>.Instance);
        packetSender = Substitute.For<IPacketSender>();
        processor = new PlayerMovementProcessor(entityRegistry);
        sender = players.Connect("Sender");
        senderEntity = new PlayerEntity(new NitroxTransform(NitroxVector3.Zero, NitroxQuaternion.Identity, NitroxVector3.One), 0, null, false, sender.GameObjectId, NitroxTechType.None, null, null, []);
        entityRegistry.AddEntity(senderEntity);
    }

    [TestMethod]
    public async Task APlayerInATurnedBaseIsGivenBackTheWayTheyFaced()
    {
        BuildEntity playerBase = BuildEntity.MakeEmpty();
        playerBase.Id = new NitroxId();
        playerBase.Transform = new NitroxTransform(new NitroxVector3(100, -50, 100), facingEast, NitroxVector3.One);
        entityRegistry.AddEntity(playerBase);
        entityRegistry.ReparentEntity(senderEntity.Id, playerBase.Id);

        await processor.Process(new AuthProcessorContext(sender, packetSender), new PlayerMovement(sender.SessionId, new NitroxVector3(102, -50, 100), NitroxVector3.Zero, facingSouth, facingSouth));

        sender.Rotation.Should().Be(facingSouth);
        senderEntity.Transform.Rotation.Equals(facingSouth, 0.001f).Should().BeTrue();
        // Under the base the entity keeps the quarter turn that is left once the base's own is taken off.
        senderEntity.Transform.LocalRotation.Equals(facingEast, 0.001f).Should().BeTrue();
        await packetSender.Received(1).SendPacketToOthersAsync(Arg.Any<PlayerMovement>(), sender.SessionId);
    }
}
