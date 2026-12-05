using System;
using System.Collections;
using Nitrox.Model.DataStructures;
using Nitrox.Model.Subnautica.Helper;
using Nitrox.Model.Subnautica.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.MonoBehaviours;
using UnityEngine;

namespace NitroxClient.GameLogic;

/// <summary>
///     The picture of what a Scanner Room camera saw last, which the rooms' screens show. The game takes it only for the
///     player leaving the camera (MapRoomCamera.CaptureScreenAndExitLockedMode), so it is broadcast.
/// </summary>
public sealed class MapRoomCameraPreviews(IPacketSender packetSender)
{
    // Its bytes have to stay below MapRoomCameraPreviewImage.MAX_ENCODED_BYTES or it is dropped
    private const int PREVIEW_JPEG_QUALITY = 55;

    // Unity's LoadImage replaces the texture by one of the picture's size
    private const int DECODE_TEXTURE_PLACEHOLDER_SIZE = 2;

    private MapRoomCameraPreview pendingPreview;

    private bool pendingPreviewPixelsApplied;

    // The picture is sent right after the game took it, before the player leaves the camera
    public IEnumerator BroadcastAfterCapture(IEnumerator captureRoutine, MapRoomCamera camera) =>
        PublishAfterCapturedFrame(captureRoutine, () => BroadcastPreview(camera));

    public void ProcessPreview(MapRoomCameraPreview packet)
    {
        if (!MapRoomCameraPreviewImage.TryValidate(packet.JpegBytes, out int width, out int height))
        {
            return;
        }
        pendingPreview = packet;
        pendingPreviewPixelsApplied = false;
        ShowPending();
    }

    // Called again when a camera spawns or gets its number, as the picture's camera may not have spawned yet
    public void ShowPending()
    {
        if (pendingPreview == null)
        {
            return;
        }
        MapRoomCamera camera = FindCamera(pendingPreview.CameraId);
        RenderTexture renderTexture = FindSharedPreviewTexture(camera);
        if (!pendingPreviewPixelsApplied && renderTexture)
        {
            pendingPreviewPixelsApplied = TryApplyPreviewPixels(renderTexture, pendingPreview.JpegBytes);
            if (!pendingPreviewPixelsApplied)
            {
                pendingPreview = null;
                return;
            }
        }
        if (!pendingPreviewPixelsApplied || !camera)
        {
            return;
        }
        ShowOnScreens(camera);
        pendingPreview = null;
        pendingPreviewPixelsApplied = false;
    }

    // Calls publish once, right after the routine's wait for the end of the frame
    internal static IEnumerator PublishAfterCapturedFrame(IEnumerator routine, Action publish)
    {
        bool published = false;
        while (routine.MoveNext())
        {
            object yielded = routine.Current;
            yield return yielded;
            if (!published && yielded is WaitForEndOfFrame)
            {
                published = true;
                try
                {
                    publish();
                }
                catch (Exception ex)
                {
                    // Must not keep the game's coroutine from returning the player from locked camera mode
                    Log.Error(ex, "Failed to publish Scanner Room camera preview");
                }
            }
        }
    }

    private void BroadcastPreview(MapRoomCamera camera)
    {
        if (!camera || !camera.TryGetNitroxId(out NitroxId cameraId) || !camera.mapRoomRenderTexture)
        {
            return;
        }

        try
        {
            byte[] jpegBytes = CapturePreviewJpeg(camera.mapRoomRenderTexture);
            if (MapRoomCameraPreviewImage.TryValidate(jpegBytes, out int width, out int height))
            {
                packetSender.Send(new MapRoomCameraPreview(cameraId, jpegBytes));
            }
            else
            {
                Log.Warn($"[{nameof(MapRoomCameraPreviews)}] Dropped invalid or oversized local camera preview for {cameraId}");
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex, $"[{nameof(MapRoomCameraPreviews)}] Failed to capture camera preview for {cameraId}");
        }
    }

