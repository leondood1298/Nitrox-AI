using System;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
///     Sent by a game for the Seamoths and Prawn Suits whose surroundings changed in that game: whether the world around
///     each is built there (its WorldSettledTracker), which is when that game could simulate it. The game holds an
///     unpiloted vehicle still where the world is not built. One packet carries every vehicle that changed at once, as
///     after a join.
/// </summary>
[Serializable]
public sealed class VehicleSurroundingsReport(List<NitroxId> settled, List<NitroxId> unsettled) : Packet
{
    public List<NitroxId> Settled { get; } = settled;
    public List<NitroxId> Unsettled { get; } = unsettled;
}
