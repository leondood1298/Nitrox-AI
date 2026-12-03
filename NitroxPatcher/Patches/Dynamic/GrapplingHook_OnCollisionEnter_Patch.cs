using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.FMOD;
using NitroxClient.MonoBehaviours.Vehicles;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Prevent grappling hooks fired from other players colliding with the local player
///     (they do not collide with the remote player on the piloting player's end for some reason).
///     A copy of another player's hook hits here too, but its hit sound is that player's: their game sends it to everyone,
///     so the copy stays silent (else everyone, the pilot too, would hear each hit twice).
/// </summary>
public sealed partial class GrapplingHook_OnCollisionEnter_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((GrapplingHook t) => t.OnCollisionEnter(default));

    public static bool Prefix(GrapplingHook __instance, Collision collisionInfo, out FMODSoundSuppressor? __state)
    {
        __state = null;
        if (collisionInfo.gameObject.GetComponent<Player>())
        {
            return false;
        }
        if (IsCopy(__instance))
        {
            __state = FMODSystem.SuppressSubnauticaSounds();
        }
        return true;
    }

    public static void Finalizer(FMODSoundSuppressor? __state)
    {
        __state?.Dispose();
    }

    private static bool IsCopy(GrapplingHook hook)
    {
        if (!hook.TryGetComponent(out GrapplingHookOwner owner) || !owner.Exosuit)
        {
            return false;
        }
        return !owner.Exosuit.TryGetNitroxId(out NitroxId exosuitId) || !Resolve<SimulationOwnership>().HasAnyLockType(exosuitId);
    }
}
