using System.Collections.Generic;
using NitroxClient.MonoBehaviours;

namespace NitroxClient.GameLogic;

/// <summary>
///     Impacts on the copy of a vehicle or Cyclops another player simulates (<see cref="MovementReplicator" />). A pushed copy is
///     put back every frame instead of giving way, so the contact starts again many times a second: only the first one counts.
/// </summary>
public sealed class CopyImpacts
{
    /// <summary>
    ///     A contact that starts again sooner than this after the last one with the same copy is the copy being put back. The
    ///     same interval the game keeps between two mirrored self-damages (DealDamageOnImpact.timeLastDamagedSelf).
    /// </summary>
    public const float NEW_CONTACT_GAP = 1f;

    private readonly Dictionary<(int Dealer, int Copy), float> lastContactTimes = [];

    /// <returns>True if the dealer's contact with the copy is a new impact, false if it continues the previous one</returns>
    public bool IsNewContact(int dealerId, int copyId, float now)
    {
        (int, int) key = (dealerId, copyId);
        bool isNew = !lastContactTimes.TryGetValue(key, out float lastContactTime) || now - lastContactTime >= NEW_CONTACT_GAP;
        lastContactTimes[key] = now;
        return isNew;
    }
}
