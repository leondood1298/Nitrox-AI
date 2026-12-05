using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;

namespace Nitrox.Model.Subnautica.Packets;

// The last piece of a base was deconstructed; ordered like other base changes so it cannot undo a piece finished at the same moment
[Serializable]
public sealed class BaseDeconstructed : OrderedBuildPacket
{
    public NitroxId FormerBaseId { get; }
    public GhostEntity ReplacerGhost { get; }

    public BaseDeconstructed(NitroxId formerBaseId, GhostEntity replacerGhost, int operationId) : base(operationId)
    {
        FormerBaseId = formerBaseId;
        ReplacerGhost = replacerGhost;
    }
}
