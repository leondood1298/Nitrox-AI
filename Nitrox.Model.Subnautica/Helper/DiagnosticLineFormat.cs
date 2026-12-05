using System;
using System.Globalization;
using System.Text;
using System.Threading;
using Nitrox.Model.Core;
using Nitrox.Model.DataStructures;

namespace Nitrox.Model.Subnautica.Helper;

/// <summary>
///     Scanner Room and base power diagnostic lines, all starting with <c>[TAG] n= ep= side= sid= ev= out=</c> so one grep works on every log.
/// </summary>
public static class DiagnosticLineFormat
{
    public const string SCANNER_ROOM_TAG = "[SRD1]";
    public const string BASE_POWER_TAG = "[BPD1]";
    public const char SERVER_SIDE = 'S';
    public const char CLIENT_SIDE = 'C';

    public const string NOT_APPLICABLE = "-";

    public const int DEFAULT_TOKEN_LENGTH = 48;

    // A GUID in its default format: groups of 8, 4, 4, 4 and 12 hex digits
    private const int ID_FIRST_GROUP_LENGTH = 8;
    private const int ID_SECOND_DASH_INDEX = 13;
    private const int ID_THIRD_DASH_INDEX = 18;
    private const int ID_FOURTH_GROUP_INDEX = 19;
    private const int ID_FOURTH_GROUP_LENGTH = 4;

    // Seeded randomly so that epochs of the server and the clients do not collide
    private static int nextEpoch = BitConverter.ToInt32(Guid.NewGuid().ToByteArray(), 0);

    // Sequence numbers restart with every epoch, so a line is unique by both together
    public static string NewEpoch() => unchecked((uint)Interlocked.Increment(ref nextEpoch)).ToString("x8", CultureInfo.InvariantCulture);

    // Null sequence for marker lines, which must not leave gaps in the numbering
    public static string Header(string tag, long? sequence, string epoch, char side, SessionId? sessionId, string eventName, string outcome) =>
        $"{tag} n={Number(sequence)} ep={epoch} side={side} sid={Session(sessionId)} ev={Token(eventName)} out={Token(outcome)}";

    public static string Session(SessionId? sessionId) =>
        sessionId is { } value ? ((ushort)value).ToString(CultureInfo.InvariantCulture) : NOT_APPLICABLE;

    public static string Number(long? value) => value?.ToString(CultureInfo.InvariantCulture) ?? NOT_APPLICABLE;

    public static string Number(int? value) => value?.ToString(CultureInfo.InvariantCulture) ?? NOT_APPLICABLE;

    // Logs are stamped in local time; UTC lets the server and client logs be lined up
    public static string UtcStamp(DateTimeOffset time) => time.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);

    // One lower-case word, so a value can never break a line or add a fake field
    public static string Token(string? value, int maxLength = DEFAULT_TOKEN_LENGTH)
    {
        if (string.IsNullOrWhiteSpace(value) || maxLength <= 0)
        {
            return NOT_APPLICABLE;
        }

        StringBuilder token = new(Math.Min(value.Length, maxLength));
        foreach (char character in value)
        {
            char normalized = char.ToLowerInvariant(character);
            if (normalized is >= 'a' and <= 'z' or >= '0' and <= '9' or '-' or '_' or '.')
            {
                token.Append(normalized);
            }
            else if (token.Length > 0 && token[token.Length - 1] != '_')
            {
                token.Append('_');
            }

            if (token.Length == maxLength)
            {
                break;
            }
        }
        string result = token.ToString().Trim('_');
        return result.Length > 0 ? result : NOT_APPLICABLE;
    }

    // The fourth group tells apart ids made from one another, which share their first group
    public static string ShortId(NitroxId? id, bool includeFourthGroup)
    {
        string value = id?.ToString() ?? NOT_APPLICABLE;
        if (includeFourthGroup && value.Length >= ID_FOURTH_GROUP_INDEX + ID_FOURTH_GROUP_LENGTH && value[ID_FIRST_GROUP_LENGTH] == '-' &&
            value[ID_SECOND_DASH_INDEX] == '-' && value[ID_THIRD_DASH_INDEX] == '-')
        {
            return $"{value.Substring(0, ID_FIRST_GROUP_LENGTH)}.{value.Substring(ID_FOURTH_GROUP_INDEX, ID_FOURTH_GROUP_LENGTH)}";
        }
        return value.Length > ID_FIRST_GROUP_LENGTH ? value.Substring(0, ID_FIRST_GROUP_LENGTH) : value;
    }
}
