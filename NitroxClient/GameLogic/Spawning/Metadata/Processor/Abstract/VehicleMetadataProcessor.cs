using Nitrox.Model.DataStructures.Unity;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;
using UnityEngine;

namespace NitroxClient.GameLogic.Spawning.Metadata.Processor.Abstract;

public abstract class VehicleMetadataProcessor<T> : EntityMetadataProcessor<T> where T : VehicleMetadata
{
    protected void SetHealth(GameObject gameObject, VehicleMetadata metadata)
    {
        LiveMixin liveMixin = gameObject.RequireComponentInChildren<LiveMixin>(true);
        // The session's instance, the one the LiveMixin patches read: this processor outlives the session
        Resolve<LiveMixinManager>().SyncRemoteHealth(liveMixin, metadata.Health, default, (DamageType)metadata.LastHitType);
    }

    protected void SetInPrecursor(Vehicle vehicle, bool inPrecursor)
    {
        vehicle.precursorOutOfWater = inPrecursor;
    }

    protected void SetNameAndColors(SubName subName, string text, NitroxVector3[] nitroxColor) => SubNameInputMetadataProcessor.SetNameAndColors(subName, text, nitroxColor);
}
