using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using Nitrox.Server.Subnautica.Models.Communication;
using Nitrox.Server.Subnautica.Models.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.Packets.Core;
using Nitrox.Server.Subnautica.Services;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

internal class PlayerSyncFinishedProcessor(SessionManager sessionManager, JoiningManager joiningManager, HibernateService hibernateService, BedOccupancy bedOccupancy, PlayerAnimationStates animationStates,
    ScannerRoomManager scannerRoomManager, PlayerHandAndSeatStates handAndSeatStates, SoundLoops soundLoops, EntitySimulation entitySimulation)
    : IAuthPacketProcessor<PlayerSyncFinished>
{
    private readonly SessionManager sessionManager = sessionManager;
    private readonly JoiningManager joiningManager = joiningManager;
    private readonly HibernateService hibernateService = hibernateService;
    private readonly BedOccupancy bedOccupancy = bedOccupancy;
    private readonly PlayerAnimationStates animationStates = animationStates;
    private readonly ScannerRoomManager scannerRoomManager = scannerRoomManager;
    private readonly PlayerHandAndSeatStates handAndSeatStates = handAndSeatStates;
    private readonly SoundLoops soundLoops = soundLoops;
    private readonly EntitySimulation entitySimulation = entitySimulation;

    public async Task Process(AuthProcessorContext context, PlayerSyncFinished packet)
    {
        if (sessionManager.GetSessionCount() > 0)
        {
            await hibernateService.WakeAsync();
        }

        if (context.Sender.HasFinishedInitialSync)
        {
            // A repeat would announce the player again
            return;
        }
        context.Sender.HasFinishedInitialSync = true;
        await joiningManager.SyncFinishedAsync(context.Sender);

        // The cells this player reported while loading did not count yet
        List<SimulatedEntity> handOvers = [];
        entitySimulation.HandOverBySurroundings(context.Sender, EntitySimulation.HandOverTrigger.SYNC_FINISHED, handOvers);
        await entitySimulation.BroadcastSimulationChanges(handOvers);

        // The world and the other players exist on the joining client now, so it can show what they are doing
        foreach (BedEnterAnimation lyingDown in bedOccupancy.GetAnnouncementsFor(context.Sender.SessionId))
        {
            await context.ReplyAsync(lyingDown);
        }
        foreach (AnimationChangeEvent switchedOn in animationStates.GetAnnouncementsFor(context.Sender.SessionId))
        {
            await context.ReplyAsync(switchedOn);
        }
        foreach (Packet holdingOrSeated in handAndSeatStates.GetAnnouncementsFor(context.Sender.SessionId))
        {
            await context.ReplyAsync(holdingOrSeated);
        }
        await scannerRoomManager.SendControlGrantsAsync(context.Sender.SessionId);
        FMODActiveLoops activeLoops = soundLoops.GetActiveLoops();
        if (activeLoops.Loops.Count > 0)
        {
            await context.ReplyAsync(activeLoops);
        }
    }
}
