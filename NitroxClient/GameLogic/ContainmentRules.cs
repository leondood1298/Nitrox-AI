namespace NitroxClient.GameLogic;

// Only the client simulating an Alien Containment hatches, breeds or grows its creatures
public static class ContainmentRules
{
    public static bool DecidesHere(bool containmentHasId, bool simulatesContainment)
    {
        return !containmentHasId || simulatesContainment;
    }
}
