using Nitrox.Model.DataStructures;

namespace NitroxClient.GameLogic;

public static class HypnosisRules
{
    // Both ids are remote players, or null
    public static (bool End, bool Start) Messages(NitroxId? hypnotizedBefore, NitroxId? targetNow)
    {
        if (Equals(hypnotizedBefore, targetNow))
        {
            return (false, false);
        }
        return (hypnotizedBefore != null, targetNow != null);
    }
}
