using System;
using System.Collections.Generic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Looks up the game's entity cells, the way <see cref="CellManager.RegisterCellEntity" /> finds the cell of an entity.
/// </summary>
public static class EntityCells
{
    /// <summary>
    ///     True if the cell can hold live entities now: an entity added to it is put in the cell, not set aside as a waiter.
    /// </summary>
    public static bool IsAwake(AbsoluteEntityCell cell)
    {
        return TryGet(cell.BatchId.ToUnity(), cell.CellId.ToUnity(), cell.Level, out EntityCell entityCell) && IsAwake(entityCell.state);
    }

    public static bool IsAwake(EntityCell.State state) => state is EntityCell.State.IsAwake or EntityCell.State.QueuedForSleep;

    /// <summary>
    ///     True for a cell that is waking up after the server was told it is loaded: an entity set aside in it as a waiter is
    ///     put back when the cell is awake, while the server's list of the cell's entities may have been made before the
    ///     entity got there, so it would not be sent again.
    /// </summary>
    public static bool IsWakingAfterLoadWasReported(EntityCell.State state) => state == EntityCell.State.InAwakeAsync;

    /// <summary>
    ///     The cell <paramref name="largeWorldEntity" /> belongs to where it stands now.
    /// </summary>
    public static bool TryGetCellOf(LargeWorldEntity largeWorldEntity, out EntityCell entityCell)
    {
        return TryGetCellAt(largeWorldEntity.transform.position, (int)largeWorldEntity.cellLevel, out entityCell);
    }

    public static bool IsAwakeAt(Vector3 position, int level) => TryGetCellAt(position, level, out EntityCell entityCell) && IsAwake(entityCell.state);

    /// <summary>
    ///     How far back along its way an entity found in a sleeping cell is followed to the cell it came from.
    /// </summary>
    public const float ENTRY_SEARCH_DISTANCE = 64f;

    /// <summary>
    ///     Where an entity now at <paramref name="position" /> in a sleeping cell, moving with <paramref name="velocity" />,
    ///     came out of the last awake cell on its way, or <paramref name="position" /> if that is not found.
    /// </summary>
    /// <remarks>
    ///     The game checks an entity's cell only every 100 frames (LargeWorldEntityUpdater.Update), so a sinking item can be
    ///     metres into a cell whose terrain is not built yet, under its floor, when the game finds it there. Where it left the
    ///     awake cell it was still above the floor: cells wake only once their terrain is built.
    /// </remarks>
    public static Vector3 GetEntryIntoSleep(Vector3 position, Vector3 velocity, Func<Vector3, bool> isAwakeAt)
    {
        float speed = velocity.magnitude;
        if (speed < 0.01f)
        {
            return position;
        }
        Vector3 back = -velocity / speed;
        float asleep = 0f;
        for (float distance = 1f; distance <= ENTRY_SEARCH_DISTANCE; distance++)
        {
            if (!isAwakeAt(position + back * distance))
            {
                asleep = distance;
                continue;
            }
            // Narrowed down to a few centimetres, always keeping a point in the sleeping cell
            float awake = distance;
            for (int i = 0; i < 6; i++)
            {
                float middle = (asleep + awake) / 2f;
                if (isAwakeAt(position + back * middle))
                {
                    awake = middle;
                }
                else
                {
                    asleep = middle;
                }
            }
            return position + back * asleep;
        }
        return position;
    }

    private static bool TryGetCellAt(Vector3 position, int level, out EntityCell entityCell)
    {
        entityCell = null;
        LargeWorldStreamer streamer = LargeWorldStreamer.main;
        if (!streamer || streamer.cellManager == null)
        {
            return false;
        }
        Int3 block = streamer.GetBlock(position);
        Int3 batchId = block / streamer.blocksPerBatch;
        Int3 cellId = block % streamer.blocksPerBatch / BatchCells.GetCellSize(level, streamer.blocksPerBatch);
        return TryGet(batchId, cellId, level, out entityCell);
    }

    private static bool TryGet(Int3 batchId, Int3 cellId, int level, out EntityCell entityCell)
    {
        entityCell = null;
        LargeWorldStreamer streamer = LargeWorldStreamer.main;
        if (!streamer || streamer.cellManager == null ||
            !((Dictionary<Int3, BatchCells>)streamer.cellManager.batch2cells).TryGetValue(batchId, out BatchCells batchCells))
        {
            return false;
        }
        entityCell = batchCells.Get(cellId, level);
        return entityCell != null;
    }
}
