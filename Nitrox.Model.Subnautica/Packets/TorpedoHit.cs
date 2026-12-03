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
    ///     True when the torpedo struck something, which the game explodes twice (Bullet.Update calls OnHit, then Deactivate empties
    ///     its energy and the same Update calls OnEnergyDepleted). False when it ran out of energy, which explodes it once.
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
