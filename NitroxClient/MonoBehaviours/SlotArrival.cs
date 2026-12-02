using UnityEngine;

namespace NitroxClient.MonoBehaviours;

/// <summary>
///     When the server last put this item into a slot in this game (see <see cref="GameLogic.SlotSwapGuard" />).
/// </summary>
public sealed class SlotArrival : MonoBehaviour
{
    public float ArrivedAt;
}
