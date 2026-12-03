using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Beacon.OnProtoDeserialize shows the label from the beacon's saved data, which is not a rename (see
///     <see cref="Beacons" />).
/// </summary>
public sealed partial class Beacon_OnProtoDeserialize_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Beacon t) => t.OnProtoDeserialize(default));

    public static void Prefix()
    {
        Resolve<Beacons>().StartBegins();
    }

    public static void Finalizer()
    {
        Resolve<Beacons>().StartEnds();
    }
}
