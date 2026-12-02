using NitroxClient.GameLogic.ChatUI;
using NitroxClient.GameLogic.Settings;
using UnityEngine;
using UnityEngine.EventSystems;

namespace NitroxClient.MonoBehaviours.Gui.Chat
{
    public class PlayerChatPinButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private static PlayerChatManager playerChatManager;

        private Vector2 chatSize;
        private Vector4 screenBorder;
        private Vector2 offset;
        private bool drag;
        private Canvas parentCanvas;

        private void Awake()
        {
            playerChatManager = PlayerChatManager.Instance;
            chatSize = transform.parent.parent.GetComponent<RectTransform>().sizeDelta;
            parentCanvas = GetComponentInParent<Canvas>();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            // Use the canvas reference resolution scaled by actual screen aspect ratio
            RectTransform canvasRect = parentCanvas.GetComponent<RectTransform>();
            Vector2 canvasSize = canvasRect.sizeDelta;
            
            offset = GetMouseWorldPosition(canvasSize) - (Vector2)playerChatManager.PlayerChatTransform.localPosition;
            screenBorder = new Vector4(-(canvasSize.x - chatSize.x) / 2f, (canvasSize.x - chatSize.x) / 2f, -(canvasSize.y - chatSize.y) / 2f, (canvasSize.y - chatSize.y) / 2f);

            drag = true;
            PlayerChatInputField.FreezeTime = true;
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            drag = false;
            PlayerChatInputField.FreezeTime = false;
            PlayerChatInputField.ResetTimer();

            Vector3 position = playerChatManager.PlayerChatTransform.localPosition;
            NitroxPrefs.ChatPositionX.Value = position.x;
            NitroxPrefs.ChatPositionY.Value = position.y;
        }

        /// <summary>
        ///     Keeps the whole chat window on a canvas of that size (positions are relative to its centre).
        /// </summary>
        public static Vector2 ClampToCanvas(Vector2 position, Vector2 canvasSize, Vector2 chatSize)
        {
            float halfFreeWidth = Mathf.Max(0f, (canvasSize.x - chatSize.x) / 2f);
            float halfFreeHeight = Mathf.Max(0f, (canvasSize.y - chatSize.y) / 2f);
            return new Vector2(Mathf.Clamp(position.x, -halfFreeWidth, halfFreeWidth), Mathf.Clamp(position.y, -halfFreeHeight, halfFreeHeight));
        }

        private void Update()
        {
            if (drag)
            {
                RectTransform canvasRect = parentCanvas.GetComponent<RectTransform>();
                playerChatManager.PlayerChatTransform.localPosition = GetChatPosition(canvasRect.sizeDelta);
            }
        }

        /// <summary>
        ///     The mouse position relative to the centre of the chat's canvas, which covers the whole screen. No camera is
        ///     needed for that: the one that was Camera.main when the chat was made is gone once the game scene is loaded.
        /// </summary>
        private static Vector2 GetMouseWorldPosition(Vector2 canvasSize)
        {
            Vector3 mouse = UnityEngine.Input.mousePosition;
            return new Vector2((mouse.x / Screen.width - 0.5f) * canvasSize.x, (mouse.y / Screen.height - 0.5f) * canvasSize.y);
        }

        private Vector2 GetChatPosition(Vector2 canvasSize)
        {
            Vector2 position = GetMouseWorldPosition(canvasSize) - offset;
            position.x = Mathf.Clamp(position.x, screenBorder.x, screenBorder.y);
            position.y = Mathf.Clamp(position.y, screenBorder.z, screenBorder.w);
            return position;
        }
    }
}
