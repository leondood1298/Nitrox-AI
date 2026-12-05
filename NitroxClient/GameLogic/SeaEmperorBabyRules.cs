using System;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Nitrox.Model.DataStructures;

namespace NitroxClient.GameLogic;

public static class SeaEmperorBabyRules
{
    // As SeaEmperorBabiesSpawner sets for each baby outside the prison
    public const int OUTSIDE_DROP_LIMIT = 5;

    /// <summary>
    ///     Made from the spawner's position, so every client gives the same baby the same id.
    /// </summary>
    public static NitroxId GetBabyId(float spawnerX, float spawnerY, float spawnerZ, int spawnPointIndex)
    {
        return MakeId(spawnerX, spawnerY, spawnerZ, $"baby{spawnPointIndex}");
    }

    public static NitroxId GetCureBallId(float spawnerX, float spawnerY, float spawnerZ, int spawnPointIndex)
    {
        return MakeId(spawnerX, spawnerY, spawnerZ, $"ball{spawnPointIndex}");
    }

    public static NitroxId GetClaimId(float spawnerX, float spawnerY, float spawnerZ)
    {
        return MakeId(spawnerX, spawnerY, spawnerZ, "claim");
    }

    // DropEnzymes.Update disables itself at the limit
    public static bool StillDrops(int dropCount, int dropLimit)
    {
        return dropLimit <= 0 || dropCount < dropLimit;
    }

    private static NitroxId MakeId(float x, float y, float z, string what)
    {
        // Rounded, so tiny float differences give the same id on every client
        string key = string.Join(":", "SeaEmperorBabiesSpawner", Rounded(x), Rounded(y), Rounded(z), what);
        using MD5 md5 = MD5.Create();
        return new NitroxId(new Guid(md5.ComputeHash(Encoding.UTF8.GetBytes(key))));
    }

    private static string Rounded(float value)
    {
        // Invariant: some cultures write the minus sign differently
        return ((int)Math.Round(value)).ToString(CultureInfo.InvariantCulture);
    }
}
