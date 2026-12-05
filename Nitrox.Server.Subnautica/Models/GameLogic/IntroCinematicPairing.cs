using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.Core;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.Packets;
using Nitrox.Server.Subnautica.Models.AppEvents;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.GameLogic;

// A player whose partner leaves before the intro starts waits again, or its client would start the intro with a missing partner
internal sealed class IntroCinematicPairing(PlayerManager playerManager, EscapePodManager escapePodManager, IPacketSender packetSender, ILogger<IntroCinematicPairing> logger) : ISessionCleaner
{
    private readonly PlayerManager playerManager = playerManager;
    private readonly EscapePodManager escapePodManager = escapePodManager;
    private readonly IPacketSender packetSender = packetSender;
    private readonly ILogger<IntroCinematicPairing> logger = logger;
    private readonly Dictionary<SessionId, SessionId> partnerBySession = [];
    private readonly Lock partnersLock = new();

    // START is only given by the server
    public static bool IsTransitionAllowed(IntroCinematicMode current, IntroCinematicMode requested) => requested switch
    {
        IntroCinematicMode.WAITING => current is IntroCinematicMode.NONE or IntroCinematicMode.LOADING,
        // A mode set before the client has joined is sent once it has
        IntroCinematicMode.SINGLEPLAYER => current is IntroCinematicMode.NONE or IntroCinematicMode.LOADING or IntroCinematicMode.WAITING or IntroCinematicMode.START,
        // The server may have put the player back to waiting while its client was already starting the intro
        IntroCinematicMode.PLAYING => current is IntroCinematicMode.START or IntroCinematicMode.WAITING,
        // A client that skips the intro (creative, debug) goes there straight away
        IntroCinematicMode.COMPLETED => current is IntroCinematicMode.NONE or IntroCinematicMode.LOADING or IntroCinematicMode.PLAYING or IntroCinematicMode.SINGLEPLAYER,
        _ => false
    };

    public async Task PairWaitingPlayersAsync()
    {
        Player[] allWaitingPlayers = playerManager.ConnectedPlayers().Where(p => p.PlayerContext.IntroCinematicMode == IntroCinematicMode.WAITING).ToArray();
        if (allWaitingPlayers.Length < 2)
        {
            return;
        }

        Player playerA = allWaitingPlayers[0];
        Player playerB = allWaitingPlayers[1];

        logger.ZLogInformation($"Starting IntroCinematic for {playerA.PlayerContext.PlayerName} and {playerB.PlayerContext.PlayerName}");

        playerA.PlayerContext.IntroCinematicMode = playerB.PlayerContext.IntroCinematicMode = IntroCinematicMode.START;
        lock (partnersLock)
        {
            partnerBySession[playerA.SessionId] = playerB.SessionId;
            partnerBySession[playerB.SessionId] = playerA.SessionId;
        }

        await packetSender.SendPacketToAllAsync(new SetIntroCinematicMode(playerA.SessionId, IntroCinematicMode.START, playerB.SessionId));
        await packetSender.SendPacketToAllAsync(new SetIntroCinematicMode(playerB.SessionId, IntroCinematicMode.START, playerA.SessionId));

        await escapePodManager.SetupIntroSequenceAsync(playerA, playerB);
    }

    public Task OnEventAsync(ISessionCleaner.Args args) => ReleasePartnerAsync(args.Session.Id);

    public async Task ReleasePartnerAsync(SessionId sessionId)
    {
        SessionId partnerId;
        lock (partnersLock)
        {
            if (!partnerBySession.Remove(sessionId, out partnerId))
            {
                return;
            }
            partnerBySession.Remove(partnerId);
        }

        // A partner already playing plays on alone
        if (!playerManager.TryGetPlayerBySessionId(partnerId, out Player? partner) || partner.PlayerContext.IntroCinematicMode != IntroCinematicMode.START)
        {
            return;
        }

        logger.ZLogInformation($"The intro partner of {partner.PlayerContext.PlayerName} is gone before the intro started; waiting for another one");
        partner.PlayerContext.IntroCinematicMode = IntroCinematicMode.WAITING;
        await packetSender.SendPacketToAllAsync(new SetIntroCinematicMode(partner.SessionId, IntroCinematicMode.WAITING));
        await PairWaitingPlayersAsync();
    }
}
