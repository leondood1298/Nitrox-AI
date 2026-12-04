using NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap.Strategy;
using UnityEngine;

namespace Nitrox.Test.Client.GameLogic.PlayerLogic.PlayerModel;

[TestClass]
public class HsvSwapperTest
{
    [TestMethod]
    public void SwapColor_PixelOutsideTheHueRange_KeptExactly()
    {
        HsvSwapper filter = new(new HueSwapper(Color.green));
        filter.SetHueRange(0f, 35f);
        Color32 blue = new(20, 40, 200, 128);

        filter.SwapColor(blue).Should().Be(blue);
        Color32 swapped = filter.SwapColor(new Color32(200, 40, 20, 128));
        swapped.g.Should().BeGreaterThan(swapped.r);
        swapped.a.Should().Be(128);
    }
}
