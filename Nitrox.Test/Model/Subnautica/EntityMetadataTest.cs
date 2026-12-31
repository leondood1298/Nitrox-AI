using System.Runtime.CompilerServices;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Packets;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;

namespace Nitrox.Test.Model.Subnautica;

[TestClass]
public sealed class EntityMetadataTest
{
    public static IEnumerable<object[]> MetadataTypes =>
        typeof(EntityMetadata).Assembly.GetTypes()
                              .Where(type => type.IsClass && !type.IsAbstract && typeof(EntityMetadata).IsAssignableFrom(type))
                              .Select(type => new object[] { type });

    [TestMethod]
    [DynamicData(nameof(MetadataTypes))]
    public void ToStringDoesNotThrowForAMetadataWithOnlyDefaultValues(Type type)
    {
        // The server logs metadata with ToString; a member the save or the network left empty must not turn that into an exception
        EntityMetadata metadata = CreateWithDefaultValues(type);

        Func<string> print = metadata.ToString;

        print.Should().NotThrow();
    }

    public static IEnumerable<object[]> CutMetadata =>
    [
        [new StarshipDoorMetadata(true, false, true, 42.5f)],
        [new SupplyCrateMetadata(false, true, 42.5f)]
    ];

    [TestMethod]
    [DynamicData(nameof(CutMetadata))]
    public void UpdateCarriesTheOpenStateAndTheCutProgressToOtherPlayers(EntityMetadata metadata)
    {
        Packet.InitSerializer();

        EntityMetadataUpdate received = (EntityMetadataUpdate)Packet.Deserialize(new EntityMetadataUpdate(new NitroxId(), metadata).Serialize());

        received.NewValue.Should().BeEquivalentTo(metadata, options => options.RespectingRuntimeTypes());
    }

    private static EntityMetadata CreateWithDefaultValues(Type type)
    {
        // The serialization constructor is the one the save and the network use, so it gives exactly the values they leave unset
        ConstructorInfo constructor = type.GetConstructor(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic, Type.EmptyTypes);
        if (constructor != null)
        {
            return (EntityMetadata)constructor.Invoke([]);
        }
        return (EntityMetadata)RuntimeHelpers.GetUninitializedObject(type);
    }
}
