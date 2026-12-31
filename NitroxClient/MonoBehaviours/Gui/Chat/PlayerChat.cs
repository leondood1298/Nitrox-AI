using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Nitrox.Model.Packets;
using NitroxClient.Communication.Abstract;
using NitroxClient.GameLogic.ChatUI;
using NitroxClient.GameLogic.Settings;
using NitroxClient.Unity.Helper;
using UnityEngine;
using UnityEngine.UI;

namespace NitroxClient.MonoBehaviours.Gui.Chat
{
    public class PlayerChat : uGUI_InputGroup
    {
        private const int LINE_CHAR_LIMIT = 255;
        private const int MESSAGES_LIMIT = 64;

        // So one entry does not grow past what the UI can draw
        private const int LINES_PER_ENTRY_LIMIT = 20;

        private const float TOGGLED_TRANSPARENCY = 0.4f;

        private static readonly Queue<ChatLogEntry> entries = [];
        private Image[] backgroundImages;
        private CanvasGroup canvasGroup;
        private Coroutine? fadeCoroutine;
        private InputField inputField = null!;
        private Text backgroundText = null!;
        private GameObject logEntryPrefab;
        private string lastInputText = "";

        private bool transparent;

        public static bool IsReady { get; private set; }

        public string InputText
        {
            get => inputField.text;
            set
            {
                inputField.text = value;
                inputField.caretPosition = value.Length;
            }
        }

        public string AutoCompleteText
        {
            get => backgroundText.text;
            set
            {
                if (value.Length <= inputField.text.Length)
                {
                    value = "";
                }
                backgroundText.text = value;
            }
        }

        public override void Update()
        {
            base.Update();
            if (!focused)
            {
                return;
            }
            if (string.IsNullOrWhiteSpace(InputText))
            {
                AutoCompleteText = "";
                return;
            }
            bool hasInputChanged = InputText != lastInputText;
            lastInputText = InputText;

            // Handle command auto complete.
            if (InputText[0] == PlayerChatManager.SERVER_COMMAND_PREFIX)
            {
                // Auto complete command names.
                if (hasInputChanged && Regex.IsMatch(InputText, @"^/\w+$"))
                {
                    string commandName = InputText.Substring(1);
                    this.Resolve<IPacketSender>().Send(new TextAutoComplete(commandName, TextAutoComplete.AutoCompleteContext.COMMAND_NAME));
                }
                if (!string.IsNullOrWhiteSpace(AutoCompleteText))
                {
                    if (UnityEngine.Input.GetKeyDown(KeyCode.Tab) || (UnityEngine.Input.GetKeyDown(KeyCode.RightArrow) && inputField.caretPosition == InputText.Length))
                    {
                        InputText = AutoCompleteText;
                        AutoCompleteText = "";
                    }
                }
            }
        }

        public IEnumerator SetupChatComponents()
        {
            canvasGroup = GetComponent<CanvasGroup>();

            logEntryPrefab = GameObject.Find("ChatLogEntryPrefab");
            logEntryPrefab.AddComponent<PlayerChatLogItem>();
            logEntryPrefab.SetActive(false);

            GetComponentsInChildren<Button>()[0].onClick.AddListener(ToggleBackgroundTransparency);
            GetComponentsInChildren<Button>()[1].gameObject.AddComponent<PlayerChatPinButton>();

            inputField = GetComponentInChildren<InputField>();
            backgroundText = Instantiate(inputField.textComponent, inputField.textComponent.transform.parent);
            backgroundText.color = Color.gray;
            inputField.onValidateInput = OnValidateInput;
            inputField.gameObject.AddComponent<PlayerChatInputField>().InputField = inputField;
            inputField.GetComponentInChildren<Button>().onClick.AddListener(PlayerChatManager.Instance.SendMessage);

            // We pick any image that's inside the chat component to have all of their opacity lowered
            backgroundImages = transform.GetComponentsInChildren<Image>();
            RestoreSavedLayout();

            yield return Yielders.WaitForEndOfFrame; //Needed so Select() works on initialization
            IsReady = true;
        }

        private char OnValidateInput(string text, int charIndex, char addedChar) =>
            addedChar switch
            {
                '\t' => '\0', // Ignore tab key. It's used for auto complete.
                _ => addedChar
            };

