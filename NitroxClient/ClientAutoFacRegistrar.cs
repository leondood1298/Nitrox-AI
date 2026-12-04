using System.Reflection;
using Autofac;
using Autofac.Core;
using NitroxClient.Communication;
using NitroxClient.Communication.Abstract;
using NitroxClient.Communication.MultiplayerSession;
using NitroxClient.Communication.NetworkingLayer.LiteNetLib;
using NitroxClient.Debuggers;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.FMOD;
using NitroxClient.GameLogic.HUD;
using NitroxClient.GameLogic.InitialSync.Abstract;
using NitroxClient.GameLogic.PlayerLogic;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.Abstract;
using NitroxClient.GameLogic.PlayerLogic.PlayerPreferences;
using NitroxClient.GameLogic.Settings;
using NitroxClient.GameLogic.Spawning.Metadata;
using NitroxClient.GameLogic.Spawning.Metadata.Extractor.Abstract;
using NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;
using Nitrox.Model;
using Nitrox.Model.Core;
using Nitrox.Model.GameLogic.FMOD;
using Nitrox.Model.Networking;
using Nitrox.Model.Packets.Core;
using NitroxClient.Communication.Packets.Processors.Core;

namespace NitroxClient
{
    public class ClientAutoFacRegistrar : IAutoFacRegistrar
    {
        private static readonly Assembly currentAssembly = Assembly.GetExecutingAssembly();
        private readonly IModule[] modules;

        public ClientAutoFacRegistrar(params IModule[] modules)
        {
            this.modules = modules;
        }

        public void RegisterDependencies(ContainerBuilder containerBuilder)
        {
            foreach (IModule module in modules)
            {
                containerBuilder.RegisterModule(module);
            }

            RegisterCoreDependencies(containerBuilder);
            RegisterMetadataDependencies(containerBuilder);
            RegisterPacketProcessors(containerBuilder);
            RegisterColorSwapManagers(containerBuilder);
            RegisterInitialSyncProcessors(containerBuilder);
        }

