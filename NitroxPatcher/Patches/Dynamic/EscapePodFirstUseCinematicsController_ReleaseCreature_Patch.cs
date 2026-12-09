using System.Reflection;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.GameLogic;
using NitroxClient.Extensions;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A hatch's first opening in the world releases its creatures (Skyray on top; Rabbit Ray and two Holefish below) for
///     everyone. A player opening it for the first time later only sees them during the cinematic.
/// </summary>
public sealed partial class EscapePodFirstUseCinematicsController_ReleaseCreature_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((EscapePodFirstUseCinematicsController t) => t.ReleaseCreature(default));

    public static bool Prefix(EscapePodFirstUseCinematicsController __instance, GameObject creatureGO)
    {
        if (!creatureGO || !WasHatchUsed(__instance, creatureGO == __instance.skyray))
        {
            return true;
        }
        UnityEngine.Object.Destroy(creatureGO);
        return false;
    }

    public static void Postfix(GameObject creatureGO, bool __runOriginal)
    {
        if (__runOriginal && creatureGO)
        {
            Resolve<Items>().Dropped(creatureGO);
        }
    }

    private static bool WasHatchUsed(EscapePodFirstUseCinematicsController controller, bool topHatch)
    {
        if (!controller.escapePod.TryGetIdOrWarn(out NitroxId podId))
        {
            return false;
        }
        if (!Resolve<EscapePodRepairState>().TryGetLatest(podId, out EscapePodMetadata metadata))
        {
            Log.Warn($"[{nameof(EscapePodFirstUseCinematicsController_ReleaseCreature_Patch)}] The Lifepod's state is unknown; its creatures are released");
            return false;
        }
        return topHatch ? metadata.TopHatchUsed : metadata.BottomHatchUsed;
    }
}
