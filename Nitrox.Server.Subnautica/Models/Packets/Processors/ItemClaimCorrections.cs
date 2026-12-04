using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Model.Subnautica.DataStructures.GameLogic.Entities;
using Nitrox.Server.Subnautica.Models.Packets.Core;

namespace Nitrox.Server.Subnautica.Models.Packets.Processors;

/// <summary>
///     What a client is sent when it took an item another player got first (see <see cref="GameLogic.ItemClaims" />).
/// </summary>
internal static class ItemClaimCorrections
{
    public static async Task PutBackAsync(AuthProcessorContext context, Entity current, string holderName)
    {
        await context.ReplyAsync(new SpawnEntities(current, forceRespawn: true));
        await context.ReplyAsync(new ItemClaimLost(current.Id, current.TechType, holderName, false, false));
    }

    public static async Task RemoveMadeItemAsync(AuthProcessorContext context, Entity made, string winnerName, bool reserved)
    {
        await context.ReplyAsync(new ItemClaimLost(made.Id, made.TechType, winnerName, true, reserved));
    }
}
