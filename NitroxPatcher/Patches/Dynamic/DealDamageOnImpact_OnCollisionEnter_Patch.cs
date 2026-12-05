using System.Reflection;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     Skips the impacts of a contact with a remote player's vehicle or Cyclops that are only its copy being put back (see <see cref="CopyImpacts" />).
/// </summary>
public sealed partial class DealDamageOnImpact_OnCollisionEnter_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((DealDamageOnImpact t) => t.OnCollisionEnter(default));

    public static bool Prefix(DealDamageOnImpact __instance, Collision collision)
    {
        // The hatches and decks of a Cyclops have kinematic rigidbodies of their own under the hull's
        Rigidbody other = collision.rigidbody;
        if (!other)
        {
            return true;
        }
        MovementReplicator copy = other.GetComponentInParent<MovementReplicator>();
        return !copy || Resolve<CopyImpacts>().IsNewContact(__instance.GetInstanceID(), copy.GetInstanceID(), Time.time);
    }
}
