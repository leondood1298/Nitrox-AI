namespace NitroxClient.GameLogic;

public static class RemoteBodyRules
{
    // A remote body gone while its player is still here was destroyed by something else (a Bleeder on a killed player).
    public static bool ShouldRebuild(bool madeBefore, bool playerRemoved) => madeBefore && !playerRemoved;
}
