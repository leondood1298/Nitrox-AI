using System.Collections.Generic;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.Abstract;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap.Strategy;
using static NitroxClient.GameLogic.PlayerLogic.PlayerModel.PlayerEquipmentConstants;

namespace NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap;

public class RadiationSuitVestColorSwapManager : IColorSwapManager
{
    public IEnumerable<BodyTextureSwap> CreateTextureSwaps(INitroxPlayer nitroxPlayer)
    {
        HsvSwapper radiationSuitVestFilter = new(new HueSaturationVibrancySwapper(nitroxPlayer.PlayerSettings.PlayerColor.ToUnity()));
        radiationSuitVestFilter.SetSaturationRange(0f, 35f);
        radiationSuitVestFilter.SetVibrancyRange(12f, 100f);

        return [new BodyTextureSwap(nitroxPlayer.PlayerModel.GetRenderer(RADIATION_SUIT_VEST_GAME_OBJECT_NAME).material, new ColorRegions().Add(radiationSuitVestFilter))];
    }
}
