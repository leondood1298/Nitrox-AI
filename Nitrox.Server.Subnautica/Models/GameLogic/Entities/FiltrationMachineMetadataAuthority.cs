using System.Diagnostics.CodeAnalysis;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Bases;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities.Metadata;

namespace Nitrox.Server.Subnautica.Models.GameLogic.Entities;

// Only the simulating player runs a filtration machine's timers; a late copy from a previous one would put progress back
internal static class FiltrationMachineMetadataAuthority
{
    private const float TOLERANCE = 0.01f;

    public static bool TryAccept(Entity machine, FiltrationMachineMetadata requested, bool fromSimulatingPlayer, [NotNullWhen(true)] out FiltrationMachineMetadata? accepted)
    {
        accepted = null;
        if (!fromSimulatingPlayer || !IsFiltrationMachine(machine) ||
            !IsPossible(requested.TimeRemainingWater, FiltrationMachineMetadata.WATER_SECONDS) || !IsPossible(requested.TimeRemainingSalt, FiltrationMachineMetadata.SALT_SECONDS))
        {
            return false;
        }
        accepted = new FiltrationMachineMetadata(WithinRange(requested.TimeRemainingWater, FiltrationMachineMetadata.WATER_SECONDS),
                                                 WithinRange(requested.TimeRemainingSalt, FiltrationMachineMetadata.SALT_SECONDS));
        return true;
    }

    // Its entity may carry no tech type to check against
    internal static bool IsFiltrationMachine(Entity entity) => entity is InteriorPieceEntity && entity.TechType?.Name is null or "None" or "BaseFiltrationMachine" or "FiltrationMachine";

    private static bool IsPossible(float timeRemaining, float startValue) => float.IsFinite(timeRemaining) && timeRemaining <= startValue + TOLERANCE;

    private static float WithinRange(float timeRemaining, float startValue) => timeRemaining > 0f ? Math.Min(timeRemaining, startValue) : FiltrationMachineMetadata.IDLE;
}
