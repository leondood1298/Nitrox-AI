using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NitroxClient.Extensions;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.Abstract;
using NitroxClient.GameLogic.PlayerLogic.PlayerModel.ColorSwap;
using NitroxClient.MonoBehaviours;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NitroxClient.GameLogic.PlayerLogic.PlayerModel;

public class PlayerModelManager
{
    private readonly IEnumerable<IColorSwapManager> colorSwapManagers;

    public PlayerModelManager(IEnumerable<IColorSwapManager> colorSwapManagers)
    {
        this.colorSwapManagers = colorSwapManagers;
    }

    /// <summary>
    ///     Textures being read, coloured or made at once. Each holds a pixel buffer, and the reading and the making take
    ///     main-thread time, so a join with several bodies does not do them all in one frame.
    /// </summary>
    private const int MAX_TEXTURES_IN_FLIGHT = 2;

    private int texturesInFlight;
    private int lastMainThreadStepFrame = -1;
    private readonly Dictionary<int, Stack<Color32[]>> pixelBuffers = [];

    public void BeginApplyPlayerColor(INitroxPlayer player)
    {
        Multiplayer.Main.StartCoroutine(ApplyPlayerColor(player));
    }

    /// <summary>
    ///     One inactive copy of the signal prefab, cloned for every remote player. A new one per player stayed behind each
    ///     time.
    /// </summary>
    private GameObject signalPrototype;

    private bool loadingSignalPrototype;

    private IEnumerator EnsureSignalPrototype()
    {
        while (loadingSignalPrototype)
        {
            yield return null;
        }
        if (signalPrototype)
        {
            yield break;
        }

        loadingSignalPrototype = true;
        try
        {
            CoroutineTask<GameObject> signalHandle = AddressablesUtility.InstantiateAsync("WorldEntities/Environment/Generated/Signal.prefab", Multiplayer.Main.transform, awake: false);
            yield return signalHandle;

            GameObject go = signalHandle.GetResult();
            go.name = "RemotePlayerSignalPrototype";
            go.transform.localScale = new Vector3(.5f, .5f, .5f);
            go.transform.localPosition = new Vector3(0, 0.8f, 0);
            go.SetActive(false);
            // SignalPing is not required for player as we don't need to display text or anchor to a specific world position.
            // The ping preferences also tell a remote player's signal from a story signal by its lack of SignalPing, so it
            // must be gone before the ping registers.
            Object.DestroyImmediate(go.GetComponent<SignalPing>());
            signalPrototype = go;
        }
        finally
        {
            loadingSignalPrototype = false;
        }
    }

    public IEnumerator AttachPing(INitroxPlayer player)
    {
        yield return EnsureSignalPrototype();
        if (!signalPrototype || !player.PlayerModel)
        {
            yield break;
        }

        GameObject signalBase = Object.Instantiate(signalPrototype, player.PlayerModel.transform, false);
        signalBase.name = $"signal_{player.PlayerName}";
        signalBase.SetActive(true);

        PingInstance ping = signalBase.GetComponent<PingInstance>();
        ping.Initialize();
        ping.SetLabel($"Player {player.PlayerName}");
        ping.pingType = PingType.Signal;
        // ping will be moved to the player list tab
        ping.displayPingInManager = false;

        SetInGamePingColor(player, ping);
    }

    private static void SetInGamePingColor(INitroxPlayer player, PingInstance ping)
    {
        uGUI_Pings pings = Object.FindObjectOfType<uGUI_Pings>();
        if (!pings)
        {
            // Without the HUD's pings there is nothing to colour; the ping keeps the default colour
            return;
        }

        pings.OnColor(ping.Id, player.PlayerSettings.PlayerColor.ToUnity());
    }

