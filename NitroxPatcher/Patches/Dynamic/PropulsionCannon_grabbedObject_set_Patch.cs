using System.Reflection;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Tells other players what the propulsion cannon in the local player's hand, or the propulsion arm of the Prawn Suit
///     the local player pilots, holds, for its beam and the glow around the object
///     (<see cref="NitroxClient.MonoBehaviours.RemotePlayerToolLook" />).
/// </summary>
public sealed partial class PropulsionCannon_grabbedObject_set_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Property((PropulsionCannon t) => t.grabbedObject).SetMethod;

    public static void Prefix(PropulsionCannon __instance, out GameObject __state)
    {
        __state = __instance._grabbedObject;
    }

    public static void Postfix(PropulsionCannon __instance, GameObject __state)
    {
        GameObject grabbed = __instance._grabbedObject;
        if (grabbed == __state || (!IsInLocalPlayersHand(__instance) && !IsOnLocallyPilotedPrawn(__instance)))
        {
            return;
        }
        LocalPlayer localPlayer = Resolve<LocalPlayer>();
        if (!localPlayer.SessionId.HasValue)
        {
            return;
        }
        NitroxId? grabbedId = grabbed && grabbed.TryGetNitroxId(out NitroxId id) ? id : null;
        Resolve<IPacketSender>().Send(new PlayerPropulsionGrab(localPlayer.SessionId.Value, grabbedId));
    }

    private static bool IsInLocalPlayersHand(PropulsionCannon cannon)
    {
        return Inventory.main && Inventory.main.GetHeldTool() is PropulsionCannonWeapon weapon && weapon.propulsionCannon == cannon;
    }

    private static bool IsOnLocallyPilotedPrawn(PropulsionCannon cannon)
    {
        ExosuitPropulsionArm arm = cannon.GetComponentInParent<ExosuitPropulsionArm>();
        return arm && arm.exosuit && arm.exosuit.GetPilotingMode();
    }
}
