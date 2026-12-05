using System.Reflection;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     A predator that killed its prey eats the corpse at once, which the other players still have. A fish eaten from
///     the local player's hand leaves the inventory, which the server has to hear.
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