        private void RegisterCoreDependencies(ContainerBuilder containerBuilder)
        {
#if DEBUG
            containerBuilder.RegisterAssemblyTypes(currentAssembly)
                            .AssignableTo<AbstractDebugger>()
                            .As<AbstractDebugger>()
                            .AsImplementedInterfaces()
                            .AsSelf()
                            .SingleInstance();
#endif
            containerBuilder.Register(c => new NitroxProtobufSerializer($"{nameof(Nitrox)}.{nameof(Nitrox.Model)}.dll"));

            containerBuilder.RegisterType<UnityPreferenceStateProvider>()
                            .As<IPreferenceStateProvider>()
                            .SingleInstance();

            containerBuilder.RegisterType<PlayerPreferenceManager>().SingleInstance();

            containerBuilder.RegisterType<MultiplayerSessionManager>()
                            .As<IMultiplayerSession>()
                            .As<IPacketSender>()
                            .InstancePerLifetimeScope();

            containerBuilder.RegisterType<LiteNetLibClient>()
                            .As<IClient>()
                            .InstancePerLifetimeScope();

            containerBuilder.RegisterType<LocalPlayer>()
                            .AsSelf() //Would like to deprecate this registration at some point and just work through an abstraction.
                            .As<ILocalNitroxPlayer>()
                            .InstancePerLifetimeScope();

            containerBuilder.RegisterType<PlayerManager>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<PlayerModelManager>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<PlayerVitalsManager>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<PacketReceiver>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<Vehicles>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<AI>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<SimulationOwnership>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<MissingEntities>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<BasePowerSources>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<VehicleSurroundingsReports>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<BasePowerConsumptionForwarder>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<BaseFloodBroadcaster>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<SignLabels>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<PictureFrames>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<GameLogic.Bases.RoomOccupancy>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<BasePowerClientDiagnostics>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<BasePowerRelayAudioSuppressor>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<FiltrationMachines>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<BaseHullDamages>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<LiveMixinManager>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<CreatureHealthManager>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<CopyImpacts>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<CreatureInfections>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<EnzymeBalls>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<SeaEmperorBabies>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<CreatureAttacksOnPlayers>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<CreatureAttackEffects>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<CreatureLeashes>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<PrisonPredators>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<SharedCreatureSpawns>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<CreatureEffects>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<Bleeders>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<CuteFishes>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<StalkerShinyGrabs>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<SandSharkBurrows>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<StalkerFriendships>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<CreatureBites>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<Entities>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<MedicalCabinets>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<PdaNotifications>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<EscapePodRepairState>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<Items>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<ItemSources>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<ItemClaims>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<Planters>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<Fabricators>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<BatteryCharges>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<OxygenTanks>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<Trashcans>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<PingPreferences>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<Beacons>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<SealedCuts>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<BaseSpotLights>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<Repulsions>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<GravityTraps>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<DiveReels>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<EquipmentSlots>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<ItemContainers>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<Cyclops>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<CyclopsDecoys>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<LavaLarvae>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<CrashHomes>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<Rockets>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<TimeCapsules>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<PrecursorTeleporters>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<PrecursorProximityTriggers>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<MobileVehicleBay>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<Interior>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<NitroxConsole>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<Terrain>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<ExosuitModuleEvent>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<SeamothModulesEvent>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<Fires>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<FireExtinguishers>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<RemoteHeldItems>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<FireExtinguisherHolders>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<MapRoomCameras>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<MapRoomCameraPreviews>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<MapRoomCameraStates>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<MapRoomCameraDocks>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<StalkerCameraGrabs>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<ScannerRoomClientDiagnostics>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<MapRoomScans>().InstancePerLifetimeScope();
            containerBuilder.Register(_ => FMODWhitelist.Load(GameInfo.Subnautica)).InstancePerLifetimeScope();
            containerBuilder.RegisterType<FMODSystem>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<PlayerPainSounds>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<RemoteSoundLoops>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<RemoteEntitySounds>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<NitroxSettingsManager>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<ThrottledPacketSender>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<PlayerCinematics>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<NitroxPDATabManager>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<TimeManager>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<SleepManager>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<BulletManager>().InstancePerLifetimeScope();
            containerBuilder.RegisterType<NtpSyncer>().InstancePerLifetimeScope();
        }

        private void RegisterMetadataDependencies(ContainerBuilder containerBuilder)
        {
            containerBuilder.RegisterAssemblyTypes(currentAssembly)
                            .AssignableTo<IEntityMetadataExtractor>()
                            .As<IEntityMetadataExtractor>()
                            .AsSelf()
                            .SingleInstance();
            containerBuilder.RegisterAssemblyTypes(currentAssembly)
                            .AssignableTo<IEntityMetadataProcessor>()
                            .As<IEntityMetadataProcessor>()
                            .AsSelf()
                            .SingleInstance();
            containerBuilder.RegisterType<EntityMetadataManager>().InstancePerLifetimeScope();
        }

        private void RegisterPacketProcessors(ContainerBuilder containerBuilder)
        {
            containerBuilder
                .RegisterAssemblyTypes(currentAssembly)
                .AsClosedTypesOf(typeof(IClientPacketProcessor<>))
                .As<IPacketProcessor>()
                .InstancePerLifetimeScope();

            containerBuilder.RegisterType<PacketProcessorsInvoker>().InstancePerLifetimeScope();
        }

        private void RegisterColorSwapManagers(ContainerBuilder containerBuilder)
        {
            containerBuilder
                .RegisterAssemblyTypes(currentAssembly)
                .AssignableTo<IColorSwapManager>()
                .As<IColorSwapManager>()
                .SingleInstance();
        }

        private void RegisterInitialSyncProcessors(ContainerBuilder containerBuilder)
        {
            containerBuilder
                .RegisterAssemblyTypes(currentAssembly)
                .AssignableTo<IInitialSyncProcessor>()
                .As<IInitialSyncProcessor>()
                .InstancePerLifetimeScope();
        }
    }
}