        public IEnumerator WriteLogEntry(string playerName, string message, Color color, bool isServer)
        {
            // TODO: in the future, reuse the last message as the new message to avoid the cost of Instantiate
            if (entries.Count == MESSAGES_LIMIT)
            {
                Destroy(entries.Dequeue().EntryObject);
                yield return null; // Skips one frame to ensure the object is destroyed
            }

            message = SanitizeMessage(message);
            ChatLogEntry chatLogEntry;
            GameObject chatLogEntryObject;
            // The server and a player are never the same sender, whatever name the player chose
            if (entries.Count != 0 && entries.Last().PlayerName == playerName && entries.Last().IsServer == isServer &&
                entries.Last().LineCount < LINES_PER_ENTRY_LIMIT)
            {
                chatLogEntry = entries.Last();
                chatLogEntry.MessageText += $"{Environment.NewLine}{message}";
                chatLogEntry.LineCount++;
                chatLogEntry.UpdateTime();
                chatLogEntryObject = chatLogEntry.EntryObject;
            }
            else
            {
                chatLogEntry = new ChatLogEntry(playerName, message, color, isServer);
                chatLogEntryObject = Instantiate(logEntryPrefab, logEntryPrefab.transform.parent, false);
                chatLogEntry.EntryObject = chatLogEntryObject;
                entries.Enqueue(chatLogEntry);
            }

            chatLogEntryObject.GetComponent<PlayerChatLogItem>().ApplyOnPrefab(chatLogEntry);
        }

        public void Show()
        {
            PlayerChatInputField.ResetTimer();
            // Stop any existing fade to prevent race condition
            if (fadeCoroutine != null)
            {
                StopCoroutine(fadeCoroutine);
            }
            fadeCoroutine = StartCoroutine(ToggleChatFade(true));
        }

        public void Hide()
        {
            // Stop any existing fade to prevent race condition
            if (fadeCoroutine != null)
            {
                StopCoroutine(fadeCoroutine);
            }
            fadeCoroutine = StartCoroutine(ToggleChatFade(false));
        }

        public void Select()
        {
            base.Select(true);
            inputField.Select();
            inputField.ActivateInputField();
        }

        private static string SanitizeMessage(string message)
        {
            message = (message ?? string.Empty).Trim().TrimEnd('\n').Trim();
            return message.Length < LINE_CHAR_LIMIT ? message : message.Substring(0, LINE_CHAR_LIMIT);
        }

        private void ToggleBackgroundTransparency()
        {
            SetTransparency(!transparent, 0.5f);
            NitroxPrefs.ChatTransparent.Value = transparent;
        }

        private void SetTransparency(bool isTransparent, float fadeDuration)
        {
            transparent = isTransparent;
            float alpha = transparent ? TOGGLED_TRANSPARENCY : 1f;
            foreach (Image backgroundImage in backgroundImages)
            {
                backgroundImage.CrossFadeAlpha(alpha, fadeDuration, false);
            }
        }

        // Kept inside the screen in case the resolution changed since
        private void RestoreSavedLayout()
        {
            SetTransparency(NitroxPrefs.ChatTransparent.Value, 0f);

            float x = NitroxPrefs.ChatPositionX.Value;
            float y = NitroxPrefs.ChatPositionY.Value;
            if (float.IsNaN(x) || float.IsNaN(y))
            {
                return;
            }
            Canvas canvas = GetComponentInParent<Canvas>();
            if (!canvas)
            {
                return;
            }
            Vector2 canvasSize = canvas.GetComponent<RectTransform>().sizeDelta;
            Vector2 chatSize = GetComponent<RectTransform>().sizeDelta;
            transform.localPosition = PlayerChatPinButton.ClampToCanvas(new Vector2(x, y), canvasSize, chatSize);
        }

        private IEnumerator ToggleChatFade(bool fadeIn)
        {
            if (fadeIn)
            {
                while (canvasGroup.alpha < 1f)
                {
                    canvasGroup.alpha += 0.01f;
                    yield return null;
                }
            }
            else
            {
                while (canvasGroup.alpha > 0f)
                {
                    canvasGroup.alpha -= 0.01f;
                    yield return null;
                }
            }
        }
    }
}
