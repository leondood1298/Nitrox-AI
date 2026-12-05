using System.Collections.Generic;
using NitroxClient.MonoBehaviours;

namespace NitroxClient.GameLogic;

/// <summary>
///     A pushed remote vehicle is put back every frame (<see cref="MovementReplicator" />), so the contact starts again many times a second: only the first one counts.
/// </summary>
public sealed class CopyImpacts
{
    public const float NEW_CONTACT_GAP = 1f;

    private readonly Dictionary<(int Dealer, int Copy), float> lastContactTimes = [];

    public bool IsNewContact(int dealerId, int copyId, float now)
    {
        (int, int) key = (dealerId, copyId);
        bool isNew = !lastContactTimes.TryGetValue(key, out float lastContactTime) || now - lastContactTime >= NEW_CONTACT_GAP;
        lastContactTimes[key] = now;
        return isNew;
    }
}
