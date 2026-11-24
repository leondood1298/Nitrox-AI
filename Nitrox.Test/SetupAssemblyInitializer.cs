global using Nitrox.Test.Helper;
using Nitrox.Model.Core;
using Nitrox.Model.Helper;
using Nitrox.Model.Logger;

namespace Nitrox.Test;

[TestClass]
public static class SetupAssemblyInitializer
{
    // Keeps test logs, caches and settings out of the player's own Nitrox folder.
    public static string TestDataPath { get; } = Path.Combine(Path.GetTempPath(), $"NitroxTestData_{Guid.NewGuid():N}");

    [AssemblyInitialize]
    public static void AssemblyInit(TestContext context)
    {
        // Must come before anything reads NitroxDirectory, which keeps the first answer.
        Environment.SetEnvironmentVariable(NitroxDirectory.DATA_PATH_ENV_VAR_NAME, TestDataPath);
        NitroxEnvironment.Set(NitroxEnvironment.Types.TESTING);
        Log.Setup();
    }

    [AssemblyCleanup]
    public static void AssemblyCleanup()
    {
        try
        {
            Directory.Delete(TestDataPath, true);
        }
        catch (IOException)
        {
            // The logger may still hold the log file open.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
