using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata
{
    // Also holds the laser cut state (Sealed), as an entity has one metadata slot
    [Serializable]
    [DataContract]
    public class StarshipDoorMetadata : EntityMetadata
    {
        [DataMember(Order = 1)]
        public bool DoorLocked { get; }

        [DataMember(Order = 2)]
        public bool DoorOpen { get; }

        [DataMember(Order = 3)]
        public bool Sealed { get; }

        [DataMember(Order = 4)]
        public float OpenedAmount { get; }

        [IgnoreConstructor]
        protected StarshipDoorMetadata()
        {
            //Constructor for serialization. Has to be "protected" for json serialization.
        }

        public StarshipDoorMetadata(bool doorLocked, bool doorOpen, bool @sealed, float openedAmount)
        {
            DoorLocked = doorLocked;
            DoorOpen = doorOpen;
            Sealed = @sealed;
            OpenedAmount = openedAmount;
        }

        public override string ToString()
        {
            return $"[StarshipDoorMetadata DoorLocked: {DoorLocked} DoorOpen: {DoorOpen} Sealed: {Sealed} OpenedAmount: {OpenedAmount}]";
        }
    }
}
