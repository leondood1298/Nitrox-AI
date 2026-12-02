using System;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;

namespace Nitrox.Model.Subnautica.Packets
{
    [Serializable]
    public class ExosuitArmActionPacket : Packet
    {
        public TechType TechType { get; }
        public NitroxId ExosuitId { get; }
        public Exosuit.Arm ArmSide { get; }
        public ExosuitArmAction ArmAction { get; }

        public ExosuitArmActionPacket(TechType techType, NitroxId exosuitId, Exosuit.Arm armSide, ExosuitArmAction armAction)
        {
            TechType = techType;
            ExosuitId = exosuitId;
            ArmSide = armSide;
            ArmAction = armAction;
        }

        public override string ToString()
        {
            return $"[ExosuitArmAction - TechType: {TechType}, ExosuitId:{ExosuitId}, ArmSide: {ArmSide}, ArmAction: {ArmAction}]";
        }
    }

    public enum ExosuitArmAction
    {
        START_USE_TOOL,
        END_USE_TOOL,
        ALT_HIT,

        /// <summary>The drill arm began to bite into something: the rock-hit sound and the sparks start.</summary>
        DRILL_HIT_START,

        /// <summary>The drill arm hits nothing any more: the game stops its effects (sounds and sparks).</summary>
        DRILL_HIT_END
    }
}
