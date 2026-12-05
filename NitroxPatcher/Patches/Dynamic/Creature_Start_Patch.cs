using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Some creatures run Creature.InitializeOnce before we learn that we simulate them, so their infection and peeper hero rolls are made here.
/// </summary>
public sealed partial class Creature_Start_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Creature t) => t.Start());

    public static void Postfix(Creature __instance)
    {
        Resolve<CreatureInfections>().RollIfUndecided(__instance);
        // Creature.InitializeOnce put the leash where the creature is: the one it was given replaces it
        Resolve<CreatureLeashes>().OnStarted(__instance);
    }
}
