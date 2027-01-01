using System;
using System.Collections.Generic;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// Not every player is aboard
[Serializable]
public class RocketLaunchRefused : Packet
{
    public List<string> PlayersNotAboard { get; }

    public RocketLaunchRefused(List<string> playersNotAboard)
    {
        PlayersNotAboard = playersNotAboard;
    }
}
