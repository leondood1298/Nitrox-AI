using UnityEngine;

namespace NitroxClient.MonoBehaviours;

// When the server last put this item into a slot here (see SlotSwapGuard)
public sealed class SlotArrival : MonoBehaviour
{
    public float ArrivedAt;
}
