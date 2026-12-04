using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class LargeWorldEntity_UpdateCell_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((LargeWorldEntity t) => t.UpdateCell(default));

    /*
     * MODIFIED LINE:
     * streamer.cellManager.RegisterEntity(this);
     *
     * BECOMES:
     * LargeWorldEntity_UpdateCell_Patch.RegisterEntity(streamer.cellManager, this);
     */
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        return new CodeMatcher(instructions).MatchStartForward([
                                                new CodeMatch(OpCodes.Callvirt, Reflect.Method((CellManager t) => t.RegisterEntity(default(LargeWorldEntity)))),
                                                new CodeMatch(OpCodes.Pop),
                                            ])
                                            .SetInstructionAndAdvance(new CodeInstruction(OpCodes.Call, Reflect.Method(() => RegisterEntity(default, default))))
                                            .RemoveInstruction() // Remove Pop instruction
                                            .InstructionEnumeration();
    }

    private static void RegisterEntity(CellManager cellManager, LargeWorldEntity largeWorldEntity)
    {
        // Read before the game sets a waiter inactive, which takes its body out of the physics
        Vector3 velocity = largeWorldEntity.TryGetComponent(out Rigidbody rigidbody) && !rigidbody.isKinematic ? rigidbody.velocity : Vector3.zero;
        EntityUpdated(cellManager.RegisterEntity(largeWorldEntity), largeWorldEntity, velocity);
    }

    private static void EntityUpdated(bool success, LargeWorldEntity largeWorldEntity, Vector3 velocity)
    {
        // Successfully moving from one cell to another isn't interesting to us
        if (success)
        {
            return;
        }
        GameObject entityObject = largeWorldEntity.gameObject;

        // The entity has left the regular loaded zone
        // NB: Very important to check for selfActive because it's false when the entity is unloaded by EntityCell.AddEntity

        if (entityObject.activeSelf)
        {
            if (largeWorldEntity.TryGetNitroxId(out NitroxId nitroxId))
            {
                entityObject.EnsureComponent<OutOfCellEntity>().Init(nitroxId);
            }
            return;
        }

        // A cell waking up puts its waiters back when it is awake. Its entity list may have come from the server before this
        // entity got there, so destroying it would lose it for this game until the cell is loaded again.
        bool foundCell = EntityCells.TryGetCellOf(largeWorldEntity, out EntityCell entityCell);
        if (foundCell && EntityCells.IsWakingAfterLoadWasReported(entityCell.state))
        {
            return;
        }
        // A cell about to wake near the player: the server may still have the entity in a cell loaded here (MissingEntities)
        if (foundCell && entityCell.state == EntityCell.State.QueuedForAwake && largeWorldEntity.TryGetNitroxId(out NitroxId queuedId))
        {
            Log.Info($"[MOB1] ev=removedIntoWakingCell id={queuedId} level={(int)largeWorldEntity.cellLevel} at={entityObject.transform.position}");
        }

        // The server keeps the entity where it came into the sleeping cell, not where it sank to since, maybe under the
        // floor of that cell: the next player to load the cell, with its terrain built, lets it sink on to the floor
        int level = (int)largeWorldEntity.cellLevel;
        Vector3 lastPosition = EntityCells.GetEntryIntoSleep(entityObject.transform.position, velocity, position => EntityCells.IsAwakeAt(position, level));
        EntityPositionBroadcaster.Instance.SendLastUpdateAndDropOwnership(entityObject, lastPosition);

        // Entity was added to a sleeping cell so it's as if it was removed
        GameObject.Destroy(entityObject);
    }
}
