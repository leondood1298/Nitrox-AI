using System.Reflection;
using NitroxClient.MonoBehaviours;
using Nitrox.Model.GameLogic.FMOD;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class FMOD_CustomEmitter_Start_Patch : NitroxPatch, IDynamicPatch
{

    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((FMOD_CustomEmitter t) => t.Start());

    public static void Prefix(FMOD_CustomEmitter __instance)
    {
        // The game allows an emitter without an asset; a crash here would also skip the emitter's own Start
        if (!__instance.asset || !Resolve<FMODWhitelist>().IsWhitelisted(__instance.asset.path, out float radius))
        {
            return;
        }

        // Nothing is lost without an id here: a vehicle or the Lifepod is given its id after its sounds start, and is
        // registered when it gets it or when a sound for it arrives (RemoteEntitySounds); the local player's own sounds
        // are played for others by the emitters of their copy of this body (RemotePlayer.SetupPlayerSounds)
        if (!__instance.TryGetComponentInParent(out NitroxEntity entity, true))
        {
            return;
        }

        FMODEmitterController fmodController = entity.gameObject.EnsureComponent<FMODEmitterController>();
        fmodController.AddEmitter(__instance.asset.path, __instance, radius);
    }
}
