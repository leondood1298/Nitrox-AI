using System.Collections.Generic;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.Abstract;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap.Strategy;
using static NitroxClient.GameLogic.PlayerLogic.PlayerModel.PlayerEquipmentConstants;

namespace NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap;

public class RadiationTankColorSwapManager : IColorSwapManager
{
    public IEnumerable<BodyTextureSwap> CreateTextureSwaps(INitroxPlayer nitroxPlayer)
    {
        HsvSwapper radiationTankFilter = new(new HueSwapper(nitroxPlayer.PlayerSettings.PlayerColor.ToUnity()));
        radiationTankFilter.SetHueRange(0f, 85f);

        return [new BodyTextureSwap(nitroxPlayer.PlayerModel.GetRenderer(RADIATION_TANK_GAME_OBJECT_NAME).material, new ColorRegions().Add(radiationTankFilter), "_MainTex", "_SpecTex")];
    }
}
