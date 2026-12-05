using System.Reflection;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours.Cyclops;
using Nitrox.Model.DataStructures;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Broadcast the sub root change of a player respawning.
/// </summary>
public sealed partial class Player_MovePlayerToRespawnPoint_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Player t) => t.MovePlayerToRespawnPoint());

    public static void Postfix(Player __instance)
    {
        // A player who respawns in the Cyclops they died in keeps their pawn (NitroxCyclops.MaintainPawns), which must start from the respawn point
        if (__instance.TryGetComponent(out CyclopsMotor cyclopsMotor) && cyclopsMotor.Pawn != null)
        {
            cyclopsMotor.Pawn.SetReference();
        }

        // A respawn in the pod was already sent by the pod patches: an empty sub root sent after them would take the player out of it again
        if (!__instance.currentSub && __instance.currentEscapePod)
        {
            return;
        }

        Optional<NitroxId> currentSubId = Optional.Empty;
        if (__instance.currentSub)
        {
            currentSubId = __instance.currentSub.GetId();
        }

        Resolve<LocalPlayer>().BroadcastSubrootChange(currentSubId);
    }
}
