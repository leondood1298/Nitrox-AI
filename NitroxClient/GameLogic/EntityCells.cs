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
    // An entity added to an awake cell is put in it, not set aside as a waiter
    public static bool IsAwake(AbsoluteEntityCell cell)
    {
        return TryGet(cell.BatchId.ToUnity(), cell.CellId.ToUnity(), cell.Level, out EntityCell entityCell) && IsAwake(entityCell.state);
    }

    public static bool IsAwake(EntityCell.State state) => state is EntityCell.State.IsAwake or EntityCell.State.QueuedForSleep;

    /// <summary>
    ///     A waiter in such a cell is put back when it wakes, but the server's list of the cell's entities may have been made before it got there.
    /// </summary>
    public static bool IsWakingAfterLoadWasReported(EntityCell.State state) => state == EntityCell.State.InAwakeAsync;

    public static bool TryGetCellOf(LargeWorldEntity largeWorldEntity, out EntityCell entityCell)
    {
        return TryGetCellAt(largeWorldEntity.transform.position, (int)largeWorldEntity.cellLevel, out entityCell);
    }

    public static bool IsAwakeAt(Vector3 position, int level) => TryGetCellAt(position, level, out EntityCell entityCell) && IsAwake(entityCell.state);

    public const float ENTRY_SEARCH_DISTANCE = 64f;

    /// <summary>
    ///     Where an entity in a sleeping cell came out of the last awake cell on its way. LargeWorldEntityUpdater checks cells only every
    ///     100 frames, so a sinking item can be under the floor of a cell whose terrain is not built yet.
    /// </summary>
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
