using System.Collections.Generic;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.Abstract;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap.Strategy;
using UnityEngine;
using static NitroxClient.GameLogic.PlayerLogic.PlayerModel.PlayerEquipmentConstants;

namespace NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap;

public class StillSuitColorSwapManager : IColorSwapManager
{
    public IEnumerable<BodyTextureSwap> CreateTextureSwaps(INitroxPlayer nitroxPlayer)
    {
        HsvSwapper stillSuitFilter = new(new HueSwapper(nitroxPlayer.PlayerSettings.PlayerColor.ToUnity()));
        stillSuitFilter.SetHueRange(0f, 75f);

        SkinnedMeshRenderer stillSuitRenderer = nitroxPlayer.PlayerModel.GetRenderer(STILL_SUIT_GAME_OBJECT_NAME);
        Material body = stillSuitRenderer.material;
        Material arms = stillSuitRenderer.materials[1];

        return
        [
            new BodyTextureSwap(body, new ColorRegions().Add(stillSuitFilter), "_MainTex", "_SpecTex"),
            new BodyTextureSwap(arms, new ColorRegions().Add(stillSuitFilter), "_MainTex", "_SpecTex")
        ];
    }
}
