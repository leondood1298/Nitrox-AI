using System;

namespace NitroxClient.GameLogic.InitialSync.Abstract;

public sealed class InitialSyncStepException(string processorName, int stepIndex, Exception inner)
    : Exception($"{processorName} failed at step {stepIndex + 1}: {inner.Message}", inner)
{
    // For the player's message
    public string Step { get; } = $"{processorName} {stepIndex + 1}";
}
