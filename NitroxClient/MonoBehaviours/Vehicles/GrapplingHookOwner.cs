using UnityEngine;

namespace NitroxClient.MonoBehaviours.Vehicles;

/// <summary>
///     The Prawn Suit a grappling hook belongs to: a flying hook is unparented from its arm and the game keeps no way back.
///     Set on a hook this game moves for another player (its shot or movement replayed here); a hook without it was only
///     ever this game's own.
/// </summary>
public sealed class GrapplingHookOwner : MonoBehaviour
{
    public Exosuit Exosuit { get; private set; }

    public static void Mark(ExosuitGrapplingArm arm)
    {
        arm.hook.gameObject.EnsureComponent<GrapplingHookOwner>().Exosuit = arm.GetComponentInParent<Exosuit>();
    }
}
