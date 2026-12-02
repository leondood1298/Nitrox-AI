using NitroxClient.MonoBehaviours.Gui.Modals;

namespace Nitrox.Test.Client.MonoBehaviours.Gui.Modals;

[TestClass]
public sealed class ModalLayoutTest
{
    private const float DEFAULT_HEIGHT = 195f;
    private const float BUTTON_HEIGHT = 68f;
    private const float LINE_HEIGHT = 43f;
    private const float SCREEN_HEIGHT = 1000f;

    [TestMethod]
    public void AShortTextKeepsTheModalsOwnHeightAndButtonPlace()
    {
        ModalLayout layout = ModalLayout.Compute(DEFAULT_HEIGHT, SCREEN_HEIGHT, LINE_HEIGHT, BUTTON_HEIGHT);

        layout.WindowHeight.Should().Be(DEFAULT_HEIGHT);
        layout.ButtonY.Should().Be(50f - DEFAULT_HEIGHT);
        layout.TextCut.Should().BeFalse();
    }

    [TestMethod]
    public void TheHardcoreDeathTextGrowsTheWindowSoTheTextStaysAboveTheButton()
    {
        // Title plus a reason wrapped over three lines, as in the picture of the faulty dialog
        float textHeight = 4 * LINE_HEIGHT;

        ModalLayout layout = ModalLayout.Compute(DEFAULT_HEIGHT, SCREEN_HEIGHT, textHeight, BUTTON_HEIGHT);

        layout.WindowHeight.Should().BeGreaterThan(DEFAULT_HEIGHT);
        layout.TextHeight.Should().BeGreaterThanOrEqualTo(textHeight);
        layout.TextCut.Should().BeFalse();
        TextBottom(layout).Should().BeLessThanOrEqualTo(ButtonTop(layout));
        ButtonBottom(layout).Should().BeLessThanOrEqualTo(layout.WindowHeight);
    }

    [TestMethod]
    public void ATextTallerThanTheScreenIsCutAndTheWindowStaysOnScreen()
    {
        ModalLayout layout = ModalLayout.Compute(DEFAULT_HEIGHT, SCREEN_HEIGHT, 100 * LINE_HEIGHT, BUTTON_HEIGHT);

        layout.WindowHeight.Should().Be(SCREEN_HEIGHT);
        layout.TextCut.Should().BeTrue();
        TextBottom(layout).Should().BeLessThanOrEqualTo(ButtonTop(layout));
        ButtonBottom(layout).Should().BeLessThanOrEqualTo(layout.WindowHeight);
    }

    [TestMethod]
    public void AScreenLowerThanTheModalsOwnHeightShrinksTheWindow()
    {
        ModalLayout layout = ModalLayout.Compute(400f, 300f, LINE_HEIGHT, BUTTON_HEIGHT);

        layout.WindowHeight.Should().Be(300f);
        layout.ButtonY.Should().Be(50f - 300f);
    }

    [TestMethod]
    public void TheButtonsKeepTheirRoomOnAScreenTooSmallForAnyText()
    {
        ModalLayout layout = ModalLayout.Compute(DEFAULT_HEIGHT, 50f, LINE_HEIGHT, BUTTON_HEIGHT);

        layout.TextHeight.Should().Be(0f);
        layout.TextCut.Should().BeTrue();
        ButtonBottom(layout).Should().BeLessThanOrEqualTo(layout.WindowHeight);
    }

    [TestMethod]
    public void ATextOfExactlyTheAvailableHeightIsNotCut()
    {
        ModalLayout tallest = ModalLayout.Compute(DEFAULT_HEIGHT, SCREEN_HEIGHT, 10_000f, BUTTON_HEIGHT);

        ModalLayout layout = ModalLayout.Compute(DEFAULT_HEIGHT, SCREEN_HEIGHT, tallest.TextHeight, BUTTON_HEIGHT);

        layout.TextCut.Should().BeFalse();
    }

    private static float TextBottom(ModalLayout layout) => ModalLayout.TOP_PADDING + layout.TextHeight;

    private static float ButtonTop(ModalLayout layout) => -layout.ButtonY - BUTTON_HEIGHT / 2f;

    private static float ButtonBottom(ModalLayout layout) => -layout.ButtonY + BUTTON_HEIGHT / 2f;
}
