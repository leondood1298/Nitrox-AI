using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.Communication.Packets.Processors;

// A remote player's laser cut into something sealed, or the server's word that the local player's cut opened it
internal sealed class SealedCutProcessor(SealedCuts sealedCuts) : IClientPacketProcessor<SealedCut>
{
    private readonly SealedCuts sealedCuts = sealedCuts;

    public Task Process(ClientProcessorContext context, SealedCut packet)
    {
        // Not loaded here: it spawns with the state the server keeps
        if (!NitroxEntity.TryGetObjectFrom(packet.Id, out GameObject gameObject))
        {
            return Task.CompletedTask;
        }
        if (packet.Finish)
        {
            sealedCuts.Finish(gameObject);
        }
        else
        {
            sealedCuts.AddRemoteCut(gameObject, packet.Amount);
        }
        return Task.CompletedTask;
    }
}
