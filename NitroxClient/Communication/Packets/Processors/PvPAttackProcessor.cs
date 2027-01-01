using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class PvPAttackProcessor : IClientPacketProcessor<PvPAttack>
{
    public Task Process(ClientProcessorContext context, PvPAttack packet)
    {
        if (Player.main && Player.main.liveMixin)
        {
            // The game doubles heat damage on a player (DamageSystem.CalculateDamage)
            DamageType damageType = packet.Type == PvPAttack.AttackType.HeatbladeHit ? DamageType.Heat : DamageType.Normal;
            Player.main.liveMixin.TakeDamage(packet.Damage, default, damageType);
        }
        return Task.CompletedTask;
    }
}
