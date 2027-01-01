using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Nitrox.Model.Configuration;
using Nitrox.Server.Subnautica.Extensions;
using Nitrox.Server.Subnautica.Models.GameLogic;

namespace Nitrox.Test.Server.GameLogic;

/// <summary>
///     The world's identity is made once, kept in the save folder and comes back with it, also from a backup.
/// </summary>
[TestClass]
public sealed class WorldIdentityTest
{
    private readonly IOptions<ServerStartOptions> world = NewWorld();

    [TestMethod]
    public void ANewWorldGetsAnIdentityItKeeps()
    {
        WorldIdentity first = new(world, NullLogger<WorldIdentity>.Instance);

        string identity = first.Value;

        identity.Should().NotBeNullOrWhiteSpace();
        first.CreatedThisRun.Should().BeTrue();
        File.ReadAllText(Path.Combine(world.Value.GetServerSavePath(), WorldIdentity.FILE_NAME)).Should().Be(identity);

        WorldIdentity afterRestart = new(world, NullLogger<WorldIdentity>.Instance);
        afterRestart.Value.Should().Be(identity);
        afterRestart.CreatedThisRun.Should().BeFalse();
    }

    [TestMethod]
    public void AWorldRestoredFromABackupKeepsItsIdentity()
    {
        string identity = new WorldIdentity(world, NullLogger<WorldIdentity>.Instance).Value;
        // A backup copies every file of the save folder, and restoring copies them back
        IOptions<ServerStartOptions> restored = NewWorld();
        Directory.CreateDirectory(restored.Value.GetServerSavePath());
        File.Copy(Path.Combine(world.Value.GetServerSavePath(), WorldIdentity.FILE_NAME), Path.Combine(restored.Value.GetServerSavePath(), WorldIdentity.FILE_NAME));

        new WorldIdentity(restored, NullLogger<WorldIdentity>.Instance).Value.Should().Be(identity);
    }

    [TestMethod]
    public void WorldsGetDifferentIdentities()
    {
        new WorldIdentity(world, NullLogger<WorldIdentity>.Instance).Value
            .Should().NotBe(new WorldIdentity(NewWorld(), NullLogger<WorldIdentity>.Instance).Value);
    }

    private static IOptions<ServerStartOptions> NewWorld() => Options.Create(new ServerStartOptions { SaveName = $"identity-{Guid.NewGuid():N}" });
}
