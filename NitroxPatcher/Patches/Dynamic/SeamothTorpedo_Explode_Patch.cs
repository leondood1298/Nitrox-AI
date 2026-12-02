using System.Reflection;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.Packets;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Broadcasts torpedo explosion
/// </summary>
public sealed partial class SeamothTorpedo_Explode_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((SeamothTorpedo t) => t.Explode());

    public static void Prefix(SeamothTorpedo __instance)
    {
        // A torpedo that struck something was already broadcast by SeamothTorpedo_OnHit_Patch: this is one that ran out of energy
        BroadcastExplosion(__instance, false);
    }

    /// <summary>
    ///     Sends the torpedo's explosion once, with whether it struck something: the other games then explode their copy as many
    ///     times as this game does (see <see cref="TorpedoHit.Collided" />).
    /// </summary>
    public static void BroadcastExplosion(SeamothTorpedo torpedo, bool collided)
    {
        if (torpedo.GetComponent<BulletManager.RemotePlayerBullet>() || !torpedo.TryGetNitroxId(out NitroxId bulletId))
        {
            return;
        }
        // When Bullet.Update detects a collision with the spherecast, it calls Deactivate which sets _energy to 0
        // So Bullet.OnEnergyDepleted is also called by Bullet.Update, therefore Explode is executed twice
        // We can mark the torpedo as if it was a remote torpedo so we don't send a hit packet twice
        torpedo.gameObject.AddComponent<BulletManager.RemotePlayerBullet>();

        NitroxVector3 position = torpedo.tr.position.ToDto();
        NitroxQuaternion rotation = torpedo.tr.rotation.ToDto();

        Resolve<IPacketSender>().Send(new TorpedoHit(bulletId, position, rotation, collided));
    }
}
