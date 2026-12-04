using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     Syncs the trail of a pathfinder tool (DiveReel) through its <see cref="DiveReelMetadata" />.
/// </summary>
public class DiveReels
{
    private readonly Entities entities;

    // A tool spawned again (taken by another player) shows its trail again; the old copy's nodes are removed
    private readonly Dictionary<NitroxId, List<DiveReelNode>> shownNodes = [];

    public DiveReels(Entities entities)
    {
        this.entities = entities;
    }

    public void TrailChanged(DiveReel diveReel)
    {
        if (diveReel.TryGetNitroxId(out NitroxId id) && entities.IsKnownEntity(id))
        {
            entities.EntityMetadataChanged(diveReel, id);
        }
    }

    // As DiveReel.OnProtoDeserialize does on load
    public void ShowTrail(DiveReel diveReel, DiveReelMetadata metadata)
    {
        RemoveShownNodes(diveReel);

        diveReel.nodePositions = [];
        foreach (Nitrox.Model.DataStructures.Unity.NitroxVector3 position in metadata.NodePositions ?? [])
        {
            diveReel.nodePositions.Add(position.ToUnity());
        }

        bool isFirst = true;
        foreach (Vector3 position in diveReel.nodePositions)
        {
            // A reeled-in node is kept as a zero position
            if (position == Vector3.zero)
            {
                continue;
            }
            diveReel.CreateNewNode(position, isFirst, true);
            isFirst = false;
        }

        if (diveReel.TryGetNitroxId(out NitroxId id))
        {
            shownNodes[id] = [.. diveReel.nodes];
        }
    }

    private void RemoveShownNodes(DiveReel diveReel)
    {
        if (diveReel.TryGetNitroxId(out NitroxId id) && shownNodes.TryGetValue(id, out List<DiveReelNode> nodes))
        {
            foreach (DiveReelNode node in nodes)
            {
                if (node)
                {
                    Object.Destroy(node.gameObject);
                }
            }
            shownNodes.Remove(id);
        }
        if (diveReel.nodes != null)
        {
            foreach (DiveReelNode node in diveReel.nodes)
            {
                if (node)
                {
                    Object.Destroy(node.gameObject);
                }
            }
            diveReel.nodes.Clear();
        }
        diveReel.lastNodeTransform = null;
    }
}
