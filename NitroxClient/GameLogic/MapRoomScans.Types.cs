using System;
using System.Collections.Generic;
using System.Linq;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.Packets;

namespace NitroxClient.GameLogic;

public sealed partial class MapRoomScans
{
    // An unchanged list is still resent now and then: what the server adds changes with the world.
    internal const float UNCHANGED_TYPES_REFRESH_SECONDS = 5f;

    private const float RANGE_EPSILON = 0.01f;

    public bool ObtainsTypesLocally(uGUI_MapRoomScanner scanner) => !scanner || !TryGetRoom(scanner.mapRoom, out IRoom? room) || ObtainsTypesLocally(room);

    public void TypesObtained(uGUI_MapRoomScanner scanner)
    {
        if (scanner && TryGetRoom(scanner.mapRoom, out IRoom? room))
        {
            ReportTypes(room);
        }
    }

    public void ApplyTypes(MapRoomScanTypesChanged change)
    {
        if (TryGetRoom(change.MapRoomId, out IRoom? room))
        {
            ApplyTypes(room, change);
        }
    }

    internal bool ObtainsTypesLocally(IRoom room)
    {
        RoomState state = GetState(room);
        if (!state.TypesReceived || simulationOwnership.HasAnyLockType(room.Id))
        {
            return true;
        }
        // The game asks for every resource registered anywhere, so rebuild only when the screen differs from the server's list.
        if (room.ShownTypes is { } shown && !shown.SetEquals(state.AvailableTypes))
        {
            room.ShowTypes(state.AvailableTypes);
        }
        return false;
    }

    internal void ReportTypes(IRoom room)
    {
        if (room.ShownTypes is not { } shown || !simulationOwnership.HasAnyLockType(room.Id))
        {
            return;
        }
        RoomState state = GetState(room);
        float now = secondsSinceStartup();
        float scanRange = room.ScanRange;
        if (state.PublishedTypes != null && now - state.PublishedTime < UNCHANGED_TYPES_REFRESH_SECONDS &&
            Math.Abs(state.PublishedRange - scanRange) < RANGE_EPSILON && state.PublishedTypes.SetEquals(shown))
        {
            return;
        }
        state.PublishedTypes = [.. shown];
        state.PublishedRange = scanRange;
        state.PublishedTime = now;
        packetSender.Send(new MapRoomScanTypesReport(room.Id, shown.Select(type => type.ToDto()).ToList(), room.DetectableTypes.Select(type => type.ToDto()).ToList(),
            room.ScanOrigin.ToDto(), scanRange));
    }

    internal void ApplyTypes(IRoom room, MapRoomScanTypesChanged change) => SetAvailableTypes(room, GetState(room), change.TechTypes);

    // A type new to the server's list was just found; only the simulating client's game shows that find itself.
    private void SetAvailableTypes(IRoom room, RoomState state, IEnumerable<NitroxTechType> types)
    {
        // The first list holds what the room could scan for all along.
        bool tellsOfFinds = state.TypesReceived && !simulationOwnership.HasAnyLockType(room.Id);
        HashSet<TechType> previous = [.. state.AvailableTypes];
        state.AvailableTypes.Clear();
        foreach (NitroxTechType type in types)
        {
            state.AvailableTypes.Add(type.ToUnity());
        }
        state.TypesReceived = true;
        room.ShowTypes(state.AvailableTypes);
        if (!tellsOfFinds)
        {
            return;
        }
        foreach (TechType type in state.AvailableTypes)
        {
            if (!previous.Contains(type))
            {
                room.ShowDiscovery(type);
            }
        }
    }
}
