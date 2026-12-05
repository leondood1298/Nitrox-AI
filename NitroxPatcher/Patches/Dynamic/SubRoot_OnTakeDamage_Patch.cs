using System.Reflection;
using NitroxClient.Communication.Packets.Processors;
using NitroxClient.GameLogic;
using Nitrox.Model.DataStructures;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Hook onto <see cref="SubRoot.OnTakeDamage(DamageInfo)" />. Runs on the client simulating the Cyclops, which broadcasts
///     the hit; the other clients run it only when replaying that hit (<see cref="Cyclops.ReplayHit" />).
/// </summary>
internal sealed partial class SubRoot_OnTakeDamage_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((SubRoot t) => t.OnTakeDamage(default));

    public static bool Prefix(SubRoot __instance, DamageInfo damageInfo, out bool __state)
    {
        __state = false;
        // This is a whitelisted type of damage from CyclopsDestroyedProcessor
        if (damageInfo != null && damageInfo.type == EntityDestroyedProcessor.DAMAGE_TYPE_RUN_ORIGINAL)
        {
            return true;
        }

        if (Resolve<Cyclops>().IsReplayingHit)
        {
            return true;
        }

        if (!__instance.TryGetNitroxId(out NitroxId id))
        {
            Log.Error($"[SubRoot_OnTakeDamage_Patch.Prefix()] Couldn't find an id on {__instance.gameObject.GetFullHierarchyPath()}");
            return true;
        }

        if (!Resolve<SimulationOwnership>().HasAnyLockType(id))
        {
            return false;
        }

        if (__instance.isCyclops && damageInfo != null)
        {
            Resolve<Cyclops>().BroadcastHit(id, __instance, damageInfo);
        }
        // The shield's shock calls LiveMixin.TakeDamage without a dealer: marked as our attack, it reaches the attacker's simulating client
        __state = Cyclops.IsShieldShockDealtOnlyHere(true, Resolve<Cyclops>().IsReplayingHit);
        if (__state)
        {
            Resolve<CreatureHealthManager>().LocalAttackCount++;
        }
        return true;
    }

    public static void Finalizer(bool __state)
    {
        if (__state)
        {
            Resolve<CreatureHealthManager>().LocalAttackCount--;
        }
    }
}
