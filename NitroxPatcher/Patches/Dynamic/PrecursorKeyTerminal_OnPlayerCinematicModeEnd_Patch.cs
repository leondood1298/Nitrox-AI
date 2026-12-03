using System.Reflection;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     The terminal takes the tablet at the click but opens the doors only when the player's cinematic ends. Its state is
///     stored then, together with the doors and the used-up tablet, so that a player who leaves during the cinematic
///     leaves nothing behind and keeps the tablet, and one who leaves after it does not keep the tablet as well.
/// </summary>
public sealed partial class PrecursorKeyTerminal_OnPlayerCinematicModeEnd_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((PrecursorKeyTerminal t) => t.OnPlayerCinematicModeEnd());

    public static void Postfix(PrecursorKeyTerminal __instance)
    {
        if (!__instance.slotted)
        {
            return;
        }
        // The game destroys the tablet 0.45 s later (DestroyKey); a player leaving in between would get it back
        if (__instance.keyObject && __instance.keyObject.TryGetIdOrWarn(out NitroxId keyId))
        {
            Resolve<IPacketSender>().Send(new EntityDestroyed(keyId));
        }
        if (__instance.TryGetIdOrWarn(out NitroxId id))
        {
            Resolve<Entities>().BroadcastMetadataUpdate(id, new PrecursorKeyTerminalMetadata(__instance.slotted));
        }
    }
}
