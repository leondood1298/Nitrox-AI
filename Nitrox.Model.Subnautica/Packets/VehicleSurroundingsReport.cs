using System;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

/// <summary>
///     Seamoths and Prawn Suits whose surrounding world is now built (or no longer) on the sending client, which is when it could simulate them.
/// </summary>
[Serializable]
public sealed class VehicleSurroundingsReport(List<NitroxId> settled, List<NitroxId> unsettled) : Packet
{
    public List<NitroxId> Settled { get; } = settled;
    public List<NitroxId> Unsettled { get; } = unsettled;
}
