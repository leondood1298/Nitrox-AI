using System.Reflection;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Prevents non simulating player from applying upwards forces to PipeSurfaceFloater. Instead, detect when it reaches the surface and then
/// notify <see cref="RemotelyControlledPipeFloater"/>.
/// </summary>
public sealed partial class PipeSurfaceFloater_FixedUpdate_Patch : NitroxPatch, IDynamicPatch
{
    public static readonly MethodInfo TARGET_METHOD = Reflect.Method((PipeSurfaceFloater t) => t.FixedUpdate());

    public static bool Prefix(PipeSurfaceFloater __instance)
    {
        // A pump without an id is known to nobody else and rises by the game's own code; no warning, as this runs at
        // every physics step. One with an id that we do not simulate is moved by its simulating player or is held by a
        // remote player.
        bool isSimulated = !__instance.TryGetNitroxId(out NitroxId pipeFloaterId) || Resolve<SimulationOwnership>().HasAnyLockType(pipeFloaterId);

        if (!isSimulated)
        {
            __instance.deployed = true;

            if (!__instance.rigidBody.isKinematic && __instance.transform.position.y >= -0.1f &&
                __instance.TryGetComponent(out RemotelyControlledPipeFloater remotelyControlledPipeFloater))
            {
                remotelyControlledPipeFloater.SetPositioned();
            }
        }

        return isSimulated;
    }
}
