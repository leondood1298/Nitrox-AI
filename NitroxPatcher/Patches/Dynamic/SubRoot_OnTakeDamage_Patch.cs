using System.Reflection;
using NitroxClient.Communication.Packets.Processors;
using NitroxClient.GameLogic;
using Nitrox.Model.DataStructures;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Hook onto <see cref="SubRoot.OnTakeDamage(DamageInfo)" />: hull voices, the abandon-ship countdown at zero, camera
///     shake, breaches and the shield's shock. It runs in the game simulating the Cyclops, which tells the others of the
///     hit (<see cref="Cyclops.BroadcastHit" />); they run it when they replay that hit (<see cref="Cyclops.ReplayHit" />),
///     never for their own copy's phantom damage.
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
        // The shield's shock on the attacker (LiveMixin.TakeDamage with no dealer) only happens here: marked as an attack of this
        // game, it reaches the attacker's simulating game (see CreatureHealthManager)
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
