using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using NSubstitute;

namespace Nitrox.Test.Client.GameLogic;

/// <summary>
///     Only the player simulating a water filtration machine runs its timers and makes its items; that player sends
///     the timers when they start, stop or start over, and otherwise every few seconds while they run.
/// </summary>
[TestClass]
public sealed class FiltrationMachinesTest
{
    private const float IDLE = FiltrationMachineMetadata.IDLE;

    private readonly FiltrationMachines machines;

    public FiltrationMachinesTest()
    {
        IPacketSender packetSender = Substitute.For<IPacketSender>();
        machines = new FiltrationMachines(packetSender, new SimulationOwnership(Substitute.For<IMultiplayerSession>(), packetSender), null!);
    }

    [TestMethod]
    [DataRow(true, true, false, true, true)]
    [DataRow(true, false, false, true, false)]
    [DataRow(false, false, false, false, true)]
    // The stored items arrive after the machine; filtering then would fill it up on top of them.
    [DataRow(true, true, false, false, false)]
    [DataRow(true, true, true, true, false)]
    public void OnlyTheSimulatingPlayerFiltersOnceTheItemsAreThere(bool hasId, bool simulatedLocally, bool rebuildingBases, bool finishedLoading, bool expected)
    {
        Assert.AreEqual(expected, FiltrationMachines.FiltersHere(hasId, simulatedLocally, rebuildingBases, finishedLoading));
    }

    /// <summary>
    ///     The timers sent last at time 0 (null: none yet), then time, water and salt timer now, the timers at the update before, and whether they are sent.
    /// </summary>
    public static IEnumerable<object?[]> TimerStates =>
    [
        [null, 0f, 600f, IDLE, null, true],
        // A full or unpowered machine does not count down
        [Sent(600f, IDLE), 120f, 600f, IDLE, null, false],
        // Running timers every few seconds
        [Sent(600f, 300f), 1f, 599f, 299f, null, false],
        [Sent(600f, 300f), 4f, 596f, 296f, null, false],
        [Sent(600f, 300f), 5f, 595f, 295f, null, true],
        // Stopped as the machine is full, started as someone took the salt out, started over as a bottle was made
        [Sent(1f, 300f), 1f, IDLE, 299f, null, true],
        [Sent(600f, IDLE), 1f, 599f, FiltrationMachineMetadata.SALT_SECONDS, null, true],
        [Sent(1f, 300f), 1f, FiltrationMachineMetadata.WATER_SECONDS, 299f, null, true],
        // Out of power since the last report: the others, who count along, hear once where the timers stopped
        [Sent(600f, 300f), 3f, 598f, 298f, new FiltrationMachines.Timers(598f, 298f), true],
        [Sent(598f, 298f), 60f, 598f, 298f, new FiltrationMachines.Timers(598f, 298f), false]
    ];

    private static FiltrationMachines.Broadcast Sent(float timeRemainingWater, float timeRemainingSalt) => new(0f, timeRemainingWater, timeRemainingSalt);

    [TestMethod]
    [DynamicData(nameof(TimerStates))]
    public void TimersAreSentWhenTheOthersCannotCountThemDown(FiltrationMachines.Broadcast? last, float now, float timeRemainingWater, float timeRemainingSalt,
                                                              FiltrationMachines.Timers? previousUpdate, bool expected)
    {
        Assert.AreEqual(expected, FiltrationMachines.ShouldBroadcast(last, now, timeRemainingWater, timeRemainingSalt, previousUpdate));
    }

    [TestMethod]
    public void HolderSendsWhereTheTimersStoppedAndThenNothing()
    {
        NitroxId machineId = new();

        Assert.IsTrue(machines.TryCreateUpdate(machineId, new FiltrationMachineMetadata(600f, IDLE), 0f, out _));
        Assert.IsFalse(machines.TryCreateUpdate(machineId, new FiltrationMachineMetadata(599f, IDLE), 1f, out _));
        Assert.IsFalse(machines.TryCreateUpdate(machineId, new FiltrationMachineMetadata(598f, IDLE), 2f, out _));
        Assert.IsTrue(machines.TryCreateUpdate(machineId, new FiltrationMachineMetadata(598f, IDLE), 3f, out EntityMetadataUpdate stopped), "Power ran out.");
        Assert.AreEqual(598f, ((FiltrationMachineMetadata)stopped.NewValue).TimeRemainingWater);
        Assert.IsFalse(machines.TryCreateUpdate(machineId, new FiltrationMachineMetadata(598f, IDLE), 30f, out _));
    }

    [TestMethod]
    [DataRow(600f, 1f, 599f)]
    // At zero the game makes the item; that is for the simulating player, or for this client once it takes over
    [DataRow(0.5f, 1f, FiltrationMachines.FOLLOW_FLOOR)]
    [DataRow(FiltrationMachines.FOLLOW_FLOOR, 1f, FiltrationMachines.FOLLOW_FLOOR)]
    [DataRow(IDLE, 1f, IDLE)]
    [DataRow(600f, 0f, 600f)]
    public void FollowingGameCountsATimerDownButNeverFinishesIt(float timeRemaining, float step, float expected)
    {
        Assert.AreEqual(expected, FiltrationMachines.FollowTimer(timeRemaining, step));
    }

    [TestMethod]
    public void FollowingGameStopsCountingWhenReportsStayAway()
    {
        // A running machine is reported every five or six updates; one that is not has stopped somewhere this client
        // cannot see, and counting on would give progress the machine never made
        NitroxId machineId = new();
        for (int update = 0; update < FiltrationMachines.FOLLOW_UPDATES_WITHOUT_REPORT; update++)
        {
            Assert.IsTrue(machines.TryCountFollowedUpdate(machineId), $"Update {update}");
        }
        Assert.IsFalse(machines.TryCountFollowedUpdate(machineId));

        machines.ReportReceived(machineId);

        Assert.IsTrue(machines.TryCountFollowedUpdate(machineId));
    }

    [TestMethod]
    public void UpdateCarriesTheTimersAndIsRememberedAsSent()
    {
        NitroxId machineId = new();
        FiltrationMachineMetadata state = new(600f, IDLE);

        Assert.IsTrue(machines.TryCreateUpdate(machineId, state, 0f, out EntityMetadataUpdate update));
        Assert.AreEqual(machineId, update.Id);
        Assert.AreSame(state, update.NewValue);

        Assert.IsFalse(machines.TryCreateUpdate(machineId, new FiltrationMachineMetadata(599f, IDLE), 1f, out _), "Progress waits for the next interval.");
        Assert.IsTrue(machines.TryCreateUpdate(new NitroxId(), new FiltrationMachineMetadata(599f, IDLE), 1f, out _), "Each machine is counted on its own.");
    }
}
