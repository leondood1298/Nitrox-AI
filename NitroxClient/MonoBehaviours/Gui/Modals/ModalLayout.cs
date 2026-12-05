using System;

namespace NitroxClient.MonoBehaviours.Gui.Modals;

/// <summary>
///     The vertical layout of a modal window. Button positions are measured from the window's top edge, as the game's quit confirmation anchors them.
/// </summary>
public readonly struct ModalLayout
{
    public const float TOP_PADDING = 30f;
    public const float TEXT_TO_BUTTON_GAP = 20f;

    public const float BUTTON_CENTER_ABOVE_BOTTOM = 50f;

    public float WindowHeight { get; }

    public float TextHeight { get; }

    public float ButtonY { get; }

    public bool TextCut { get; }

    private ModalLayout(float windowHeight, float textHeight, float buttonY, bool textCut)
    {
        WindowHeight = windowHeight;
        TextHeight = textHeight;
        ButtonY = buttonY;
        TextCut = textCut;
    }

    public static ModalLayout Compute(float minimumHeight, float maximumHeight, float preferredTextHeight, float buttonHeight)
    {
        float belowText = TEXT_TO_BUTTON_GAP + buttonHeight / 2f + BUTTON_CENTER_ABOVE_BOTTOM;
        float chrome = TOP_PADDING + belowText;

        float windowHeight = Math.Max(minimumHeight, chrome + Math.Max(0f, preferredTextHeight));
        // The screen wins over the modal's own height, but the buttons always keep their room
        windowHeight = Math.Max(chrome, Math.Min(windowHeight, maximumHeight));

        float textHeight = windowHeight - chrome;
        bool textCut = preferredTextHeight > textHeight + 0.5f;
        return new ModalLayout(windowHeight, textHeight, BUTTON_CENTER_ABOVE_BOTTOM - windowHeight, textCut);
    }
}
