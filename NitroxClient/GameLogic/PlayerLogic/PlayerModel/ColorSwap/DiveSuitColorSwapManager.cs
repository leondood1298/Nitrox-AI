using System.Collections.Generic;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.Abstract;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap.Strategy;
using UnityEngine;
using static NitroxClient.GameLogic.PlayerLogic.PlayerModel.PlayerEquipmentConstants;

namespace NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap;

public class DiveSuitColorSwapManager : IColorSwapManager
{
    public IEnumerable<BodyTextureSwap> CreateTextureSwaps(INitroxPlayer nitroxPlayer)
    {
        HsvSwapper diveSuitFilter = new(new HueSwapper(nitroxPlayer.PlayerSettings.PlayerColor.ToUnity()));
        diveSuitFilter.SetHueRange(5f, 45f);

        SkinnedMeshRenderer diveSuitRenderer = nitroxPlayer.PlayerModel.GetRenderer(DIVE_SUIT_GAME_OBJECT_NAME);
        Material torso = diveSuitRenderer.material;
        Material arms = diveSuitRenderer.materials[1];

        return
        [
            new BodyTextureSwap(torso, new ColorRegions().Add(diveSuitFilter)),
            new BodyTextureSwap(arms, new ColorRegions().Add(diveSuitFilter))
        ];
    }
}
