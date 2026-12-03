using System.Collections.Generic;
using System.Reflection;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using Nitrox.Model.Subnautica.Packets;
using Story;

namespace NitroxPatcher.Patches.Dynamic;

public sealed partial class Radio_PlayRadioMessage_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Radio t) => t.PlayRadioMessage());

    /// <summary>
    ///     The message at the head of the queue when this game's player clicked the radio (set by
    ///     <see cref="Radio_OnHandClick_Patch" />).
    /// </summary>
    internal static string ClickedMessage { get; set; }

    public static bool Prefix()
    {
        // StoryGoalManager.ExecutePendingRadioMessage plays the head of the queue, or nothing if the queue is empty
        List<string> pendingMessages = StoryGoalManager.main.pendingRadioMessages;
        string clickedMessage = ClickedMessage;
        ClickedMessage = null;
        if (!PendingRadioMessages.TryReadyClickedMessage(pendingMessages, clickedMessage))
        {
            Log.Debug($"Radio message {clickedMessage} was played by another player's click before this one's");
            return false;
        }
        // The server forwards it only if it is still queued there: of two clicks for the same message, one plays it
        Resolve<IPacketSender>().Send(new RadioPlayPendingMessage(pendingMessages[0]));
        return true;
    }
}