    /// <summary>
    ///     Puts the player's colour on their suit and gear. Each texture is read back from the GPU, coloured on a worker
    ///     thread and made again over several frames, at most one main-thread step a frame; the body shows the coloured
    ///     textures together once all are done.
    /// </summary>
    public IEnumerator ApplyPlayerColor(INitroxPlayer player)
    {
        GameObject model = player.PlayerModel;
        List<BodyTextureSwap> swaps = colorSwapManagers.SelectMany(manager => manager.CreateTextureSwaps(player)).ToList();
        Texture2D?[] coloured = new Texture2D?[swaps.Count];
        int pending = swaps.Count;
        // Not in the frame the body is made, which has enough to do
        yield return null;
        for (int i = 0; i < swaps.Count; i++)
        {
            while (texturesInFlight >= MAX_TEXTURES_IN_FLIGHT)
            {
                yield return null;
            }
            int index = i;
            Multiplayer.Main.StartCoroutine(ColorTexture(swaps[index], model, texture =>
            {
                coloured[index] = texture;
                pending--;
            }));
        }
        while (pending > 0)
        {
            yield return null;
        }

        // A player who left while the colours were worked out has no body any more
        if (!model)
        {
            foreach (Texture2D? texture in coloured)
            {
                if (texture)
                {
                    Object.Destroy(texture);
                }
            }
            yield break;
        }
        for (int i = 0; i < swaps.Count; i++)
        {
            if (coloured[i])
            {
                swaps[i].Apply(coloured[i]!);
            }
        }
    }

    private IEnumerator ColorTexture(BodyTextureSwap swap, GameObject model, Action<Texture2D?> done)
    {
        texturesInFlight++;
        Texture2D? source = swap.Source;
        if (!source)
        {
            Log.Warn($"[{nameof(PlayerModelManager)}] {swap.Material.name} has no texture to colour");
            Finish(null, null);
            yield break;
        }
        int width = source!.width;
        int height = source.height;
        Color32[] pixels = RentPixels(width * height);

        while (!TryTakeMainThreadStep())
        {
            yield return null;
        }
        if (!model)
        {
            Finish(pixels, null);
            yield break;
        }
        try
        {
            source.ReadPixelsInto(pixels);
        }
        catch (Exception ex)
        {
            Log.Warn($"[{nameof(PlayerModelManager)}] Could not read {source.name} to colour it: {ex.Message}");
            Finish(pixels, null);
            yield break;
        }

        Task swapping = Task.Run(() => swap.Regions.SwapColors(pixels, width, height));
        while (!swapping.IsCompleted)
        {
            yield return null;
        }
        if (swapping.IsFaulted)
        {
            Log.Warn($"[{nameof(PlayerModelManager)}] Could not colour {source.name}: {swapping.Exception?.GetBaseException().Message}");
            Finish(pixels, null);
            yield break;
        }

        while (!TryTakeMainThreadStep())
        {
            yield return null;
        }
        if (!model)
        {
            Finish(pixels, null);
            yield break;
        }
        Texture2D texture = new(width, height) { name = $"{BodyRenderResources.CLONED_TEXTURE_PREFIX}{source.name}" };
        try
        {
            texture.SetPixels32(pixels);
            // Nothing reads it back: its copy in memory is let go
            texture.Apply(true, true);
        }
        catch (Exception ex)
        {
            Log.Warn($"[{nameof(PlayerModelManager)}] Could not make the coloured {source.name}: {ex.Message}");
            Object.Destroy(texture);
            Finish(pixels, null);
            yield break;
        }
        Finish(pixels, texture);

        void Finish(Color32[]? buffer, Texture2D? result)
        {
            if (buffer != null)
            {
                pixelBuffers[buffer.Length].Push(buffer);
            }
            texturesInFlight--;
            done(result);
        }
    }

    private bool TryTakeMainThreadStep()
    {
        if (lastMainThreadStepFrame == Time.frameCount)
        {
            return false;
        }
        lastMainThreadStepFrame = Time.frameCount;
        return true;
    }

    /// <summary>
    ///     A buffer for a texture's pixels, used again for the next texture of that size: they are large enough that
    ///     making new ones for every body would bring on garbage collections.
    /// </summary>
    private Color32[] RentPixels(int length)
    {
        if (!pixelBuffers.TryGetValue(length, out Stack<Color32[]> buffers))
        {
            pixelBuffers[length] = buffers = new Stack<Color32[]>();
        }
        return buffers.Count > 0 ? buffers.Pop() : new Color32[length];
    }
}
