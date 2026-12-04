using System.Collections.Generic;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.Abstract;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap.Strategy;
using UnityEngine;
using static NitroxClient.GameLogic.PlayerLogic.PlayerModel.PlayerEquipmentConstants;

namespace NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap;

public class FinColorSwapManager : IColorSwapManager
{
    public IEnumerable<BodyTextureSwap> CreateTextureSwaps(INitroxPlayer nitroxPlayer)
    {
        HsvSwapper finFilter = new(new HueSwapper(nitroxPlayer.PlayerSettings.PlayerColor.ToUnity()));
        finFilter.SetHueRange(0f, 35f);

        GameObject playerModel = nitroxPlayer.PlayerModel;
        Material basicFin = playerModel.GetRenderer(FINS_GAME_OBJECT_NAME).material;
        Material chargedFin = playerModel.GetRenderer(CHARGED_FINS_GAME_OBJECT_NAME).material;
        Material glideFin = playerModel.GetRenderer(GLIDE_FINS_GAME_OBJECT_NAME).material;

        // All fin models use the same texture
        return
        [
            new BodyTextureSwap(basicFin, new ColorRegions().Add(finFilter), "_MainTex", "_SpecTex")
                .SharedWith(chargedFin)
                .SharedWith(glideFin)
        ];
    }
}