    private static byte[] CapturePreviewJpeg(RenderTexture source)
    {
        const int SIZE = MapRoomCameraPreviewImage.MAX_DIMENSION;
        RenderTexture temporary = RenderTexture.GetTemporary(SIZE, SIZE, 0, RenderTextureFormat.ARGB32,
            RenderTextureReadWrite.Default);
        RenderTexture previous = RenderTexture.active;
        Texture2D readback = null;
        try
        {
            Graphics.Blit(source, temporary);
            RenderTexture.active = temporary;
            readback = new Texture2D(SIZE, SIZE, TextureFormat.RGB24, mipChain: false);
            readback.ReadPixels(new Rect(0f, 0f, SIZE, SIZE), 0, 0, recalculateMipMaps: false);
            readback.Apply(updateMipmaps: false, makeNoLongerReadable: false);
            return ImageConversion.EncodeToJPG(readback, PREVIEW_JPEG_QUALITY);
        }
        finally
        {
            RenderTexture.active = previous;
            if (readback)
            {
                UnityEngine.Object.Destroy(readback);
            }
            RenderTexture.ReleaseTemporary(temporary);
        }
    }

    private static MapRoomCamera FindCamera(NitroxId cameraId)
    {
        if (NitroxEntity.TryGetObjectFrom(cameraId, out GameObject cameraObject) && cameraObject &&
            cameraObject.TryGetComponent(out MapRoomCamera camera))
        {
            return camera;
        }
        foreach (MapRoomCamera candidate in MapRoomCamera.cameras)
        {
            if (candidate && candidate.TryGetNitroxId(out NitroxId candidateId) && candidateId == cameraId)
            {
                return candidate;
            }
        }
        return null;
    }

    private static RenderTexture FindSharedPreviewTexture(MapRoomCamera camera)
    {
        if (camera && camera.mapRoomRenderTexture)
        {
            return camera.mapRoomRenderTexture;
        }
        foreach (MapRoomCamera candidate in MapRoomCamera.cameras)
        {
            if (candidate && candidate.mapRoomRenderTexture)
            {
                return candidate.mapRoomRenderTexture;
            }
        }
        foreach (MapRoomFunctionality mapRoom in Resources.FindObjectsOfTypeAll<MapRoomFunctionality>())
        {
            if (mapRoom && mapRoom.gameObject.scene.IsValid() && mapRoom.mapRoomRenderTexture)
            {
                return mapRoom.mapRoomRenderTexture;
            }
        }
        return null;
    }

    private static bool TryApplyPreviewPixels(RenderTexture target, byte[] jpegBytes)
    {
        Texture2D decoded = null;
        try
        {
            decoded = new Texture2D(DECODE_TEXTURE_PLACEHOLDER_SIZE, DECODE_TEXTURE_PLACEHOLDER_SIZE, TextureFormat.RGB24, mipChain: false);
            if (!ImageConversion.LoadImage(decoded, jpegBytes, markNonReadable: true) ||
                decoded.width > MapRoomCameraPreviewImage.MAX_DIMENSION ||
                decoded.height > MapRoomCameraPreviewImage.MAX_DIMENSION)
            {
                return false;
            }
            Graphics.Blit(decoded, target);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, $"[{nameof(MapRoomCameraPreviews)}] Failed to apply remote camera preview");
            return false;
        }
        finally
        {
            if (decoded)
            {
                UnityEngine.Object.Destroy(decoded);
            }
        }
    }

    // A screen the local player flies a camera with is left alone: it would cycle on from the picture's camera
    private static void ShowOnScreens(MapRoomCamera camera)
    {
        foreach (MapRoomScreen screen in Resources.FindObjectsOfTypeAll<MapRoomScreen>())
        {
            if (screen && screen.gameObject.scene.IsValid() && !screen.currentCamera)
            {
                screen.OnMapRoomCameraChanged(camera);
            }
        }
    }
}
