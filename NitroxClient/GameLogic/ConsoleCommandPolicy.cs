using System;
using System.Collections.Generic;
using Nitrox.Model.DataStructures.GameLogic;

namespace NitroxClient.GameLogic;

/// <summary>
///     Who may use the game's developer console, and which commands are refused because they change only this client.
///     Enforced on the client only.
/// </summary>
public static class ConsoleCommandPolicy
{
    // The commands the console sends to the server need admin too
    public const Perms REQUIRED_PERMS = Perms.ADMIN;

    private static readonly HashSet<string> REFUSED = new(StringComparer.OrdinalIgnoreCase)
    {
        "autobuildbase",
        "collect",
        "create",
        "crush",
        "damagebase",
        "damagesub",
        "daynight",
        "dig",
        "dummy",
        "endsession",
        "entreset",
        "fixleaks",
        "flood",
        "forcerocketready",
        "gamereset",
        "infectionreveal",
        "killent",
        "lavashell",
        "pcannon",
        "playerinfection",
        "pulseradio",
        "randomloot",
        "randomsupplyloot",
        "rebuildbase",
        "schedule",
        "setwpcage",
        "spawnloot",
        "spawnperf",
        "unlockdoors"
    };

    public static bool IsConsoleAllowed(bool disabledByServer, Perms perms) => !disabledByServer || perms >= REQUIRED_PERMS;

    public static bool MaySubmit(Perms perms) => perms >= REQUIRED_PERMS;

    public static bool IsRefused(string line) => REFUSED.Contains(GetCommandName(line));

    private static string GetCommandName(string line)
    {
        string trimmed = (line ?? "").Trim();
        int end = trimmed.IndexOfAny([' ', '\t']);
        return end == -1 ? trimmed : trimmed.Substring(0, end);
    }
}
