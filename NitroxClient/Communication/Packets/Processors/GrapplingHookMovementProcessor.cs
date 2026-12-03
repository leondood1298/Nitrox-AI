using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Packets.Processors.Core;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using NitroxClient.MonoBehaviours.Vehicles;
using UnityEngine;

namespace NitroxClient.Communication.Packets.Processors;

internal sealed class GrapplingHookMovementProcessor : IClientPacketProcessor<GrapplingHookMovement>
{
    public Task Process(ClientProcessorContext context, GrapplingHookMovement packet)
    {
        Exosuit exosuit = NitroxEntity.RequireObjectFrom(packet.ExosuitId).RequireComponent<Exosuit>();
        IExosuitArm arm = packet.ArmSide == Exosuit.Arm.Left ? exosuit.leftArm : exosuit.rightArm;

        if (arm is not ExosuitGrapplingArm grapplingArm)
        {
            Log.Error($"{packet.ArmSide} arm of exosuit {packet.ExosuitId} is not a grappling arm");
            return Task.CompletedTask;
        }

        GrapplingHookOwner.Mark(grapplingArm);
        // Only while the pilot uses the arm (its shot was replayed here): a late movement after the hook came back must
        // not send it out again
        if (grapplingArm.animator.GetBool(ExosuitModuleEvent.UseToolAnimation))
        {
            ExosuitModuleEvent.LaunchHookCopy(grapplingArm);
        }

        Rigidbody rb = grapplingArm.hook.RequireComponent<Rigidbody>();

        rb.position = packet.Position.ToUnity();
        rb.velocity = packet.Velocity.ToUnity();
        rb.rotation = packet.Rotation.ToUnity();
        return Task.CompletedTask;
    }
}
