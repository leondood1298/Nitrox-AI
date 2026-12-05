using System.Collections.Generic;
using UnityEngine;

namespace NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap;

/// <summary>
///     The parts of a texture that take the player's colour. A later region wins where they overlap.
/// </summary>
public class ColorRegions
{
    private readonly List<(HsvSwapper Filter, TextureBlock? Block)> regions = [];

    public ColorRegions Add(HsvSwapper filter, TextureBlock? block = null)
    {
        regions.Add((filter, block));
        return this;
    }

    // Rows from the bottom, as Texture2D keeps them. Runs off the main thread.
    public void SwapColors(Color32[] pixels, int width, int height)
    {
        // Backwards, skipping what a later region covers: each pixel is then coloured once, from its original value
        for (int i = regions.Count - 1; i >= 0; i--)
        {
            (HsvSwapper filter, TextureBlock? block) = regions[i];
            int x0 = block?.X ?? 0;
            int y0 = block?.Y ?? 0;
            int x1 = block != null ? block.X + block.BlockWidth : width;
            int y1 = block != null ? block.Y + block.BlockHeight : height;
            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++)
                {
                    if (!CoveredAfter(i, x, y))
                    {
                        int index = y * width + x;
                        pixels[index] = filter.SwapColor(pixels[index]);
                    }
                }
            }
        }
    }

    private bool CoveredAfter(int region, int x, int y)
    {
        for (int i = region + 1; i < regions.Count; i++)
        {
            TextureBlock? block = regions[i].Block;
            if (block == null || (x >= block.X && x < block.X + block.BlockWidth && y >= block.Y && y < block.Y + block.BlockHeight))
            {
                return true;
            }
        }
        return false;
    }
}
