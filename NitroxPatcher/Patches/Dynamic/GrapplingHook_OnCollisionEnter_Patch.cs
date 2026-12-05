using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.FMOD;
using NitroxClient.MonoBehaviours.Vehicles;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Prevent grappling hooks fired from other players colliding with the local player. A copy of a remote player's
///     hook stays silent: that player's client sends its hit sound.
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
