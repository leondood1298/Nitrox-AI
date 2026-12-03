using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Tells the server whether the world around each Seamoth and Prawn Suit is built in this game (see
///     <see cref="VehicleSurroundingsReports" />).
/// </summary>
public sealed partial class WorldSettledTracker_FixedUpdate_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((WorldSettledTracker t) => t.FixedUpdate());

    public static void Postfix(WorldSettledTracker __instance) => Resolve<VehicleSurroundingsReports>().Observe(__instance);
}
