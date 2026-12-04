using System.Collections.Generic;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.Abstract;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap.Strategy;
using UnityEngine;
using static NitroxClient.GameLogic.PlayerLogic.PlayerModel.PlayerEquipmentConstants;

namespace NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap;

public class RadiationHelmetColorSwapManager : IColorSwapManager
{
    public IEnumerable<BodyTextureSwap> CreateTextureSwaps(INitroxPlayer nitroxPlayer)
    {
        HsvSwapper radiationHelmetFilter = new(new HueSaturationVibrancySwapper(nitroxPlayer.PlayerSettings.PlayerColor.ToUnity()));
        radiationHelmetFilter.SetSaturationRange(0f, 35f);
        radiationHelmetFilter.SetVibrancyRange(30f, 100f);

        GameObject playerModel = nitroxPlayer.PlayerModel;
        Material helmet = playerModel.GetRenderer(RADIATION_HELMET_GAME_OBJECT_NAME).material;
        Material neckClasp = playerModel.GetRenderer(RADIATION_SUIT_NECK_CLASP_GAME_OBJECT_NAME).material;

        // The neck clasp has always been given the helmet's coloured pixels
        return [new BodyTextureSwap(helmet, new ColorRegions().Add(radiationHelmetFilter)).SharedWith(neckClasp)];
    }
}
