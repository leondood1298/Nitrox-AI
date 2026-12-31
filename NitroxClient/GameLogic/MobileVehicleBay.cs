using System.Collections;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Subnautica.Helper;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.Simulation;
using NitroxClient.GameLogic.Spawning.Metadata;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

public class MobileVehicleBay(IPacketSender packetSender, SimulationOwnership simulationOwnership, EntityMetadataManager entityMetadataManager)
{
    private readonly IPacketSender packetSender = packetSender;
    private readonly SimulationOwnership simulationOwnership = simulationOwnership;
    private readonly EntityMetadataManager entityMetadataManager = entityMetadataManager;

    // The bay whose build lock was granted, while ConstructorInput.Craft runs again.
    private ConstructorInput grantedBay;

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

    // The game refuses to open a bay whose crafter logic is in progress (ConstructorInput.OnHandClick).
    public void MarkBuilding(ConstructorInput bay, TechType techType, float remainingDuration)
    {
        CrafterLogic logic = bay.logic;
        if (logic && remainingDuration > 0f)
        {
            logic.Craft(techType, remainingDuration);
        }
    }

    public void BeginCrafting(ConstructorInput constructor, GameObject constructedObject, TechType techType)
    {
        constructor.constructor.TryGetIdOrWarn(out NitroxId constructorId);
        NitroxId constructedObjectId = NitroxEntity.GenerateNewId(constructedObject);
        VehicleEntity vehicleEntity = Vehicles.BuildVehicleEntity(constructedObject, constructedObjectId, techType, entityMetadataManager, constructorId);

        bool changesPosition = SimulationWhitelist.ShouldSimulateEntityMovement(vehicleEntity);
        simulationOwnership.TakeOwnership(constructedObjectId, SimulationLockType.TRANSIENT, changesPosition);
        // Not through Entities, whose vehicle spawner needs this class
        packetSender.Send(new EntitySpawnedByClient(vehicleEntity, false, true));
    }
}
