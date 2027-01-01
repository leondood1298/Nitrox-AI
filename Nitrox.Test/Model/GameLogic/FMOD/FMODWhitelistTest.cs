using Nitrox.Model;
using Nitrox.Model.GameLogic.FMOD;

namespace Nitrox.Test.Model.GameLogic.FMOD;

/// <summary>
///     The sound whitelist's choices that the code relies on. Radii come from the game's banks (the events' maximum
///     distance, read through the game's own fmodstudio.dll), except where noted.
/// </summary>
[TestClass]
public sealed class FMODWhitelistTest
{
    [TestMethod]
    public void PathsAreFoundWhateverTheirCaseAsFmodFindsThem()
    {
        using FMODWhitelist whitelist = FMODWhitelist.Load(GameInfo.Subnautica);
        // The banks spell it "Pain_no_tank_light"; the game's emitter plays it in lower case
        whitelist.TryGetSoundData("event:/player/pain_no_tank_light", out SoundData data).Should().BeTrue();
        data.Radius.Should().Be(20f);
        whitelist.TryGetSoundData("EVENT:/SUB/EXO/HOOK_SHOOT", out _).Should().BeTrue();
    }

    [TestMethod]
    [DataRow("event:/sub/seamoth/torpedo_fire")]
    [DataRow("event:/sub_module/fabricator/build")]
    [DataRow("event:/sub_module/fabricator/build_long_loop")]
    [DataRow("event:/sub/base/seamoth_dock")]
    [DataRow("event:/sub/exo/dock_exo_moonpool")]
    [DataRow("event:/sub/seamoth/dock")]
    [DataRow("event:/sub/rocket/stage_build")]
    [DataRow("event:/sub/rocket/rocket_finished")]
    // BuilderTool.LateUpdate plays it on the copy of the builder in another player's hand (RemotePlayerToolLook feeds
    // it what is being built), and stops it with the beams
    [DataRow("event:/tools/builder/loop")]
    public void SoundsEveryGamePlaysForItselfAreNotSent(string path)
    {
        using FMODWhitelist whitelist = FMODWhitelist.Load(GameInfo.Subnautica);
        whitelist.TryGetSoundData(path, out SoundData data).Should().BeTrue(path);
        data.IsWhitelisted.Should().BeFalse($"{path} is played by every game for a synced cause; sending it as well doubles it");
        data.Radius.Should().BeGreaterThan(0f, "a game fades it by the distance to the cause");
    }
}
