using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication;
using NitroxClient.Communication.Abstract;
using NitroxClient.MonoBehaviours.Vehicles;
using UnityEngine;

namespace NitroxClient.GameLogic;

public class ExosuitModuleEvent
{
    public static readonly int UseToolAnimation = Animator.StringToHash("use_tool");
    public static readonly int BashAnimation = Animator.StringToHash("bash");

    private readonly IPacketSender packetSender;
    private readonly SimulationOwnership simulationOwnership;

    public ExosuitModuleEvent(IPacketSender packetSender, SimulationOwnership simulationOwnership)
    {
        this.packetSender = packetSender;
        this.simulationOwnership = simulationOwnership;
    }

    public void BroadcastArmAction(TechType techType, Exosuit exosuit, IExosuitArm exosuitArm, ExosuitArmAction armAction)
    {
        if (exosuit.TryGetIdOrWarn(out NitroxId id) && simulationOwnership.HasAnyLockType(id))
        {
            ExosuitArmActionPacket packet = new(techType, id, GetArmSide(exosuitArm), armAction);
            packetSender.Send(packet);
        }
    }

    public static Exosuit.Arm GetArmSide(IExosuitArm arm)
    {
        return arm.GetGameObject().transform.localScale.x > 0 ? Exosuit.Arm.Left : Exosuit.Arm.Right;
    }

    public static void UseClaw(ExosuitClawArm clawArm, ExosuitArmAction armAction)
    {
        switch (armAction)
        {
            case ExosuitArmAction.START_USE_TOOL:
                clawArm.animator.SetTrigger(UseToolAnimation);
                break;
            case ExosuitArmAction.ALT_HIT:
                clawArm.animator.SetTrigger(BashAnimation);
                clawArm.fxControl.Play(0);
                break;
        }
    }

    public static void UseDrill(ExosuitDrillArm drillArm, ExosuitArmAction armAction)
    {
        switch (armAction)
        {
            case ExosuitArmAction.START_USE_TOOL:
                drillArm.animator.SetBool(UseToolAnimation, true);
                drillArm.loop.Play();
                break;
            case ExosuitArmAction.END_USE_TOOL:
                drillArm.animator.SetBool(UseToolAnimation, false);
                drillArm.StopEffects();
                break;
            case ExosuitArmAction.DRILL_HIT_START:
                // What ExosuitDrillArm.OnHit shows while the pilot's drill bites (it runs for the pilot only). The rock-hit
                // loop is not in the sound whitelist, so this is the only time the others hear it.
                drillArm.loopHit.Play();
                if (drillArm.fxControl && drillArm.fxControl.emitters.Length > 0 && drillArm.fxControl.emitters[0].fxPS &&
                    !drillArm.fxControl.emitters[0].fxPS.emission.enabled)
                {
                    drillArm.fxControl.Play(0);
                }
                break;
            case ExosuitArmAction.DRILL_HIT_END:
                drillArm.StopEffects();
                break;
            default:
                Log.Error($"Drill arm got an arm action it should not get: {armAction}");
                break;
        }
    }

    public static void UseGrappling(ExosuitGrapplingArm grapplingArm, ExosuitArmAction armAction)
    {
        switch (armAction)
        {
            case ExosuitArmAction.END_USE_TOOL:
                grapplingArm.animator.SetBool(UseToolAnimation, false);
                grapplingArm.ResetHook();
                break;
            case ExosuitArmAction.START_USE_TOOL:
                grapplingArm.animator.SetBool(UseToolAnimation, true);
                LaunchHookCopy(grapplingArm);
                // The shot is heard from this replay, as the game plays it in the pilot's game (ExosuitGrapplingArm.OnHit),
                // and not sent on: the pilot's game does not send its own either (ExosuitGrapplingArm_OnHit_Patch). Sent
                // by the pilot it only reached players within the sound list's 20 m of the pilot, so a watcher a little
                // farther away heard the hook fly but not its shot.
                using (PacketSuppressor<FMODAssetPacket>.Suppress())
                {
                    Utils.PlayFMODAsset(grapplingArm.shootSound, grapplingArm.front, 15f);
                }
                break;
            default:
                Log.Error($"Grappling arm got an arm action it should not get: {armAction}");
                break;
        }
    }

    /// <summary>
    ///     Sends a copy of another player's hook out of its arm as ExosuitGrapplingArm.OnHit does; its flight then follows
    ///     the pilot's (GrapplingHookMovement). Also for a movement that comes before the shot, or after this game's copy
    ///     of the arm put the hook back by itself (it measures its 35 m from its own copy of the Prawn Suit): a hook still
    ///     in its arm would ignore the movement and stay there while the pilot's flies on.
    /// </summary>
    public static void LaunchHookCopy(ExosuitGrapplingArm grapplingArm)
    {
        GrapplingHookOwner.Mark(grapplingArm);
        if (grapplingArm.hook.flying)
        {
            return;
        }
        if (!grapplingArm.rope.isLaunching)
        {
            grapplingArm.rope.LaunchHook(35f);
        }
        GrapplingHook hook = grapplingArm.hook;
        hook.transform.parent = null;
        hook.transform.position = grapplingArm.front.transform.position;
        hook.SetFlying(true);
        grapplingArm.grapplingStartPos = grapplingArm.GetComponentInParent<Exosuit>().transform.position;
    }

    public static void UsePropulsion(ExosuitPropulsionArm propulsionArm, ExosuitArmAction armAction)
    {
        switch (armAction)
        {
            case ExosuitArmAction.START_USE_TOOL:
                propulsionArm.propulsionCannon.animator.SetBool(UseToolAnimation, true);
                break;
            case ExosuitArmAction.END_USE_TOOL:
                propulsionArm.propulsionCannon.animator.SetBool(UseToolAnimation, false);
                break;
            default:
                Log.Error($"Propulsion arm got an arm action it should not get: {armAction}");
                break;
        }
    }

    public static void UseTorpedo(ExosuitTorpedoArm torpedoArm, ExosuitArmAction armAction)
    {
        switch (armAction)
        {
            case ExosuitArmAction.START_USE_TOOL:
                torpedoArm.animator.SetBool(UseToolAnimation, true);
                break;
            case ExosuitArmAction.END_USE_TOOL:
                torpedoArm.animator.SetBool(UseToolAnimation, false);
                break;
            default:
                Log.Error($"Torpedo arm got an arm action it should not get: {armAction}");
                break;

        }
    }
}
