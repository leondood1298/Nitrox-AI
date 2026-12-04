using System.Collections.Generic;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap;

namespace NitroxClient.GameLogic.PlayerLogic.PlayerModel.Abstract
{
    public interface IColorSwapManager
    {
        /// <summary>
        ///     The textures of one piece of gear on the player's body that take their colour. Called on the main thread when
        ///     the body is made; the textures are coloured over the next frames.
        /// </summary>
        IEnumerable<BodyTextureSwap> CreateTextureSwaps(INitroxPlayer nitroxPlayer);
    }
}
