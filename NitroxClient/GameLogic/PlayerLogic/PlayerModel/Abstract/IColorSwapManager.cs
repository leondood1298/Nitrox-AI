using System.Collections.Generic;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap;

namespace NitroxClient.GameLogic.PlayerLogic.PlayerModel.Abstract
{
    public interface IColorSwapManager
    {
        // Called on the main thread when the body is made; the textures are coloured over the next frames
        IEnumerable<BodyTextureSwap> CreateTextureSwaps(INitroxPlayer nitroxPlayer);
    }
}
