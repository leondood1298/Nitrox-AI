using System.IO;
using System.Security.Cryptography;
using Nitrox.Server.Subnautica.Models.Serialization;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

/// <summary>
///     An identifier this world keeps in its save folder; joining clients derive the key their player name is tied to
///     from it. It is sent to every connecting client and is no secret.
/// </summary>
internal sealed class WorldIdentity
{
    internal const string FILE_NAME = "WorldIdentity.txt";

    private readonly Func<string> saveDirectoryProvider;
    private readonly ILogger<WorldIdentity> logger;
    private readonly Lock valueLock = new();
    private string? value;

    public WorldIdentity(IOptions<ServerStartOptions> startOptions, ILogger<WorldIdentity> logger) : this(() => startOptions.Value.GetServerSavePath(), logger)
    {
    }

    internal WorldIdentity(Func<string> saveDirectoryProvider, ILogger<WorldIdentity> logger)
    {
        this.saveDirectoryProvider = saveDirectoryProvider;
        this.logger = logger;
    }

    // Keys tied before were derived from another identifier (or none), so they can no longer match
    public bool CreatedThisRun
    {
        get
        {
            _ = Value;
            return createdThisRun;
        }
    }

    private bool createdThisRun;

    public string Value
    {
        get
        {
            lock (valueLock)
            {
                return value ??= LoadOrCreate();
            }
        }
    }

    private string LoadOrCreate()
    {
        string directory = saveDirectoryProvider();
        string path = Path.Combine(directory, FILE_NAME);
        try
        {
            if (File.Exists(path))
            {
                string stored = File.ReadAllText(path).Trim();
                if (stored.Length > 0)
                {
                    return stored;
                }
                logger.ZLogWarning($"{FILE_NAME} is empty, making a new world identity: player names are tied again on their next join");
            }
        }
        catch (Exception ex)
        {
            logger.ZLogError(ex, $"Could not read {path}, making a new world identity: player names are tied again on their next join");
        }

        createdThisRun = true;
        string created = Convert.ToHexString(RandomNumberGenerator.GetBytes(16));
        try
        {
            Directory.CreateDirectory(directory);
            string temporary = $"{path}.tmp";
            File.WriteAllText(temporary, created);
            File.Move(temporary, path, true);
        }
        catch (Exception ex)
        {
            logger.ZLogError(ex, $"Could not write {path}: the world identity lasts only until the server stops");
        }
        return created;
    }
}
