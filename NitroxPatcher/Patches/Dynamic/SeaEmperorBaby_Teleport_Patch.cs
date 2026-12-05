using System.Reflection;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

// A baby leaving through the portal destroys itself on every client; only the simulating client tells the server
public sealed partial class SeaEmperorBaby_Teleport_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((SeaEmperorBaby t) => t.Teleport());

    public static void Prefix(SeaEmperorBaby __instance)
    {
        // Babies made only for a hatching animation have no id
        if (__instance.TryGetNitroxId(out NitroxId babyId) && Resolve<SimulationOwnership>().HasAnyLockType(babyId))
        {
            Resolve<IPacketSender>().Send(new EntityDestroyed(babyId));
        }
    }
}
