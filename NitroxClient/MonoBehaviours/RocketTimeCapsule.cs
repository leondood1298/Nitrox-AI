using Nitrox.Model.DataStructures;
using UnityEngine;

namespace NitroxClient.MonoBehaviours;

// The game's single time capsule takes this rocket's capsule id when opened from its cockpit (see TimeCapsules)
public class RocketTimeCapsule : MonoBehaviour
{
    public NitroxId CapsuleId { get; set; }

    public bool HasText { get; set; }

    public bool HasItems { get; set; }

    public static RocketTimeCapsule Attach(GameObject rocketObject, NitroxId capsuleId)
    {
        RocketTimeCapsule reference = rocketObject.EnsureComponent<RocketTimeCapsule>();
        reference.CapsuleId = capsuleId;
        return reference;
    }
}
