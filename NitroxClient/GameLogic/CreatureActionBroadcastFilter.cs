using System.Collections.Generic;
using Nitrox.Model.DataStructures;

namespace NitroxClient.GameLogic;

/// <summary>
///     The game chooses an action on every behaviour update, usually the same one, so only changes and periodic resends are sent.
/// </summary>
public sealed class CreatureActionBroadcastFilter(float resendAfterSeconds)
{
    internal const int MAX_TRACKED_CREATURES = 512;

    private readonly Dictionary<NitroxId, LastSent> lastSentByCreature = [];

    // Only sent when a creature stops a replayed action: the other clients assume it of a creature they hear nothing about
    public const string NO_ACTION = "";

    public bool ShouldSend(NitroxId creatureId, string actionTypeName, float now)
    {
        bool known = lastSentByCreature.TryGetValue(creatureId, out LastSent last);
        if (actionTypeName == NO_ACTION && (!known || last.ActionTypeName == NO_ACTION))
        {
            return false;
        }
        if (known && last.ActionTypeName == actionTypeName && now - last.Time < resendAfterSeconds)
        {
            return false;
        }

        if (lastSentByCreature.Count >= MAX_TRACKED_CREATURES && !lastSentByCreature.ContainsKey(creatureId))
        {
            // Creatures that died or went out of range are never removed one by one
            lastSentByCreature.Clear();
        }
        lastSentByCreature[creatureId] = new LastSent(actionTypeName, now);
        return true;
    }

    private readonly record struct LastSent(string ActionTypeName, float Time);
}
