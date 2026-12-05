using UnityEngine;

namespace NitroxClient.MonoBehaviours.Vehicles;

// A flying hook is unparented from its arm; set on a hook we move for a remote player
public sealed class GrapplingHookOwner : MonoBehaviour
{
    public Exosuit Exosuit { get; private set; }

    public static void Mark(ExosuitGrapplingArm arm)
    {
        arm.hook.gameObject.EnsureComponent<GrapplingHookOwner>().Exosuit = arm.GetComponentInParent<Exosuit>();
    }
}
