using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets;

[Serializable]
public class TorpedoHit : Packet
{
    public NitroxId BulletId { get; }
    public NitroxVector3 Position { get; }
    public NitroxQuaternion Rotation { get; }

    /// <summary>
    ///     A struck torpedo explodes twice in the game (Bullet.Update calls OnHit, then OnEnergyDepleted); one out of energy explodes once.
    /// </summary>
    public bool Collided { get; }

    public TorpedoHit(NitroxId bulletId, NitroxVector3 position, NitroxQuaternion rotation, bool collided)
    {
        BulletId = bulletId;
        Position = position;
        Rotation = rotation;
        Collided = collided;
    }
}
