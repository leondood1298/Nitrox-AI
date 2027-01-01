using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Model.Core;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal sealed class VehicleMovementsPacketProcessor(EntityRegistry entityRegistry,
    SimulationOwnershipData simulationOwnershipData,
    ILogger<VehicleMovementsPacketProcessor> logger, EntitySimulation entitySimulation, VehicleDockingTimes dockingTimes)
    : IAuthPacketProcessor<VehicleMovements>
{
    private readonly EntitySimulation entitySimulation = entitySimulation;
    private readonly VehicleDockingTimes dockingTimes = dockingTimes;

    // Longer than the game draws a vehicle into a bay plus the movement still on its way
    private static readonly TimeSpan DOCKING_DRAW_IN_TIME = TimeSpan.FromSeconds(5);

    private static readonly NitroxVector3 CyclopsSteeringWheelRelativePosition = new(-0.05f, 0.97f, -23.54f);

    private readonly EntityRegistry entityRegistry = entityRegistry;
    private readonly SimulationOwnershipData simulationOwnershipData = simulationOwnershipData;
    private readonly ILogger<VehicleMovementsPacketProcessor> logger = logger;

    public async Task Process(AuthProcessorContext context, VehicleMovements packet)
    {
        if (packet.Data is not { Count: > 0 and <= VehicleMovements.MAX_MOVEMENTS_PER_PACKET } || packet.RealTime is not (>= 0d and <= float.MaxValue))
        {
            logger.ZLogWarningOnce($"Rejected malformed movement batch from {context.Sender.Name} #{context.Sender.SessionId}");
            return;
        }

        List<(MovementData Movement, WorldEntity Entity)> candidates = new(packet.Data.Count);
        foreach (MovementData movementData in packet.Data)
        {
            if (!IsFiniteMovement(movementData))
            {
                logger.ZLogWarningOnce($"Rejected non-finite movement entry from {context.Sender.Name} #{context.Sender.SessionId}");
                continue;
            }

            if (entityRegistry.TryGetEntityById(movementData.Id, out WorldEntity worldEntity) && worldEntity.Transform != null)
            {
                candidates.Add((movementData, worldEntity));
                continue;
            }

            logger.ZLogWarningOnce($"Player {context.Sender.Name} tried updating unknown or non-world entity {movementData.Id}");
        }

        int unauthorizedCount = 0;
        Task sendTask = simulationOwnershipData.ExecuteForOwner(context.Sender,
            candidates.Select(candidate => candidate.Movement.Id), ownedIds =>
            {
                List<MovementData> acceptedMovements = new(candidates.Count);
                foreach ((MovementData movementData, WorldEntity worldEntity) in candidates)
                {
                    if (!ownedIds.Contains(movementData.Id))
                    {
                        unauthorizedCount++;
                        continue;
                    }

                    // Driven movement, which a client does not send of a vehicle it keeps docked: it left its bay without us hearing of it
                    if (movementData is DrivenVehicleMovementData && worldEntity is VehicleEntity { ParentId: not null } &&
                        (dockingTimes.SinceDocked(movementData.Id) is not { } sinceDocked || sinceDocked >= DOCKING_DRAW_IN_TIME))
                    {
                        logger.ZLogInformation($"Vehicle {movementData.Id} is driven by {context.Sender.Name} while the server had it docked in {worldEntity.ParentId}; it left the bay");
                        entityRegistry.RemoveFromParent(worldEntity);
                        dockingTimes.Left(movementData.Id);
                    }

                    worldEntity.Transform.Position = movementData.Position;
                    worldEntity.Transform.Rotation = movementData.Rotation;

                    // Relayed either way: driven movement can arrive a moment before the pilot-mode packet (e.g. while
                    // sitting down in the Cyclops). Only the player's own position depends on being the registered pilot.
                    if (movementData is DrivenVehicleMovementData && context.Sender.PlayerContext?.DrivingVehicle == movementData.Id)
                    {
                        // Cyclops' driving wheel is at a known position so we need to adapt the position of the player accordingly
                        if (string.Equals(worldEntity?.TechType?.Name, "Cyclops", StringComparison.Ordinal))
                        {
                            context.Sender.Entity.Transform.LocalPosition = CyclopsSteeringWheelRelativePosition;
                            context.Sender.Position = context.Sender.Entity.Transform.Position;
                        }
                        else
                        {
                            // Not inside the hull, where the player would come back unseated after a rejoin
                            context.Sender.Position = VehiclePilotPosition.BesideVehicle(movementData.Position);
                            context.Sender.Rotation = movementData.Rotation;
                        }
                    }
                    acceptedMovements.Add(movementData);
                }

                // LiteNetLib enqueues synchronously. Invoke the send while ownership is locked so a
                // later release/reassignment packet cannot overtake this accepted movement batch.
                return acceptedMovements.Count > 0
                    ? context.SendToOthersAsync(new VehicleMovements(acceptedMovements, packet.RealTime))
                    : Task.CompletedTask;
            });
        await sendTask;
        // After the ownership lock is released: the hand-over takes its own lock and then the ownership lock
        await entitySimulation.HandOverIfPlayerMovedAsync(context.Sender);
        foreach ((MovementData _, WorldEntity entity) in candidates)
        {
            await entitySimulation.HandOverIfRootMovedAsync(entity);
        }
        if (unauthorizedCount > 0)
        {
            logger.ZLogWarningOnce($"Player {context.Sender.Name} sent {unauthorizedCount} movement entr{(unauthorizedCount == 1 ? "y" : "ies")} without owning the simulation lock");
        }
    }

    private static bool IsFiniteMovement(MovementData? movementData)
    {
        if (movementData is null || movementData.Id is null || !movementData.Position.IsFinite() || !IsRotation(movementData.Rotation))
        {
            return false;
        }

        return movementData is not ExosuitMovementData exosuit || exosuit.AimTargetLeft.IsFinite() && exosuit.AimTargetRight.IsFinite();
    }

    private static bool IsRotation(NitroxQuaternion value) =>
        value.IsFinite() && value.X * value.X + value.Y * value.Y + value.Z * value.Z + value.W * value.W > 0.0001f;
}
