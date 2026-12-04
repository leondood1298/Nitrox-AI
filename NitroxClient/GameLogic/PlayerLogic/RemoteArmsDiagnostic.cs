using System.Collections.Generic;
using System.Globalization;
using RootMotion.FinalIK;
using UnityEngine;

namespace NitroxClient.GameLogic.PlayerLogic;

/// <summary>
///     Diagnostic [RPA1]: what poses the arms of another player's body, logged when they draw or put away a tool. It
///     shows whether the pose comes from the animator (its float and bool parameters, its layers) or from the IK (the
///     hands' targets, the arms' aim and what they aim at).
/// </summary>
public static class RemoteArmsDiagnostic
{
    public static string Describe(ArmsController arms)
    {
        List<string> parts = [];
        Animator animator = arms.animator ? arms.animator : arms.GetComponent<Animator>();
        if (animator && animator.isActiveAndEnabled)
        {
            List<string> floats = [];
            List<string> bools = [];
            foreach (AnimatorControllerParameter parameter in animator.parameters)
            {
                switch (parameter.type)
                {
                    case AnimatorControllerParameterType.Float:
                        floats.Add($"{parameter.name}={Format(animator.GetFloat(parameter.nameHash))}");
                        break;
                    case AnimatorControllerParameterType.Bool when animator.GetBool(parameter.nameHash):
                        bools.Add(parameter.name);
                        break;
                }
            }
            List<string> layers = [];
            for (int i = 0; i < animator.layerCount; i++)
            {
                layers.Add($"{animator.GetLayerName(i)}={Format(animator.GetLayerWeight(i))}");
            }
            parts.Add($"floats [{string.Join(", ", floats)}]");
            parts.Add($"bools on [{string.Join(", ", bools)}]");
            parts.Add($"layers [{string.Join(", ", layers)}]");
        }
        else
        {
            parts.Add("no active animator");
        }

        FullBodyBipedIK ik = arms.ik;
        if (ik)
        {
            parts.Add($"body IK weight {Format(ik.solver.IKPositionWeight)}, right hand {Effector(ik.solver.rightHandEffector)}, left hand {Effector(ik.solver.leftHandEffector)}");
        }
        parts.Add($"right aim {Aim(arms.rightAim)}, left aim {Aim(arms.leftAim)}");
        parts.Add($"world targets {Name(arms.leftWorldTarget)}/{Name(arms.rightWorldTarget)}");
        return string.Join("; ", parts);
    }

    private static string Effector(IKEffector effector)
    {
        return effector == null ? "none" : $"{Name(effector.target)} weight {Format(effector.positionWeight)}";
    }

    private static string Aim(ArmsController.ArmAiming aiming)
    {
        if (aiming == null || !aiming.aimer)
        {
            return "none";
        }
        IKSolverAim solver = aiming.aimer.solver;
        string target = solver.target ? $"{solver.target.gameObject.GetFullHierarchyPath()} at {solver.target.position}" : $"position {solver.IKPosition}";
        return $"on={aiming.shouldAim} weight {Format(solver.IKPositionWeight)} at {target}";
    }

    private static string Name(Transform? transform) => transform ? transform.name : "none";

    private static string Format(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
}
