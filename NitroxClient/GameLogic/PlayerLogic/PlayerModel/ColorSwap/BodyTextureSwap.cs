using System.Collections.Generic;
using UnityEngine;

namespace NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap;

/// <summary>
///     One texture of a body that takes the player's colour: the material it is read from, how its pixels change, and
///     where the coloured copy goes.
/// </summary>
public class BodyTextureSwap
{
    private readonly List<Material> sharedWith = [];
    private readonly string[] alsoAs;

    public Material Material { get; }
    public Texture2D? Source { get; }
    public ColorRegions Regions { get; }

    /// <param name="material">Its main texture is coloured.</param>
    /// <param name="regions">The parts of the texture that change.</param>
    /// <param name="alsoAs">Texture properties of the material that are also set to the coloured texture.</param>
    public BodyTextureSwap(Material material, ColorRegions regions, params string[] alsoAs)
    {
        Material = material;
        Source = material.mainTexture as Texture2D;
        Regions = regions;
        this.alsoAs = alsoAs;
    }

    /// <summary>
    ///     Puts the same coloured texture on another material whose main texture has the same size.
    /// </summary>
    public BodyTextureSwap SharedWith(Material material)
    {
        sharedWith.Add(material);
        return this;
    }

    /// <summary>
    ///     Shows the coloured texture on the body.
    /// </summary>
    public void Apply(Texture2D coloured)
    {
        SetOn(Material, coloured);
        foreach (Material other in sharedWith)
        {
            // Another size would put the pixels on the wrong places of its model
            if (other && other.mainTexture && other.mainTexture.width == coloured.width && other.mainTexture.height == coloured.height)
            {
                SetOn(other, coloured);
            }
            else
            {
                Log.Warn($"[{nameof(BodyTextureSwap)}] {(other ? other.name : "A destroyed material")} does not have the size of {coloured.name}; it keeps its own colours");
            }
        }
    }

    private void SetOn(Material material, Texture2D coloured)
    {
        material.mainTexture = coloured;
        foreach (string property in alsoAs)
        {
            material.SetTexture(property, coloured);
        }
    }
}
