using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.MonoBehaviours;

namespace NitroxClient.GameLogic;

/// <summary>
///     A base spotlight follows the nearest creature it finds (BaseSpotLight.UpdateTarget). The simulating client chooses
///     the target and the other clients follow.
/// </summary>
public class BaseSpotLights
{
    private readonly IPacketSender packetSender;
    private readonly SimulationOwnership simulationOwnership;

    public BaseSpotLights(IPacketSender packetSender, SimulationOwnership simulationOwnership)
    {
        this.packetSender = packetSender;
        this.simulationOwnership = simulationOwnership;
    }

    public SpotLightTargeting GetTargeting(BaseSpotLight spotLight)
    {
        if (!spotLight.TryGetNitroxId(out NitroxId id))
        {
            return SpotLightTargeting.CHOOSE_LOCALLY;
        }
        return simulationOwnership.HasAnyLockType(id) ? SpotLightTargeting.CHOOSE_AND_SHARE : SpotLightTargeting.FOLLOW;
    }

    public void TargetChosen(BaseSpotLight spotLight, Creature before)
    {
        if (spotLight.trackTarget == before || !spotLight.TryGetNitroxId(out NitroxId spotLightId))
        {
            return;
        }
        // A creature without an id cannot be found on the other clients: they sweep instead
        NitroxId? targetId = spotLight.trackTarget && spotLight.trackTarget.TryGetNitroxId(out NitroxId creatureId) ? creatureId : null;
        packetSender.Send(new SpotLightTargetChanged(spotLightId, targetId));
    }

    public static void ApplyTarget(BaseSpotLight spotLight, NitroxId? targetId)
    {
        Creature target = null;
        if (targetId != null && NitroxEntity.TryGetComponentFrom(targetId, out Creature creature))
        {
            target = creature;
        }
        spotLight.trackTarget = target;
    }
}

public enum SpotLightTargeting
{
    CHOOSE_LOCALLY,
    CHOOSE_AND_SHARE,
    FOLLOW
}
