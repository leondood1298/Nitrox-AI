using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic;
using NSubstitute;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class BasePowerSourcesTest
{
    private const float NUCLEAR_CAPACITY = 2500f;
    private const float SOLAR_CAPACITY = 75f;
    private const float BIOREACTOR_CAPACITY = 500f;

    /// <summary>
    ///     Any capacity of 50 or less: its one percent is below <see cref="BasePowerSources.MAX_UNSENT_CHANGE" />.
    /// </summary>
    private const float ESCAPE_POD_CELL_CAPACITY = 25f;

    private readonly BasePowerSources sources;

    public BasePowerSourcesTest()
    {
        IPacketSender packetSender = Substitute.For<IPacketSender>();
        sources = new BasePowerSources(packetSender, new SimulationOwnership(Substitute.For<IMultiplayerSession>(), packetSender));
    }

    [TestMethod]
    [DataRow(true, true, false, true)]
    [DataRow(true, false, false, false)]
    // During a resync a nuclear reactor exists before its rods do. Run in that state it would wipe its fuel progress and
    // take the same amount off its stored power.
    [DataRow(true, true, true, false)]
    [DataRow(false, false, true, true)]
    public void OnlyTheHolderOfItsLockSimulatesASourceOfABaseThatStands(bool hasId, bool simulatedLocally, bool rebuildingBases, bool expected)
    {
        Assert.AreEqual(expected, BasePowerSources.CanSimulate(hasId, simulatedLocally, rebuildingBases));
    }

    /// <summary>
    ///     The state sent last at time 100 (null: none yet), then time, power, capacity and used up fuel now, and whether that is sent.
    /// </summary>
    public static IEnumerable<object?[]> States =>
    [
        [null, 5f, 0f, NUCLEAR_CAPACITY, 0f, true],
        // Nothing twice within a second, except a used up rod: a new simulating player without it would use up the next one too
        [Sent(1000f, 0f), 100.9f, 0f, NUCLEAR_CAPACITY, 0f, false],
        [Sent(1000f, 19990f), 100.2f, 1000f, NUCLEAR_CAPACITY, 5f, true],
        // A producing reactor every second: one percent of its capacity is six seconds of production, lost at a hand-over
        [Sent(1000f, 500f), 100.9f, 1003.8f, NUCLEAR_CAPACITY, 503.8f, false],
        [Sent(1000f, 500f), 101f, 1004.2f, NUCLEAR_CAPACITY, 504.2f, true],
        [Sent(200f, 100f), 101f, 200.83f, BIOREACTOR_CAPACITY, 100.83f, true],
        // A full source that is drawn from and fills up again is not sent at every refill, only with the heartbeat
        [Sent(499.9f, 100f), 105f, 499.6f, BIOREACTOR_CAPACITY, 100.3f, false],
        [Sent(75f, 0f), 101.5f, 74.74f, SOLAR_CAPACITY, 0f, false],
        [Sent(74.74f, 0f), 101.5f, 75f, SOLAR_CAPACITY, 0f, false],
        [Sent(75f, 0f), 101.5f, 74f, SOLAR_CAPACITY, 0f, true],
        [Sent(75f, 0f), 131f, 74.74f, SOLAR_CAPACITY, 0f, true],
        [Sent(10f, 0f), 101f, 10.3f, ESCAPE_POD_CELL_CAPACITY, 0f, true],
        [Sent(40f, 0f), 101f, 35f, SOLAR_CAPACITY, 0f, true],
        // The heartbeat also goes out unchanged: it repairs a copy that drifted
        [Sent(1000f, 0f), 129f, 1000.3f, NUCLEAR_CAPACITY, 0f, false],
        [Sent(1000f, 0f), 130f, 1000.3f, NUCLEAR_CAPACITY, 0f, true],
        [Sent(1000f, 0f), 130f, 1000f, NUCLEAR_CAPACITY, 0f, true],
        // Running empty, filling up and back are never held back, however small the step
        [Sent(0.4f, 0f), 101f, 0f, NUCLEAR_CAPACITY, 0f, true],
        [Sent(0f, 0f), 101f, 0.4f, NUCLEAR_CAPACITY, 0f, true],
        [Sent(2499.5f, 0f), 101f, 2500f, NUCLEAR_CAPACITY, 0f, true],
        [Sent(2500f, 0f), 101f, 2499.5f, NUCLEAR_CAPACITY, 0f, true],
        // The fuel alone, of a reactor drawn from as fast as it generates
        [Sent(1000f, 500f), 100.5f, 1000f, NUCLEAR_CAPACITY, 502f, false],
        [Sent(1000f, 500f), 101f, 1000f, NUCLEAR_CAPACITY, 504.2f, true]
    ];

    private static BasePowerSources.Broadcast Sent(float power, float fuelConsumed) => new(100f, power, fuelConsumed);

    [TestMethod]
    [DynamicData(nameof(States))]
    public void AStateIsSentWhenItIsWorthAPacket(BasePowerSources.Broadcast? last, float now, float power, float maxPower, float fuelConsumed, bool expected)
    {
        Assert.AreEqual(expected, BasePowerSources.ShouldBroadcast(last, now, power, maxPower, fuelConsumed));
    }

    [TestMethod]
    public void StateIsSentAsEntityMetadataOfTheSource()
    {
        NitroxId reactor = new();
        PowerSourceMetadata state = new(900f, 4200f, BasePowerSourceType.NUCLEAR);

        Assert.IsTrue(sources.TryCreateUpdate(reactor, state, NUCLEAR_CAPACITY, now: 100f, out EntityMetadataUpdate update));

        Assert.AreEqual(reactor, update.Id);
        Assert.AreSame(state, update.NewValue);
    }

    [TestMethod]
    public void WhatWasSentIsRememberedPerSource()
    {
        NitroxId panel = new();
        NitroxId reactor = new();
        Assert.IsTrue(sources.TryCreateUpdate(panel, new PowerSourceMetadata(40f, 0f, BasePowerSourceType.SOLAR), SOLAR_CAPACITY, now: 100f, out _));

        Assert.IsFalse(sources.TryCreateUpdate(panel, new PowerSourceMetadata(40.2f, 0f, BasePowerSourceType.SOLAR), SOLAR_CAPACITY, now: 105f, out _),
            "Less than the step since what was sent.");
        Assert.IsTrue(sources.TryCreateUpdate(panel, new PowerSourceMetadata(41f, 0f, BasePowerSourceType.SOLAR), SOLAR_CAPACITY, now: 106f, out _));
        Assert.IsFalse(sources.TryCreateUpdate(panel, new PowerSourceMetadata(41.3f, 0f, BasePowerSourceType.SOLAR), SOLAR_CAPACITY, now: 107f, out _),
            "Measured against the state that was sent last, not the one that was held back.");
        Assert.IsTrue(sources.TryCreateUpdate(reactor, new PowerSourceMetadata(900f, 0f, BasePowerSourceType.NUCLEAR), NUCLEAR_CAPACITY, now: 107f, out _),
            "Each source has its own.");
    }

    [TestMethod]
    public void SourceOfAnUnknownKindIsNotSent()
    {
        // The server could not check its level against a capacity.
        Assert.IsFalse(sources.TryCreateUpdate(new NitroxId(), new PowerSourceMetadata(40f, 0f, BasePowerSourceType.UNKNOWN), 10000f, now: 100f, out _));
    }

    [TestMethod]
    public void DrawFromAnotherPlayerIsAppliedToASourceThisClientSimulates()
    {
        Assert.AreEqual(ForwardedDraw.APPLY, sources.DecideForwardedDraw(new NitroxId(), simulatedLocally: true, sourceObjectExists: true, finishedLoading: true));
    }

    [TestMethod]
    public void DrawForASourceSomeoneElseSimulatesByNowIsIgnored()
    {
        Assert.AreEqual(ForwardedDraw.IGNORE, sources.DecideForwardedDraw(new NitroxId(), simulatedLocally: false, sourceObjectExists: true, finishedLoading: true));
        Assert.AreEqual(ForwardedDraw.IGNORE, sources.DecideForwardedDraw(new NitroxId(), simulatedLocally: false, sourceObjectExists: false, finishedLoading: true));
    }

    [TestMethod]
    public void SourceMissingOnThisClientIsHandedBackOnce()
    {
        // Otherwise it stays frozen for everyone. If it comes back, nobody else could simulate it either.
        NitroxId source = new();

        Assert.AreEqual(ForwardedDraw.HAND_BACK, sources.DecideForwardedDraw(source, simulatedLocally: true, sourceObjectExists: false, finishedLoading: true));
        Assert.AreEqual(ForwardedDraw.IGNORE, sources.DecideForwardedDraw(source, simulatedLocally: true, sourceObjectExists: false, finishedLoading: true));
        Assert.AreEqual(ForwardedDraw.HAND_BACK, sources.DecideForwardedDraw(new NitroxId(), simulatedLocally: true, sourceObjectExists: false, finishedLoading: true),
            "Each source is judged on its own.");
    }

    [TestMethod]
    public void SourceNotSpawnedYetWhileLoadingIsKept()
    {
        NitroxId source = new();

        Assert.AreEqual(ForwardedDraw.IGNORE, sources.DecideForwardedDraw(source, simulatedLocally: true, sourceObjectExists: false, finishedLoading: false));
        Assert.AreEqual(ForwardedDraw.HAND_BACK, sources.DecideForwardedDraw(source, simulatedLocally: true, sourceObjectExists: false, finishedLoading: true),
            "Still missing once loading is over: it will not come.");
    }

    [TestMethod]
    public void DestroyedSourceIsForgotten()
    {
        // What was remembered for it must not hold back the first state of a later entity, or stop that entity from
        // being handed back.
        NitroxId source = new();
        Assert.IsTrue(sources.TryCreateUpdate(source, new PowerSourceMetadata(40f, 0f, BasePowerSourceType.SOLAR), SOLAR_CAPACITY, now: 100f, out _));
        Assert.AreEqual(ForwardedDraw.HAND_BACK, sources.DecideForwardedDraw(source, simulatedLocally: true, sourceObjectExists: false, finishedLoading: true));

        sources.Forget(source);

        Assert.IsTrue(sources.TryCreateUpdate(source, new PowerSourceMetadata(40f, 0f, BasePowerSourceType.SOLAR), SOLAR_CAPACITY, now: 100.5f, out _));
        Assert.AreEqual(ForwardedDraw.HAND_BACK, sources.DecideForwardedDraw(source, simulatedLocally: true, sourceObjectExists: false, finishedLoading: true));
    }
}
