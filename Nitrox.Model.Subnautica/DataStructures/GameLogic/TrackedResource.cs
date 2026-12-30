using System;
using System.Runtime.Serialization;
using BinaryPack.Attributes;
using Nitrox.Model.DataStructures;
using Nitrox.Model.DataStructures.Unity;

namespace Nitrox.Model.Subnautica.DataStructures.GameLogic;

/// <summary>
///     An entry of the game's ResourceTrackerDatabase, which is where scanner rooms look for resources.
/// </summary>
[Serializable]
[DataContract]
public class TrackedResource
{
    [DataMember(Order = 1)]
    public NitroxId Id { get; }

    /// <summary>
    ///     What the resource is listed as. This can be different from the entity's own type, e.g. for fragments.
    /// </summary>
    [DataMember(Order = 2)]
    public NitroxTechType TechType { get; }

    [DataMember(Order = 3)]
    public NitroxVector3 Position { get; }

    [IgnoreConstructor]
    protected TrackedResource()
    {
        // Constructor for serialization. Has to be "protected" for json serialization.
    }

    public TrackedResource(NitroxId id, NitroxTechType techType, NitroxVector3 position)
    {
        Id = id;
        TechType = techType;
        Position = position;
    }

    public override string ToString()
    {
        return $"[{nameof(TrackedResource)} Id: {Id}, TechType: {TechType}, Position: {Position}]";
    }
}
