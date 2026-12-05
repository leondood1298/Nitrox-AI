using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.GameLogic.FMOD;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

// The volume is not touched here: the receiving client fades it by its own distance
internal static class SoundRange
{
    public static bool Reaches(SoundData sound, NitroxVector3 soundPosition, Optional<NitroxId> senderSubRootId, NitroxVector3 listenerPosition, Optional<NitroxId> listenerSubRootId)
    {
        if (!sound.IsGlobal && !listenerSubRootId.Equals(senderSubRootId))
        {
            return false;
        }
        return NitroxVector3.Distance(listenerPosition, soundPosition) <= sound.Radius;
    }
}
