using System.Reflection;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Every client charges a docked vehicle, so that everybody hears it, but only the one simulating the base or the Cyclops broadcasts its power cells.
/// </summary>
public sealed partial class Vehicle_UpdateEnergyRecharge_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Vehicle t) => t.UpdateEnergyRecharge());

    public static void Prefix(Vehicle __instance, out PacketSuppressor<EntityMetadataUpdate>? __state)
    {
        __state = __instance.IsPowerSimulatedElsewhere() ? PacketSuppressor<EntityMetadataUpdate>.Suppress() : null;
    }

    public static void Finalizer(PacketSuppressor<EntityMetadataUpdate>? __state)
    {
        __state?.Dispose();
    }
}
