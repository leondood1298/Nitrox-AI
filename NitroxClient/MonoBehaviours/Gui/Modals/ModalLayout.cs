using System;

namespace NitroxClient.MonoBehaviours.Gui.Modals;

/// <summary>
///     The vertical layout of a modal window: text at the top, the buttons below it, the window as tall as both need.
/// </summary>
/// <remarks>
///     Distances are in the window's own units. Button positions are measured from the window's top edge, the way the game's
///     quit confirmation, which every modal is cloned from, anchors its buttons.
/// </remarks>
public readonly struct ModalLayout
{
    public const float TOP_PADDING = 30f;
    public const float TEXT_TO_BUTTON_GAP = 20f;

    /// <summary>
    ///     Where the game's quit confirmation keeps the centre of its buttons, above its bottom edge.
    /// </summary>
    public const float BUTTON_CENTER_ABOVE_BOTTOM = 50f;

    public float WindowHeight { get; }

    /// <summary>
    ///     Height of the text area, which starts <see cref="TOP_PADDING" /> below the window's top edge.
    /// </summary>
    public float TextHeight { get; }

    /// <summary>
    ///     Vertical anchored position of the buttons' centre, measured from the window's top edge (negative is down).
    /// </summary>
    public float ButtonY { get; }

    /// <summary>
    ///     The text needs more room than the screen allows and is cut short.
    /// </summary>
    public bool TextCut { get; }

    private ModalLayout(float windowHeight, float textHeight, float buttonY, bool textCut)
    {
        WindowHeight = windowHeight;
        TextHeight = textHeight;
        ButtonY = buttonY;
        TextCut = textCut;
    }

    /// <param name="minimumHeight">The modal's own height, kept for short texts so that small dialogs look as they always did.</param>
    /// <param name="maximumHeight">The most the screen can show; a taller window would push its buttons off screen.</param>
    /// <param name="preferredTextHeight">The height the wrapped text needs at the text area's width.</param>
    /// <param name="buttonHeight">Height of the buttons.</param>
    public static ModalLayout Compute(float minimumHeight, float maximumHeight, float preferredTextHeight, float buttonHeight)
    {
        float belowText = TEXT_TO_BUTTON_GAP + buttonHeight / 2f + BUTTON_CENTER_ABOVE_BOTTOM;
        float chrome = TOP_PADDING + belowText;

        float windowHeight = Math.Max(minimumHeight, chrome + Math.Max(0f, preferredTextHeight));
        // The screen wins over the modal's own height, but the buttons always keep their room
        windowHeight = Math.Max(chrome, Math.Min(windowHeight, maximumHeight));

        float textHeight = windowHeight - chrome;
        // Half a unit of slack: text measured at exactly the available height still fits
        bool textCut = preferredTextHeight > textHeight + 0.5f;
        return new ModalLayout(windowHeight, textHeight, BUTTON_CENTER_ABOVE_BOTTOM - windowHeight, textCut);
    }
}
