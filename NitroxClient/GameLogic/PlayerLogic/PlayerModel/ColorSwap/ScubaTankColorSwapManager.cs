using System.Collections.Generic;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.Abstract;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap.Strategy;
using static NitroxClient.GameLogic.PlayerLogic.PlayerModel.PlayerEquipmentConstants;

namespace NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap;

public class ScubaTankColorSwapManager : IColorSwapManager
{
    public IEnumerable<BodyTextureSwap> CreateTextureSwaps(INitroxPlayer nitroxPlayer)
    {
        HsvSwapper scubaTankFilter = new(new HueSwapper(nitroxPlayer.PlayerSettings.PlayerColor.ToUnity()));
        scubaTankFilter.SetHueRange(0f, 30f);

        return [new BodyTextureSwap(nitroxPlayer.PlayerModel.GetRenderer(SCUBA_TANK_GAME_OBJECT_NAME).material, new ColorRegions().Add(scubaTankFilter), "_MainTex", "_SpecTex")];
    }
}
