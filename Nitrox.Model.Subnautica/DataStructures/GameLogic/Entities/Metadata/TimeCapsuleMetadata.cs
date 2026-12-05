using System;
using System.Collections.Generic;
using System.Runtime.Serialization;
using BinaryPack.Attributes;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

/// <summary>
///     The online service's answer for a time capsule in the world. Each client asks with its own account; the first answer is kept for everyone.
/// </summary>
[Serializable]
[DataContract]
public class TimeCapsuleMetadata : EntityMetadata
{
    [DataMember(Order = 1)]
    public bool HasCapsule { get; }

    // Reported to the online service when the capsule is opened
    [DataMember(Order = 2)]
    public string InstanceId { get; }

    // Key of the content and the encyclopedia entry
    [DataMember(Order = 3)]
    public string ContentId { get; }

    [DataMember(Order = 4)]
    public string Title { get; }

    [DataMember(Order = 5)]
    public string Text { get; }

    [DataMember(Order = 6)]
    public string ImageUrl { get; }

    [DataMember(Order = 7)]
    public List<Item> Items { get; }

    [IgnoreConstructor]
    protected TimeCapsuleMetadata()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public TimeCapsuleMetadata(bool hasCapsule, string instanceId, string contentId, string title, string text, string imageUrl, List<Item> items)
    {
        HasCapsule = hasCapsule;
        InstanceId = instanceId;
        ContentId = contentId;
        Title = title;
        Text = text;
        ImageUrl = imageUrl;
        Items = items;
    }

    public static TimeCapsuleMetadata Empty() => new(false, "", "", "", "", "", new List<Item>());

    public override string ToString()
    {
        return $"[{nameof(TimeCapsuleMetadata)} HasCapsule: {HasCapsule}, InstanceId: {InstanceId}, ContentId: {ContentId}, Title: {Title}, Items: {Items?.Count ?? 0}]";
    }

    [Serializable]
    [DataContract]
    public class Item
    {
        [DataMember(Order = 1)]
        public NitroxTechType TechType { get; }

        [DataMember(Order = 2)]
        public bool HasBattery { get; }

        [DataMember(Order = 3)]
        public NitroxTechType BatteryType { get; }

        [DataMember(Order = 4)]
        public float BatteryCharge { get; }

        [IgnoreConstructor]
        protected Item()
        {
            // Constructor for serialization. Has to be "protected" for json serialization.
        }

        public Item(NitroxTechType techType, bool hasBattery, NitroxTechType batteryType, float batteryCharge)
        {
            TechType = techType;
            HasBattery = hasBattery;
            BatteryType = batteryType;
            BatteryCharge = batteryCharge;
        }

        public override string ToString()
        {
            return $"[{nameof(Item)} TechType: {TechType}, HasBattery: {HasBattery}, BatteryType: {BatteryType}, BatteryCharge: {BatteryCharge}]";
        }
    }
}
