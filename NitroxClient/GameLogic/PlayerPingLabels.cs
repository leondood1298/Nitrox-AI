using System;

namespace NitroxClient.GameLogic;

/// <summary>
///     A player's ping text, built by the client that shows it, in its own language.
/// </summary>
public static class PlayerPingLabels
{
    public const string TEMPLATE_KEY = "Nitrox_PlayerPinged";

    public static string Build(string template, string playerName, string targetTechType, string targetName, Func<string, string> localize)
    {
        string target = string.IsNullOrEmpty(targetTechType) ? targetName ?? string.Empty : localize(targetTechType);
        return template.Replace("{PLAYER}", playerName).Replace("{TARGET}", target);
    }
}
