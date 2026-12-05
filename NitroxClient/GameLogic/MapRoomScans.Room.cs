using System.Collections.Generic;
using Nitrox.Model.DataStructures;
using UnityEngine;

namespace NitroxClient.GameLogic;

public sealed partial class MapRoomScans
{
    private static void ShowResults(MapRoomFunctionality mapRoom)
    {
        ShowHologramBlips(mapRoom);
        // The game collects the HUD's resources only every ten seconds.
        uGUI_ResourceTracker resourceTracker = Object.FindObjectOfType<uGUI_ResourceTracker>();
        if (resourceTracker)
        {
            resourceTracker.gatherNextTick = true;
        }
    }

    private static void ShowHologramBlips(MapRoomFunctionality mapRoom)
    {
        if (!mapRoom.mapBlipRoot)
        {
            return;
        }

        int visibleCount = Mathf.Min(mapRoom.numNodesScanned, mapRoom.resourceNodes.Count);
        Vector3 origin = mapRoom.mapBlipRoot.transform.position;
        for (int i = 0; i < visibleCount; i++)
        {
            Vector3 localPosition = (mapRoom.resourceNodes[i].position - origin) * mapRoom.mapScale;
            if (i >= mapRoom.mapBlips.Count)
            {
                GameObject blip = Object.Instantiate(mapRoom.blipPrefab);
                blip.transform.SetParent(mapRoom.mapBlipRoot.transform, false);
                mapRoom.mapBlips.Add(blip);
            }
            mapRoom.mapBlips[i].transform.localPosition = localPosition;
            mapRoom.mapBlips[i].SetActive(true);
        }
        for (int i = visibleCount; i < mapRoom.mapBlips.Count; i++)
        {
            mapRoom.mapBlips[i].SetActive(false);
        }
    }

    private static void RemoveHudNode(string resourceId, TechType techType, Vector3 position)
    {
        uGUI_ResourceTracker resourceTracker = Object.FindObjectOfType<uGUI_ResourceTracker>();
        if (!resourceTracker)
        {
            return;
        }
        RemoveFromSet(resourceTracker.nodes, resourceId, techType, position);
        resourceTracker.gatherNextTick = true;
        resourceTracker.UpdateBlips();
    }

    internal interface IRoom
    {
        NitroxId Id { get; }

        TechType Target { get; }

        // The game reveals Nodes one by one, in order.
        int NodesScanned { get; set; }

        List<ResourceTrackerDatabase.ResourceInfo> Nodes { get; }

        Vector3 ScanOrigin { get; }
        float ScanRange { get; }

        // The game switches the room's screen off in the frame this turns false.
        bool Powered { get; }

        // Null if the room has no screen.
        HashSet<TechType>? ShownTypes { get; }

        IEnumerable<TechType> DetectableTypes { get; }

        void StartScanning(TechType target);

        void ObtainNodes();

        void ObtainTypes();

        void ShowResults();

        void ShowTarget();

        void ShowTypes(IEnumerable<TechType> types);

        // A popup, as the game shows it only while the player looks through one of the room's cameras.
        void ShowDiscovery(TechType type);
    }

    private sealed class GameRoom(MapRoomFunctionality mapRoom, NitroxId id) : IRoom
    {
        private uGUI_MapRoomScanner? scanner;

        public MapRoomFunctionality MapRoom => mapRoom;
        public NitroxId Id => id;
        public TechType Target => mapRoom.typeToScan;

        public int NodesScanned
        {
            get => mapRoom.numNodesScanned;
            set => mapRoom.numNodesScanned = value;
        }

        public List<ResourceTrackerDatabase.ResourceInfo> Nodes => mapRoom.resourceNodes;
        public Vector3 ScanOrigin => mapRoom.wireFrameWorld.position;
        public float ScanRange => mapRoom.GetScanRange();
        public bool Powered => mapRoom.powered;
        public HashSet<TechType>? ShownTypes => Scanner ? Scanner.availableTechTypes : null;
        public IEnumerable<TechType> DetectableTypes => ResourceTrackerDatabase.GetDetectableTechTypes();

        private uGUI_MapRoomScanner Scanner
        {
            get
            {
                if (!scanner)
                {
                    scanner = mapRoom.GetComponentInChildren<uGUI_MapRoomScanner>(true);
                }
                return scanner;
            }
        }

        public void StartScanning(TechType target) => mapRoom.StartScanning(target);

        public void ObtainNodes() => mapRoom.ObtainResourceNodes(mapRoom.typeToScan);

        public void ObtainTypes()
        {
            if (Scanner)
            {
                Scanner.UpdateAvailableTechTypes();
            }
        }

        public void ShowResults() => MapRoomScans.ShowResults(mapRoom);

        public void ShowTarget()
        {
            if (Scanner)
            {
                Scanner.UpdateGUIState();
            }
        }

        public void ShowTypes(IEnumerable<TechType> types)
        {
            if (!Scanner)
            {
                return;
            }
            Scanner.availableTechTypes.Clear();
            Scanner.availableTechTypes.UnionWith(types);
            Scanner.currentPage = Mathf.Clamp(Scanner.currentPage, 0, Mathf.Max(0, Scanner.numPages - 1));
            Scanner.RebuildResourceList();
        }

        public void ShowDiscovery(TechType type)
        {
            // The end of uGUI_MapRoomScanner.OnResourceDiscovered, which this client's game does not get to.
            if (Scanner && Scanner.mapRoomScreen && Scanner.mapRoomScreen.GetCurrentCamera())
            {
                uGUI_PopupNotification.main.OnResourceDiscovered(type);
            }
        }
    }
}
