namespace NitroxClient.MonoBehaviours.Gui.MainMenu.ServersList;

public static class ServerAddressText
{
    public const string HIDDEN = "***.***.***.***:*****";

    public static string Format(string address, int port, bool hide)
    {
        return hide ? HIDDEN : $"{address}:{port}";
    }
}
