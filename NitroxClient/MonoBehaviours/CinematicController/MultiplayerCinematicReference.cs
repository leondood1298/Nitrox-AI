using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using NitroxClient.GameLogic;
using UnityEngine;

namespace NitroxClient.MonoBehaviours.CinematicController;

public class MultiplayerCinematicReference : MonoBehaviour
{
    private readonly Dictionary<string, Dictionary<int, MultiplayerCinematicController>> controllerByKey = [];

    private bool isEscapePod;

    private void Start()
    {
        // TODO: Currently only single EscapePod is supported, therefor EscapePod.main. Can probably be removed after we use one pod per intro sequence
        isEscapePod = gameObject == EscapePod.main.gameObject;
    }

    public void CallStartCinematicMode(string key, int identifier, RemotePlayer player)
    {
        if(isEscapePod && this.Resolve<LocalPlayer>().IntroCinematicMode is IntroCinematicMode.PLAYING or IntroCinematicMode.SINGLEPLAYER) return;

        GetLiveController(key, identifier).CallStartCinematicMode(player);
    }

    public void CallCinematicModeEnd(string key, int identifier, RemotePlayer player)
    {
        if(isEscapePod && this.Resolve<LocalPlayer>().IntroCinematicMode is IntroCinematicMode.PLAYING or IntroCinematicMode.SINGLEPLAYER) return;

        GetLiveController(key, identifier).CallCinematicModeEnd(player);
    }

    private MultiplayerCinematicController GetLiveController(string key, int identifier)
    {
        if (controllerByKey.TryGetValue(key, out Dictionary<int, MultiplayerCinematicController> controllers) &&
            controllers.TryGetValue(identifier, out MultiplayerCinematicController controller) && IsInPlace(controller))
        {
            return controller;
        }

        // The entry may be of a piece made again since (see AddController): the controller in its place is taken instead
        foreach (PlayerCinematicController playerController in GetComponentsInChildren<PlayerCinematicController>(true))
        {
            if (playerController.playerViewAnimationName == key && playerController.TryGetComponentInParent(out NitroxEntity entity, true) &&
                entity.gameObject == gameObject && GetIdentifier(playerController.gameObject, gameObject) == identifier)
            {
                AddController(playerController);
                return controllerByKey[key][identifier];
            }
        }
        throw new KeyNotFoundException($"There was no entry for the identifier {identifier} of key {key} at {gameObject.GetFullHierarchyPath()}");
    }

    /// <summary>
    ///     Base.ClearGeometry takes a piece out of the base before destroying it at the frame's end, so a controller that is
    ///     no longer under this object is about to go even while it still exists.
    /// </summary>
    private bool IsInPlace(MultiplayerCinematicController controller) => controller && controller.transform.IsChildOf(transform);

    /// <summary>
    ///     Identifies a cinematic controller under its entity alike in every client. Base.CachePiece takes "(Clone)" off a
    ///     piece it keeps for reuse, so a piece made again in a session is named unlike one loaded at join or on a resync.
    ///     The base cell tells apart pieces of the same kind in one base.
    /// </summary>
    public static int GetIdentifier(GameObject controller, GameObject reference)
    {
        Int3? cell = null;
        if (reference.TryGetComponent(out Base @base) && controller.TryGetComponentInParent(out BaseCell baseCell, true))
        {
            // A cell object takes the cell of the first piece spawned into it, which can be any cell of a larger room
            cell = @base.NormalizeCell(baseCell.cell);
        }
        return GetIdentifierText(controller.GetHierarchyPath(reference), cell).GetHashCode();
    }

    internal static string GetIdentifierText(string hierarchyPath, Int3? cell)
    {
        string path = hierarchyPath.Replace("(Clone)", "");
        return cell.HasValue ? $"{cell.Value.x},{cell.Value.y},{cell.Value.z}/{path}" : path;
    }

    public void AddController(PlayerCinematicController playerController)
    {
        MultiplayerCinematicController[] allControllers = controllerByKey.SelectMany(n => n.Value.Select(x => x.Value)).Where(IsInPlace).ToArray();

        if (!controllerByKey.TryGetValue(playerController.playerViewAnimationName, out Dictionary<int, MultiplayerCinematicController> controllers))
        {
            controllers = new Dictionary<int, MultiplayerCinematicController>();
            controllerByKey.Add(playerController.playerViewAnimationName, controllers);
        }

        int identifier = GetIdentifier(playerController.gameObject, gameObject);

        // A base makes the pieces of changed cells again (Base.RebuildGeometry), all of them on a resync, and the new
        // controller can start before the old one is destroyed: it takes the place of one that is gone or going.
        if (controllers.TryGetValue(identifier, out MultiplayerCinematicController registered) && IsInPlace(registered))
        {
            return;
        }

        // Registered before under another identifier (a base can shift its cells): the same controller is kept
        if (!playerController.TryGetComponent(out MultiplayerCinematicController controller))
        {
            controller = MultiplayerCinematicController.Initialize(playerController);
            controller.AddOtherControllers(allControllers);
            foreach (MultiplayerCinematicController? x in allControllers)
            {
                x.AddOtherControllers([controller]);
            }
        }

        controllers[identifier] = controller;
    }
}
