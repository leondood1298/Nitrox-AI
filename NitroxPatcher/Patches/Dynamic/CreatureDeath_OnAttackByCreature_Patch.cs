using System.Reflection;
using NitroxClient.GameLogic;
using Nitrox.Model.DataStructures;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Prevents <see cref="CreatureDeath.OnAttackByCreature"/> from happening on non-simulated entities
/// </summary>
public sealed partial class CreatureDeath_OnAttackByCreature_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((CreatureDeath t) => t.OnAttackByCreature());

    public static bool Prefix(CreatureDeath __instance)
    {
        // The attack's hit has just killed the creature, and its death released the lock (CreatureDeath_OnKillAsync_Patch)
        return __instance.TryGetNitroxId(out NitroxId creatureId) && Resolve<CreatureHealthManager>().DecidesDeath(creatureId);
    }
}
