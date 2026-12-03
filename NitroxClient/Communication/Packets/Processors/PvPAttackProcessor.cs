using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class PvPAttackProcessor : IClientPacketProcessor<PvPAttack>
{
    public Task Process(ClientProcessorContext context, PvPAttack packet)
    {
        if (Player.main && Player.main.liveMixin)
        {
            Player.main.liveMixin.TakeDamage(packet.Damage, default, GetDamageType(packet.Type));
        }
        return Task.CompletedTask;
    }

    // The game doubles heat damage on a player (DamageSystem.CalculateDamage)
    internal static DamageType GetDamageType(PvPAttack.AttackType attackType) => attackType switch
    {
        PvPAttack.AttackType.HeatbladeHit => DamageType.Heat,
        _ => DamageType.Normal
    };
}
