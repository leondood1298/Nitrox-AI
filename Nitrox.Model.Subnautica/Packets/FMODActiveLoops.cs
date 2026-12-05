using System;
using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

// Entity sound loops playing right now, sent to a joining player
[Serializable]
public class FMODActiveLoops : Packet
{
    public List<Loop> Loops { get; }

    public FMODActiveLoops(List<Loop> loops)
    {
        Loops = loops;
    }

    public override string ToString() => $"[{nameof(FMODActiveLoops)} {Loops.Count} loops]";

    [Serializable]
    public class Loop
    {
        public NitroxId Id { get; }
        public string AssetPath { get; }
        public float Volume { get; }

        public Loop(NitroxId id, string assetPath, float volume)
        {
            Id = id;
            AssetPath = assetPath;
            Volume = volume;
        }
    }
}
