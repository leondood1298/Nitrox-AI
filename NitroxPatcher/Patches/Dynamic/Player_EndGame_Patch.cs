using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     In hardcore, <see cref="Player.ResetPlayerOnDeath" /> ends the game before it raises <see cref="Player.playerDeathEvent" />,
///     so the death is reported here.
/// </summary>
public sealed partial class Player_EndGame_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Player t) => t.EndGame());

    public static void Prefix(Player __instance)
    {
        Resolve<LocalPlayer>().BroadcastDeath(__instance.transform.position);
    }
}
