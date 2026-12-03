using System.Reflection;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.Simulation;
using Nitrox.Model.DataStructures;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Takes the docked vehicle's lock before the game may undock it. The server hears of the undocking only once the game
///     has committed to it: see <see cref="VehicleDockingBay_OnUndockingStart_Patch" />. A click the game then ignores (no
///     clearance below the bay, a cinematic still playing) gives the lock back: kept, it refused every other player's
///     undocking of that vehicle until this player undocked it or left.
/// </summary>
public sealed partial class DockedVehicleHandTarget_OnHandClick_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo targetMethod = Reflect.Method((DockedVehicleHandTarget t) => t.OnHandClick(default(GUIHand)));

    private static bool skipPrefix;

    /// <summary>
    ///     Whether the game's own click handling ran for the click at hand, and whether it started an undocking (set by
    ///     <see cref="VehicleDockingBay_OnUndockingStart_Patch" />, which the game reaches within the click).
    /// </summary>
    private static bool gameHandledClick;

    internal static bool UndockingStarted { get; set; }

    public static bool Prefix(DockedVehicleHandTarget __instance, GUIHand hand)
    {
        Vehicle vehicle = __instance.dockingBay.GetDockedVehicle();
        gameHandledClick = false;
        UndockingStarted = false;

        if (skipPrefix || !vehicle.TryGetIdOrWarn(out NitroxId vehicleId))
        {
            gameHandledClick = true;
            return true;
        }

        if (Resolve<SimulationOwnership>().HasExclusiveLock(vehicleId))
        {
            // The pilot who docked it may still hold its lock
            gameHandledClick = CanAnnounceUndocking(__instance.dockingBay);
            return gameHandledClick;
        }

        HandInteraction<DockedVehicleHandTarget> context = new(__instance, hand);
        LockRequest<HandInteraction<DockedVehicleHandTarget>> lockRequest = new(vehicleId, SimulationLockType.EXCLUSIVE, ReceivedSimulationLockResponse, context);
        Resolve<SimulationOwnership>().RequestSimulationLock(lockRequest);

        return false;
    }

    public static void Postfix(DockedVehicleHandTarget __instance)
    {
        bool handled = gameHandledClick;
        gameHandledClick = false;
        Vehicle vehicle = __instance.dockingBay.GetDockedVehicle();
        if (!vehicle || !vehicle.TryGetNitroxId(out NitroxId vehicleId))
        {
            return;
        }
        if (ShouldGiveLockBack(handled, UndockingStarted, Resolve<SimulationOwnership>().HasExclusiveLock(vehicleId)))
        {
            // As at the end of piloting: this game keeps simulating it, and another player may take it
            Resolve<SimulationOwnership>().RequestSimulationLock(vehicleId, SimulationLockType.TRANSIENT);
        }
    }

    /// <returns>
    ///     True if the game handled a click on a docked vehicle without starting its undocking while this game holds the
    ///     vehicle's exclusive lock: nobody is taking the vehicle out, so the lock is not needed.
    /// </returns>
    internal static bool ShouldGiveLockBack(bool gameHandledClick, bool undockingStarted, bool hasExclusiveLock) => gameHandledClick && !undockingStarted && hasExclusiveLock;

    /// <returns>False if the bay has no id: the undocking is then not played, as the server could not be told of it.</returns>
    private static bool CanAnnounceUndocking(VehicleDockingBay dockingBay)
    {
        return dockingBay.TryGetIdOrWarn(out NitroxId _);
    }

    private static void ReceivedSimulationLockResponse(NitroxId vehicleId, bool lockAcquired, HandInteraction<DockedVehicleHandTarget> context)
    {
        if (lockAcquired)
        {
            VehicleDockingBay dockingBay = context.Target.dockingBay;
            Vehicle vehicle = dockingBay.GetDockedVehicle();

            if (!vehicle || !CanAnnounceUndocking(dockingBay))
            {
                // Nothing to undock after all: the lock taken for it goes back
                Resolve<SimulationOwnership>().RequestSimulationLock(vehicleId, SimulationLockType.TRANSIENT);
                return;
            }

            skipPrefix = true;
            context.Target.OnHandClick(context.GuiHand);
            skipPrefix = false;
        }
        else
        {
            //TODO: Check if this should be Hand
            HandReticle.main.SetText(HandReticle.TextType.Hand, "Another player is using this vehicle!", false, GameInput.Button.None);
            HandReticle.main.SetText(HandReticle.TextType.HandSubscript, string.Empty, false, GameInput.Button.None);
            HandReticle.main.SetIcon(HandReticle.IconType.HandDeny, 1f);
            context.Target.isValidHandTarget = false;
        }
    }
}
