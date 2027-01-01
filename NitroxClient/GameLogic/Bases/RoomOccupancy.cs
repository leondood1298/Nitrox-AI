using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using UnityEngine;

namespace NitroxClient.GameLogic.Bases;

/// <summary>
///     Blocks deconstructing a room or corridor while any player is inside it.
/// </summary>
public class RoomOccupancy(PlayerManager playerManager)
{
    private readonly PlayerManager playerManager = playerManager;

    public void DeconstructionAllowed(BaseDeconstructable deconstructable, ref bool result, ref string reason)
    {
        if (!result || !BuildingHandler.Main || !deconstructable.deconstructedBase || !deconstructable.deconstructedBase.TryGetNitroxId(out NitroxId baseId))
        {
            return;
        }
        BuildUtils.DeconstructionAllowed(baseId, ref result, ref reason);
        // A face (window, hatch, reinforcement, module) leaves the room standing
        if (!result || deconstructable.face.HasValue)
        {
            return;
        }
        foreach (Vector3 position in PlayerPositions())
        {
            if (deconstructable.bounds.Contains(deconstructable.deconstructedBase.WorldToGrid(position)))
            {
                result = false;
                reason = Language.main.Get("PlayerObstacle");
                return;
            }
        }
    }

    private IEnumerable<Vector3> PlayerPositions()
    {
        if (Player.main)
        {
            yield return Player.main.transform.position;
        }
        foreach (RemotePlayer remotePlayer in playerManager.GetAll())
        {
            if (remotePlayer.Body)
            {
                yield return remotePlayer.Body.transform.position;
            }
        }
    }
}
