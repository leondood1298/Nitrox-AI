using NitroxClient.GameLogic.PlayerLogic.PlayerModel.Abstract;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap;
using UnityEngine;

namespace Nitrox.Test.Client.GameLogic.PlayerLogic.PlayerModel;

[TestClass]
public class ColorRegionsTest
{
    private static readonly Color32 grey = new(100, 100, 100, 255);
    private static readonly Color32 red = new(255, 0, 0, 255);
    private static readonly Color32 blue = new(0, 0, 255, 255);

    [TestMethod]
    public void SwapColors_OverlappingBlocks_LaterBlockWinsFromTheOriginalPixels()
    {
        // 4 x 2 pixels; the second block covers columns 2 and 3 of both rows and overlaps the first
        Color32[] pixels = [.. Enumerable.Repeat(grey, 8)];
        CountingStrategy first = new(new Color(1f, 0f, 0f));
        CountingStrategy second = new(new Color(0f, 0f, 1f));
        ColorRegions regions = new ColorRegions().Add(new HsvSwapper(first), new TextureBlock(0, 0, 3, 1))
                                                 .Add(new HsvSwapper(second), new TextureBlock(2, 0, 2, 2));

        regions.SwapColors(pixels, 4, 2);

        pixels.Should().Equal(red, red, blue, blue, grey, grey, blue, blue);
        // Each pixel once: the first block leaves the overlap to the second
        first.Calls.Should().Be(2);
        second.Calls.Should().Be(4);
    }

    private class CountingStrategy(Color result) : IColorSwapStrategy
    {
        public int Calls { get; private set; }

        public Color SwapColor(Color originalColor)
        {
            Calls++;
            return result;
        }
    }
}
