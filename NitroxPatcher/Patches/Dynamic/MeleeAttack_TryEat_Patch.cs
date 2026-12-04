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
///     A predator that touches the local player also eats the fish in their hand (MeleeAttack.OnTouch with
///     Inventory.GetHeldObject): the item leaves the inventory, which the server has to hear.
/// </summary>
public sealed partial class MeleeAttack_TryEat_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((MeleeAttack t) => t.TryEat(default, default));

    public static void Postfix(GameObject preyGameObject, bool holdingByPlayer, bool __result)
    {
        if (!__result || !preyGameObject.GetComponent<Creature>() || !preyGameObject.TryGetNitroxId(out NitroxId preyId))
        {
            return;
        }
        // TryEat killed the held fish (its corpse report is refused: it is an item) and destroyed it
        if (holdingByPlayer)
        {
            Resolve<IPacketSender>().Send(new EntityDestroyed(preyId));
            return;
        }
        // The id may already belong to what the creature turned into (a cooked fish)
        if (NitroxEntity.TryGetObjectFrom(preyId, out GameObject registered) && registered == preyGameObject)
        {
            Resolve<IPacketSender>().Send(new EntityDestroyed(preyId));
        }
    }
}
