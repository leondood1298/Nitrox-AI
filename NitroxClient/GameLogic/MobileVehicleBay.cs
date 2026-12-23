using System.Collections;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Helper;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.Simulation;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Another player's build at a mobile vehicle bay is replayed here with the build animation (see VehicleEntitySpawner).
/// </summary>
public class MobileVehicleBay
{
    private readonly IPacketSender packetSender;
    private readonly SimulationOwnership simulationOwnership;

    private readonly Dictionary<ConstructorInput, NitroxId> replayingBays = [];

    private readonly Dictionary<NitroxId, GameObject> replayedVehicles = [];

    // The bay whose build lock was granted, while ConstructorInput.Craft runs again.
    private ConstructorInput grantedBay;

    public MobileVehicleBay(IPacketSender packetSender, SimulationOwnership simulationOwnership)
    {
        this.packetSender = packetSender;
        this.simulationOwnership = simulationOwnership;
    }

    /// <summary>
    ///     Like a pilot's seat, a bay builds for one player at a time: ConstructorInput.Craft, which takes the resources,
    ///     only runs once the bay's exclusive lock is granted.
    /// </summary>
    public bool MayStartBuild(ConstructorInput bay, TechType techType, float duration)
    {
        if (grantedBay == bay)
        {
            grantedBay = null;
            return true;
        }
        if (!bay.constructor || !bay.constructor.TryGetNitroxId(out NitroxId bayId) || simulationOwnership.HasExclusiveLock(bayId))
        {
            return true;
        }
        simulationOwnership.RequestSimulationLock(new LockRequest<BuildRequest>(bayId, SimulationLockType.EXCLUSIVE, OnBuildLockAnswered, new BuildRequest(bay, techType, duration)));
        return false;
    }

    private void OnBuildLockAnswered(NitroxId bayId, bool granted, BuildRequest request)
    {
        ConstructorInput bay = request.Bay;
        if (!bay)
        {
            return;
        }
        // Granted after another player's build replay made the bay busy: that build has the bay
        if (!granted || (bay.logic && bay.logic.inProgress))
        {
            ErrorMessage.AddMessage(Language.main.Get("Nitrox_DenyOwnershipHand"));
            if (granted)
            {
                simulationOwnership.RequestSimulationLock(bayId, SimulationLockType.TRANSIENT);
            }
            return;
        }

        grantedBay = bay;
        try
        {
            bay.Craft(request.TechType, request.Duration);
        }
        finally
        {
            grantedBay = null;
        }
        if (bay.logic && bay.logic.inProgress)
        {
            bay.StartCoroutine(ReleaseBayAfterBuild(bayId, bay));
        }
        else
        {
            // Not started (no resources, no room): nothing to hold the bay for
            simulationOwnership.RequestSimulationLock(bayId, SimulationLockType.TRANSIENT);
        }
    }

    private IEnumerator ReleaseBayAfterBuild(NitroxId bayId, ConstructorInput bay)
    {
        yield return new WaitUntil(() => !bay || !bay.logic || !bay.logic.inProgress);
        if (simulationOwnership.HasExclusiveLock(bayId))
        {
            simulationOwnership.RequestSimulationLock(bayId, SimulationLockType.TRANSIENT);
        }
    }

    private sealed record BuildRequest(ConstructorInput Bay, TechType TechType, float Duration) : LockRequestContext;

    // The vehicle the game makes next at this bay gets vehicleId and is not announced.
    public void BeginReplay(ConstructorInput bay, NitroxId vehicleId, TechType techType, float remainingDuration)
    {
        replayingBays[bay] = vehicleId;
        MarkBuilding(bay, techType, remainingDuration);
    }

    // The game refuses to open a bay whose crafter logic is in progress (ConstructorInput.OnHandClick).
    public void MarkBuilding(ConstructorInput bay, TechType techType, float remainingDuration)
    {
        CrafterLogic logic = bay.logic;
        if (logic && remainingDuration > 0f)
        {
            logic.Craft(techType, remainingDuration);
        }
    }

    public GameObject EndReplay(ConstructorInput bay, NitroxId vehicleId)
    {
        replayingBays.Remove(bay);
        if (!replayedVehicles.TryGetValue(vehicleId, out GameObject vehicle))
        {
            return null;
        }
        replayedVehicles.Remove(vehicleId);
        return vehicle;
    }

    public void BeginCrafting(ConstructorInput constructor, GameObject constructedObject, TechType techType, float duration)
    {
        // Sometimes build templates, such as the cyclops, are already tagged with IDs.  Remove any that exist to retag.
        // TODO: this seems to happen because various patches execute when the cyclops template loads (on game load).
        // This will leave vehicles with NitroxEntity but an empty NitroxId.  We need to chase these down and only call
        // the code paths when the owner has a simulation lock.
        Vehicles.RemoveNitroxEntitiesTagging(constructedObject);

        if (replayingBays.TryGetValue(constructor, out NitroxId replayedId))
        {
            replayingBays.Remove(constructor);
            NitroxEntity.SetNewId(constructedObject, replayedId);
            replayedVehicles[replayedId] = constructedObject;
            return;
        }

        constructor.constructor.TryGetIdOrWarn(out NitroxId constructorId);

        NitroxId constructedObjectId = NitroxEntity.GenerateNewId(constructedObject);

        VehicleEntity vehicleEntity = Vehicles.BuildVehicleEntity(constructedObject, constructedObjectId, techType, constructorId);

        bool changesPosition = SimulationWhitelist.ShouldSimulateEntityMovement(vehicleEntity);
        simulationOwnership.TakeOwnership(constructedObjectId, SimulationLockType.TRANSIENT, changesPosition);
        // Not through Entities, whose vehicle spawner needs this class
        packetSender.Send(new EntitySpawnedByClient(vehicleEntity, false, true));
    }
}
