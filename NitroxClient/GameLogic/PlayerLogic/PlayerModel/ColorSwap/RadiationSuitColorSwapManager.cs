using System.Collections.Generic;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.Abstract;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap.Strategy;
using UnityEngine;
using static NitroxClient.GameLogic.PlayerLogic.PlayerModel.PlayerEquipmentConstants;

namespace NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap;

public class RadiationSuitColorSwapManager : IColorSwapManager
{
    private readonly TextureBlock beltTextureBlock = new(570, 0, 454, 1024);
    private readonly TextureBlock feetTextureBlock = new(525, 324, 250, 325);
    private readonly TextureBlock legTextureBlock = new(700, 484, 130, 155);

    public IEnumerable<BodyTextureSwap> CreateTextureSwaps(INitroxPlayer nitroxPlayer)
    {
        Color playerColor = nitroxPlayer.PlayerSettings.PlayerColor.ToUnity();
        HueSaturationVibrancySwapper hueSaturationVibrancySwapper = new(playerColor);
        HueSwapper hueSwapper = new(playerColor);

        HsvSwapper radiationSuitLegFilter = new(hueSaturationVibrancySwapper);
        radiationSuitLegFilter.SetSaturationRange(0f, 35f);
        radiationSuitLegFilter.SetVibrancyRange(40f, 100f);

        HsvSwapper radiationSuitArmAndFeetFilter = new(hueSwapper);
        radiationSuitArmAndFeetFilter.SetHueRange(0f, 100f);
        radiationSuitArmAndFeetFilter.SetVibrancyRange(30f, 100f);

        HsvSwapper radiationSuitBeltFilter = new(hueSwapper);
        radiationSuitBeltFilter.SetVibrancyRange(3f, 100f);
        radiationSuitBeltFilter.SetHueRange(0f, 90f);

        SkinnedMeshRenderer radiationSuitRenderer = nitroxPlayer.PlayerModel.GetRenderer(RADIATION_SUIT_GAME_OBJECT_NAME);
        Material body = radiationSuitRenderer.material;
        Material armSleeves = radiationSuitRenderer.materials[1];

        // In this order, as the blocks overlap
        ColorRegions bodyRegions = new ColorRegions().Add(radiationSuitLegFilter, legTextureBlock)
                                                     .Add(radiationSuitArmAndFeetFilter, feetTextureBlock)
                                                     .Add(radiationSuitBeltFilter, beltTextureBlock);
        return
        [
            new BodyTextureSwap(body, bodyRegions, "_MainText", "_SpecTex"),
            new BodyTextureSwap(armSleeves, new ColorRegions().Add(radiationSuitArmAndFeetFilter), "_MainText", "_SpecTex")
        ];
    }
}
