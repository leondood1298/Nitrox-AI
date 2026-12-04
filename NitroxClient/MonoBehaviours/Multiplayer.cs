using System;
using System.Collections;
using System.Collections.Generic;
using NitroxClient.Communication;
using NitroxClient.Communication.Abstract;
using NitroxClient.Communication.MultiplayerSession;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.Bases;
using NitroxClient.GameLogic.ChatUI;
using NitroxClient.GameLogic.FMOD;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.Abstract;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel;
using NitroxClient.MonoBehaviours.Cyclops;
using NitroxClient.MonoBehaviours.Discord;
using NitroxClient.MonoBehaviours.Gui.InGame;
using NitroxClient.MonoBehaviours.Gui.MainMenu.ServerJoin;
using Nitrox.Model.Core;
using Nitrox.Model.Packets;
using Nitrox.Model.Packets.Core;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using UnityEngine;
using UnityEngine.SceneManagement;
using UWE;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace NitroxClient.MonoBehaviours
{
    public class Multiplayer : MonoBehaviour
    {
        public static Multiplayer Main;
        private ClientProcessorContext packetProcessorContext;
        private PacketProcessorsInvoker processorInvoker = null!;
        private IClient client;
        private IMultiplayerSession multiplayerSession;
        private PacketReceiver packetReceiver;
        private IPacketSender packetSender;
        private ThrottledPacketSender throttledPacketSender;
        private BasePowerConsumptionForwarder basePowerConsumptionForwarder;
        private CreatureHealthManager creatureHealthManager;
        private GameLogic.Terrain terrain;
        private Entities entities;
        private MissingEntities missingEntities;
        private readonly LoadingPacketGate loadingPacketGate = new();

        public bool InitialSyncCompleted { get; set; }

        /// <summary>
        ///     True if multiplayer is loaded and client is connected to a server.
        /// </summary>
        public static bool Active => Main && Main.multiplayerSession.Client.IsConnected;

        /// <summary>
        ///     True if multiplayer is loaded and player has successfully joined a server.
        /// </summary>
        public static bool Joined => Main && Main.multiplayerSession.CurrentState.CurrentStage == MultiplayerSessionConnectionStage.SESSION_JOINED;

        public void Awake()
        {
            client = NitroxServiceLocator.LocateService<IClient>();
            multiplayerSession = NitroxServiceLocator.LocateService<IMultiplayerSession>();
            packetReceiver = NitroxServiceLocator.LocateService<PacketReceiver>();
            packetSender = NitroxServiceLocator.LocateService<IPacketSender>();
            throttledPacketSender = NitroxServiceLocator.LocateService<ThrottledPacketSender>();
            basePowerConsumptionForwarder = NitroxServiceLocator.LocateService<BasePowerConsumptionForwarder>();
            creatureHealthManager = NitroxServiceLocator.LocateService<CreatureHealthManager>();
            terrain = NitroxServiceLocator.LocateService<GameLogic.Terrain>();
            entities = NitroxServiceLocator.LocateService<Entities>();
            missingEntities = NitroxServiceLocator.LocateService<MissingEntities>();
            packetProcessorContext = new ClientProcessorContext(packetSender);
            processorInvoker = NitroxServiceLocator.LocateService<PacketProcessorsInvoker>();

            Main = this;
            DontDestroyOnLoad(gameObject);

            Log.Info("Multiplayer client loaded…");
            Log.InGame(Language.main.Get("Nitrox_MultiplayerLoaded"));
        }

        public void Update()
        {
            client.PollEvents();

            if (multiplayerSession.CurrentState.CurrentStage != MultiplayerSessionConnectionStage.DISCONNECTED)
            {
                ProcessPackets();
                throttledPacketSender.Update();
                basePowerConsumptionForwarder.Flush(Time.realtimeSinceStartup);
                creatureHealthManager.Update();

                // Loading up shouldn't be bothered by entities spawning in the surroundings
                if (multiplayerSession.CurrentState.CurrentStage == MultiplayerSessionConnectionStage.SESSION_JOINED &&
                    InitialSyncCompleted)
                {
                    // Pending reports must reach the server before it takes away the simulation of unloaded cells
                    if (terrain.PendingRemovedCells.Count > 0)
                    {
                        throttledPacketSender.FlushPending();
                    }
                    terrain.UpdateVisibility();
                    missingEntities.CheckHeldLocks(Time.time, !entities.SpawningEntities && !BasePowerSources.IsRebuildingBases(),
                                                   id => NitroxEntity.TryGetObjectFrom(id, out _) || entities.NeedsNoMissingReport(id));
                }
            }
        }

        public static event Action OnLoadingComplete;
        public static event Action OnBeforeMultiplayerStart;
        public static event Action OnAfterMultiplayerEnd;

        public static void SubnauticaLoadingStarted()
        {
            Gui.Modals.Modal.ClearCurrent();
            OnBeforeMultiplayerStart?.Invoke();
        }

        public static void SubnauticaLoadingCompleted()
        {
            if (Active)
            {
                Main.InitialSyncCompleted = false;
                Main.StartCoroutine(LoadAsync());
            }
            else if (Main)
            {
                SetLoadingComplete();
                OnLoadingComplete?.Invoke();
            }
            // Otherwise a single-player game, which finishes loading on its own
        }

        public static IEnumerator LoadAsync()
        {
            WaitScreen.ManualWaitItem worldSettleItem = WaitScreen.Add(Language.main.Get("Nitrox_WorldSettling"));

            yield return new WaitUntil(() => LargeWorldStreamer.main != null &&
                                             LargeWorldStreamer.main.land != null &&
                                             LargeWorldStreamer.main.IsReady() &&
                                             LargeWorldStreamer.main.IsWorldSettled());

            WaitScreen.Remove(worldSettleItem);

            WaitScreen.ManualWaitItem joiningItem = WaitScreen.Add(Language.main.Get("Nitrox_JoiningSession"));
            yield return Main.StartCoroutine(Main.StartSession());
            WaitScreen.Remove(joiningItem);

            WaitScreen.ManualWaitItem waitingItem = WaitScreen.Add(Language.main.Get("Nitrox_Waiting"));
            Log.InGame(Language.main.Get("Nitrox_Waiting"));
            yield return new WaitUntil(() => Main.InitialSyncCompleted);
            WaitScreen.Remove(waitingItem);

            SetLoadingComplete();
            OnLoadingComplete?.Invoke();
        }

        // What is left over of a burst waits for the next frame, in order
        private const double PACKET_TIME_PER_FRAME_SECONDS = 0.008;

        private static readonly long packetTicksPerFrame = (long)(PACKET_TIME_PER_FRAME_SECONDS * Stopwatch.Frequency);
        private long packetTimeEnd;

        public void ProcessPackets()
        {
            packetTimeEnd = Stopwatch.GetTimestamp() + packetTicksPerFrame;
            packetReceiver.ConsumePackets(static (packet, multiplayer) =>
            {
                if (multiplayer.loadingPacketGate.Admit(packet))
                {
                    multiplayer.Execute(packet);
                }
            }, this, static multiplayer => Stopwatch.GetTimestamp() >= multiplayer.packetTimeEnd);
        }

        /// <summary>
        ///     Processes the packets that arrived while loading, in order and spread over frames, as they can be thousands.
        /// </summary>
        public IEnumerator ReplayHeldPackets()
        {
            Log.Info($"Replaying {loadingPacketGate.HeldCount} packets that arrived while loading");
            long timeEnd = Stopwatch.GetTimestamp() + packetTicksPerFrame;
            while (loadingPacketGate.TryTakeHeld(out Packet packet))
            {
                Execute(packet);
                if (Stopwatch.GetTimestamp() >= timeEnd)
                {
                    yield return null;
                    timeEnd = Stopwatch.GetTimestamp() + packetTicksPerFrame;
                }
            }
            loadingPacketGate.FinishLoading();
        }

        private void Execute(Packet packet)
        {
            try
            {
                ProcessedPacketTrail.Add(Time.frameCount, packet.GetType().Name);
                PacketProcessorsInvoker.Entry processor = processorInvoker.GetProcessor(packet.GetType());
                if (processor == null)
                {
                    throw new Exception($"Failed to find packet processor for packet {packet.GetType()}");
                }
                // The sounds of a remote player's action are theirs to send, not ours
                using (ReplayedSoundScope.Enter())
                {
                    processor.Execute(packetProcessorContext, packet).ContinueWithHandleError();
                }
            }
            catch (Exception ex)
            {
                Log.Error(ex, $"Error trying to process packet {packet}");
            }
        }

        public IEnumerator StartSession()
        {
            yield return StartCoroutine(InitializeLocalPlayerState());
            loadingPacketGate.OnJoinRequested();
            multiplayerSession.JoinSession();
            InitMonoBehaviours();
            Utils.SetContinueMode(true);
            SceneManager.sceneLoaded += SceneManager_sceneLoaded;

            RegisterConnectedDelegates();
        }

        public void InitMonoBehaviours()
        {
            // Gameplay.
            gameObject.AddComponent<UnderwaterStateTracker>();
            gameObject.AddComponent<PlayerAnimatorStateTracker>();
            gameObject.AddComponent<PrecursorTracker>();
            gameObject.AddComponent<PlayerMovementBroadcaster>();
            gameObject.AddComponent<PlayerDeathBroadcaster>();
            gameObject.AddComponent<PlayerStatsBroadcaster>();
            gameObject.AddComponent<EntityPositionBroadcaster>();
            gameObject.AddComponent<BuildingHandler>();
            gameObject.AddComponent<MovementBroadcaster>();
            gameObject.AddComponent<PlayerPingManager>();
            VirtualCyclops.Initialize();
        }

        public void StopCurrentSession()
        {
            SceneManager.sceneLoaded -= SceneManager_sceneLoaded;
            OnAfterMultiplayerEnd?.Invoke();

            UnregisterConnectedDelegates();
        }

        private static void SetLoadingComplete()
        {
            WaitScreen.main.isWaiting = false;
            WaitScreen.main.stageProgress.Clear();
            FreezeTime.End(FreezeTime.Id.WaitScreen);
            WaitScreen.main.items.Clear();

            PlayerManager remotePlayerManager = NitroxServiceLocator.LocateService<PlayerManager>();

            TopRightWatermarkText.ApplyChangesForInGame();
            DiscordClient.InitializeRPInGame(Main.multiplayerSession.AuthenticationContext.Username, remotePlayerManager.GetTotalPlayerCount(), Main.multiplayerSession.SessionPolicy.MaxConnections);
            CoroutineHost.StartCoroutine(PlayerChatManager.Instance.LoadChatKeyHint());
        }

        private IEnumerator InitializeLocalPlayerState()
        {
            ILocalNitroxPlayer localPlayer = NitroxServiceLocator.LocateService<ILocalNitroxPlayer>();
            PlayerModelManager playerModelManager = NitroxServiceLocator.LocateService<PlayerModelManager>();

            // This is used to init the lazy GameObject in order to create a real default Body Prototype for other players
            GameObject body = localPlayer.BodyPrototype;
            Log.Info($"Init body prototype {body.name}");

            yield return playerModelManager.ApplyPlayerColor(localPlayer);

            // UWE developers added noisy logging for non-whitelisted components during serialization.
            // We add NitroxEntiy in here to avoid a large amount of log spam.
            ProtobufSerializer.componentWhitelist.Add(nameof(NitroxEntity));
        }

        private void SceneManager_sceneLoaded(Scene scene, LoadSceneMode loadMode)
        {
            if (scene.name == "XMenu")
            {
                // If we just disconnected from a multiplayer session, then we need to kill the connection here.
                // Maybe a better place for this, but here works in a pinch.
                JoinServerBackend.StopMultiplayerClient();
            }
        }

        private void OnPlayerChat(string message)
        {
            multiplayerSession.Send(new ChatMessage(multiplayerSession.Reservation.SessionId, message));
        }

        private void OnPlayerCommand(string command)
        {
            multiplayerSession.Send(new ServerCommand(command));
        }

        public void RegisterConnectedDelegates()
        {
            PlayerChatManager.Instance.OnPlayerChat += OnPlayerChat;
            PlayerChatManager.Instance.OnPlayerCommand += OnPlayerCommand;
        }

        public void UnregisterConnectedDelegates()
        {
            PlayerChatManager.Instance.OnPlayerChat -= OnPlayerChat;
            PlayerChatManager.Instance.OnPlayerCommand -= OnPlayerCommand;
        }
    }
}
