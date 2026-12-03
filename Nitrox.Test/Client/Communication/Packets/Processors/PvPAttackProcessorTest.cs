using Nitrox.Model.Subnautica.Packets;

namespace NitroxClient.Communication.Packets.Processors;

[TestClass]
public sealed class PvPAttackProcessorTest
{
    [TestMethod]
    public void AThermobladeHitIsTakenAsHeat()
    {
        // Trial fplay1, S12: taken as plain damage a thermoblade did 20 to a player, half of what the game makes of heat
        PvPAttackProcessor.GetDamageType(PvPAttack.AttackType.HeatbladeHit).Should().Be(DamageType.Heat);
    }

    [TestMethod]
    public void AKnifeHitIsTakenAsPlainDamage()
    {
        PvPAttackProcessor.GetDamageType(PvPAttack.AttackType.KnifeHit).Should().Be(DamageType.Normal);
    }
}
