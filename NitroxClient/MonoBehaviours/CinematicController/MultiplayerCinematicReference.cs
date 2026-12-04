using UnityEngine;

namespace NitroxClient.MonoBehaviours.CinematicController;

/// <summary>
///     Finds a cinematic controller from what a remote player's cinematic names: its nearest entity, its key and an
///     identifier under that entity that every client computes alike.
/// </summary>
public static class MultiplayerCinematicReference
{
    public static bool TryFindController(GameObject entityObject, string key, int identifier, out PlayerCinematicController found)
    {
        foreach (PlayerCinematicController controller in entityObject.GetComponentsInChildren<PlayerCinematicController>(true))
        {
            if (controller.playerViewAnimationName == key && GetIdentifier(controller.gameObject, entityObject) == identifier &&
                controller.TryGetComponentInParent(out NitroxEntity entity, true) && entity.gameObject == entityObject)
            {
                found = controller;
                return true;
            }
        }
        found = null;
        return false;
    }

    /// <summary>
    ///     Base.CachePiece takes "(Clone)" off a piece it keeps for reuse, so names alone differ between clients. In a base,
    ///     the place the piece holds in the base's own data tells apart pieces of the same kind.
    /// </summary>
    public static int GetIdentifier(GameObject controller, GameObject entityObject)
    {
        Int3? cell = null;
        Base.Direction? direction = null;
        if (entityObject.TryGetComponent(out Base @base))
        {
            if (controller.TryGetComponentInParent(out BaseDeconstructable deconstructable, true))
            {
                cell = deconstructable.face?.cell ?? deconstructable.bounds.mins;
                direction = deconstructable.face?.direction;
            }
            else if (controller.TryGetComponentInParent(out BaseExplicitFace explicitFace, true) && explicitFace.face.HasValue)
            {
                cell = explicitFace.face.Value.cell;
                direction = explicitFace.face.Value.direction;
            }
            else if (controller.TryGetComponentInParent(out BaseCell baseCell, true))
            {
                cell = @base.NormalizeCell(baseCell.cell);
            }
        }
        return GetIdentifierText(controller.GetHierarchyPath(entityObject), cell, direction).GetHashCode();
    }

    internal static string GetIdentifierText(string hierarchyPath, Int3? cell, Base.Direction? direction)
    {
        string path = hierarchyPath.Replace("(Clone)", "");
        if (!cell.HasValue)
        {
            return path;
        }
        return $"{cell.Value.x},{cell.Value.y},{cell.Value.z},{(direction.HasValue ? (int)direction.Value : -1)}/{path}";
    }
}
