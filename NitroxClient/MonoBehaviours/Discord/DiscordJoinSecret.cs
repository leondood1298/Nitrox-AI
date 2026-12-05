namespace NitroxClient.MonoBehaviours.Discord;

/// <summary>
///     The Discord join secret, "address:port"; an IPv6 address holds colons itself, so the port follows the last one.
/// </summary>
public static class DiscordJoinSecret
{
    public static bool TryParse(string secret, out string address, out int port)
    {
        address = string.Empty;
        port = 0;
        if (string.IsNullOrWhiteSpace(secret))
        {
            return false;
        }

        int lastColon = secret.LastIndexOf(':');
        if (lastColon <= 0 || lastColon == secret.Length - 1)
        {
            return false;
        }
        if (!int.TryParse(secret.Substring(lastColon + 1), out port) || port is < 1 or > ushort.MaxValue)
        {
            port = 0;
            return false;
        }

        address = secret.Substring(0, lastColon);
        return true;
    }
}
