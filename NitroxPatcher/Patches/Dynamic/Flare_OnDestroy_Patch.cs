using System.Reflection;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Broadcasts the destruction of a flare that burnt out, if the local player simulates it. The game destroys a flare
///     itself only in Flare.Update, once a lit flare's energy is down to 0; any other destruction of the object (its cell
///     unloading, the game quitting) leaves the flare in the world.
/// </summary>
public sealed partial class Flare_OnDestroy_Patch : NitroxPatch, IDynamicPatch
{
    public static readonly MethodInfo TARGET_METHOD = Reflect.Method((Flare t) => t.OnDestroy());

    public static void Prefix(Flare __instance)
    {
        if (__instance.energyLeft <= 0f && __instance.TryGetNitroxId(out NitroxId flareId) && Resolve<SimulationOwnership>().HasAnyLockType(flareId))
        {
            Resolve<IPacketSender>().Send(new EntityDestroyed(flareId));
        }
    }
}
