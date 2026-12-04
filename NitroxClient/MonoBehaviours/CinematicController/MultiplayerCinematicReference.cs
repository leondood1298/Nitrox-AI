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
            controllers.TryGetValue(identifier, out MultiplayerCinematicController controller) && IsCurrent(controller, identifier))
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
    ///     An entry keeps the identifier of its registration; a base that shifts its cells changes it since.
    /// </summary>
    private bool IsCurrent(MultiplayerCinematicController controller, int identifier) =>
        IsInPlace(controller) && GetIdentifier(controller.PlayerController.gameObject, gameObject) == identifier;

    /// <summary>
    ///     Identifies a cinematic controller under its entity alike in every client. Base.CachePiece takes "(Clone)" off a
    ///     piece it keeps for reuse, so a piece made again in a session is named unlike one loaded at join or on a resync.
    ///     In a base, the place its piece holds in the base's own data tells apart pieces of the same kind.
    /// </summary>
    public static int GetIdentifier(GameObject controller, GameObject reference)
    {
        Int3? cell = null;
        Base.Direction? direction = null;
        if (reference.TryGetComponent(out Base @base))
        {
            // Set by Base.BuildGeometry on every build: a face piece (hatch, bulkhead) has its face, a cell piece its bounds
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
                // A cell object takes the cell of the first piece spawned into it, which can be any cell of a larger room
                cell = @base.NormalizeCell(baseCell.cell);
            }
        }
        return GetIdentifierText(controller.GetHierarchyPath(reference), cell, direction).GetHashCode();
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

    /// <summary>
    ///     Finds the reference a cinematic sent for <paramref name="entityObject" /> is registered on, and its identifier
    ///     there. A controller under an entity of its own inside another one (the Cyclops' vehicle bay) is sent with that
    ///     nearest entity but registered on the outer one (VehicleEntitySpawner).
    /// </summary>
    public static bool TryResolve(GameObject entityObject, string key, int identifier, out MultiplayerCinematicReference reference, out int resolvedIdentifier)
    {
        resolvedIdentifier = identifier;
        if (entityObject.TryGetComponent(out reference))
        {
            return true;
        }
        if (!entityObject.TryGetComponentInParent(out reference, true))
        {
            return false;
        }
        foreach (PlayerCinematicController playerController in entityObject.GetComponentsInChildren<PlayerCinematicController>(true))
        {
            if (playerController.playerViewAnimationName == key && playerController.TryGetComponentInParent(out NitroxEntity entity, true) &&
                entity.gameObject == entityObject && GetIdentifier(playerController.gameObject, entityObject) == identifier)
            {
                resolvedIdentifier = GetIdentifier(playerController.gameObject, reference.gameObject);
                return true;
            }
        }
        return false;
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
        if (controllers.TryGetValue(identifier, out MultiplayerCinematicController registered) && IsCurrent(registered, identifier))
        {
            return;
        }

        // Registered before under another identifier (a base can shift its cells): its own controller is kept. An object
        // can hold several cinematics (a hatch's way in and out, a bulkhead's four), each with its own controller.
        MultiplayerCinematicController controller = MultiplayerCinematicController.FindFor(playerController);
        if (!controller)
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
