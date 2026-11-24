namespace NitroxClient.GameLogic.ChatUI;

public static class ChatLogRules
{
    public const int LINE_CHAR_LIMIT = 255;

    // So one entry does not grow past what the UI can draw
    public const int MAX_LINES_PER_ENTRY = 20;

    public static string Sanitize(string message)
    {
        message = (message ?? string.Empty).Trim().TrimEnd('\n').Trim();
        return message.Length <= LINE_CHAR_LIMIT ? message : message.Substring(0, LINE_CHAR_LIMIT);
    }

    // The server and a player are never the same sender, whatever name the player chose
    public static bool JoinsEntry(ChatLogEntry last, string playerName, bool isServer)
    {
        return last != null &&
               last.IsServer == isServer &&
               last.PlayerName == playerName &&
               last.LineCount < MAX_LINES_PER_ENTRY;
    }
}
