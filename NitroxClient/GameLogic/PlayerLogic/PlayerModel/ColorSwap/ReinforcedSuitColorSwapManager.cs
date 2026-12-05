using System.Collections.Generic;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.Abstract;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap.Strategy;
using UnityEngine;
using static NitroxClient.GameLogic.PlayerLogic.PlayerModel.PlayerEquipmentConstants;

namespace NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap;

public class ReinforcedSuitColorSwapManager : IColorSwapManager
{
    public IEnumerable<BodyTextureSwap> CreateTextureSwaps(INitroxPlayer nitroxPlayer)
    {
        HsvSwapper reinforcedSuitFilter = new(new HueSwapper(nitroxPlayer.PlayerSettings.PlayerColor.ToUnity()));
        reinforcedSuitFilter.SetHueRange(0f, 20f);
        reinforcedSuitFilter.SetSaturationRange(45f, 100f);

        GameObject playerModel = nitroxPlayer.PlayerModel;
        SkinnedMeshRenderer reinforcedSuitRenderer = playerModel.GetRenderer(REINFORCED_SUIT_GAME_OBJECT_NAME);
        Material suit = reinforcedSuitRenderer.material;
        Material arms = reinforcedSuitRenderer.materials[1];
        Material gloves = playerModel.GetRenderer(REINFORCED_GLOVES_GAME_OBJECT_NAME).material;

        return
        [
            new BodyTextureSwap(suit, new ColorRegions().Add(reinforcedSuitFilter), "_MainTex", "_SpecTex"),
            new BodyTextureSwap(arms, new ColorRegions().Add(reinforcedSuitFilter), "_MainTex", "_SpecTex"),
            new BodyTextureSwap(gloves, new ColorRegions().Add(reinforcedSuitFilter))
        ];
    }
}
