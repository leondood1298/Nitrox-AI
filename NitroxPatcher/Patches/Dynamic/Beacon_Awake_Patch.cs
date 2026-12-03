using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Beacon.Awake gives a beacon without a label the default name ("Beacon 2"). That is a new beacon's name, not a
///     rename: sent, it replaced the name a player gave the beacon for everybody (see <see cref="Beacons" />).
/// </summary>
public sealed partial class Beacon_Awake_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Beacon t) => t.Awake());

    public static void Prefix()
    {
        Resolve<Beacons>().StartBegins();
    }

    public static void Finalizer()
    {
        Resolve<Beacons>().StartEnds();
    }
}
