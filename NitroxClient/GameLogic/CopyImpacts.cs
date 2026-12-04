using System.Collections.Generic;
using NitroxClient.MonoBehaviours;

namespace NitroxClient.GameLogic;

/// <summary>
///     Impacts on the copy of a vehicle or Cyclops another player simulates. Moved by position writes (<see cref="MovementReplicator" />),
///     a pushed copy does not give way like a real hull but is put back every frame, so the contact ends and starts again many times
///     a second, each start a whole DealDamageOnImpact.OnCollisionEnter (no minDamageInterval on any vehicle): a hit sent to the
///     copy's simulating player and the mirrored self-damage. Only the first contact of a push counts, as in single player.
/// </summary>
public sealed class CopyImpacts
{
    /// <summary>
    ///     A contact that starts again sooner than this after the last one with the same copy is the copy being put back. The
    ///     same interval the game keeps between two mirrored self-damages (DealDamageOnImpact.timeLastDamagedSelf).
    /// </summary>
    public const float NEW_CONTACT_GAP = 1f;

    private readonly Dictionary<(int Dealer, int Copy), float> lastContactTimes = [];
    private readonly List<(int Dealer, int Copy)> expiredContacts = [];

    /// <returns>True if the dealer's contact with the copy is a new impact, false if it continues the previous one</returns>
    public bool IsNewContact(int dealerId, int copyId, float now)
    {
        (int, int) key = (dealerId, copyId);
        bool isNew = !lastContactTimes.TryGetValue(key, out float lastContactTime) || now - lastContactTime >= NEW_CONTACT_GAP;
        if (isNew)
        {
            ForgetEndedContacts(now);
        }
        lastContactTimes[key] = now;
        return isNew;
    }

    private void ForgetEndedContacts(float now)
    {
        foreach (KeyValuePair<(int Dealer, int Copy), float> pair in lastContactTimes)
        {
            if (now - pair.Value >= NEW_CONTACT_GAP)
            {
                expiredContacts.Add(pair.Key);
            }
        }
        foreach ((int Dealer, int Copy) key in expiredContacts)
        {
            lastContactTimes.Remove(key);
        }
        expiredContacts.Clear();
    }
}
