using System.Reflection;
using NitroxClient.Communication.Abstract;
using NitroxClient.MonoBehaviours;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A predator that killed its prey eats the corpse at once (MeleeAttack.OnTouch), which destroys it. The server already
///     forgot the creature with its death, and passes this on to the other players, who still have the corpse.
/// </summary>
public sealed partial class MeleeAttack_TryEat_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MeleeAttack t) => t.TryEat(default, default));

    public static void Postfix(GameObject preyGameObject, bool holdingByPlayer, bool __result)
    {
        // A fish fed from a player's hand is an item, which leaves the inventory its own way
        if (!__result || holdingByPlayer || !preyGameObject.GetComponent<Creature>() || !preyGameObject.TryGetNitroxId(out NitroxId preyId))
        {
            return;
        }
        // The id may already belong to what the creature turned into (a cooked fish)
        if (NitroxEntity.TryGetObjectFrom(preyId, out GameObject registered) && registered == preyGameObject)
        {
            Resolve<IPacketSender>().Send(new EntityDestroyed(preyId));
        }
    }
}
