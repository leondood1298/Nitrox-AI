using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using Nitrox.Model.Subnautica.DataStructures.GameLogic;
using Nitrox.Server.Subnautica.Models.GameLogic;
using Nitrox.Server.Subnautica.Models.Serialization;

namespace Nitrox.Test.Server.GameLogic;

[TestClass]
public sealed class GameDataTest
{
    private readonly ServerJsonSerializer serializer = new(NullLogger<ServerJsonSerializer>.Instance);

    [TestMethod]
    public void SaveKeepsTheActiveTeleporters()
    {
        GameData saved = new() { ActiveTeleporters = ["crashedship", "prison"] };

        using MemoryStream output = new();
        serializer.Serialize(output, saved);
        using MemoryStream input = new(output.ToArray());
        GameData loaded = serializer.Deserialize<GameData>(input);

        loaded.ActiveTeleporters.Should().Equal("crashedship", "prison");
    }

    [TestMethod]
    public void AGoalSavedInLowerCase_CountsUnderTheGamesKey()
    {
        // The console's goal command completes a goal under its lower-case key; the game's goal set ignores case
        using MemoryStream input = new(Encoding.UTF8.GetBytes("""{"StoryGoals":{"CompletedGoals":["infection_progress2"]}}"""));

        GameData loaded = serializer.Deserialize<GameData>(input);

        loaded.StoryGoals.CompletedGoals.Contains("Infection_Progress2").Should().BeTrue();
    }

    [TestMethod]
    public void SavedGoals_StillIgnoreCaseAfterASaveAndALoad()
    {
        GameData saved = new() { StoryGoals = new() };
        saved.StoryGoals.CompletedGoals.Add("Goal_Lifepod1");

        using MemoryStream output = new();
        serializer.Serialize(output, saved);
        using MemoryStream input = new(output.ToArray());
        GameData loaded = serializer.Deserialize<GameData>(input);

        loaded.StoryGoals.CompletedGoals.Should().ContainSingle();
        loaded.StoryGoals.CompletedGoals.Add("goal_lifepod1").Should().BeFalse("a goal is complete once, whatever the case of its key");
    }

    [TestMethod]
    public void SaveWithoutTeleportersLoadsWithNoneActive()
    {
        using MemoryStream input = new(Encoding.UTF8.GetBytes("{}"));

        GameData loaded = serializer.Deserialize<GameData>(input);

        loaded.ActiveTeleporters.Should().BeEmpty();
        loaded.CollectedTimeCapsules.Should().BeEmpty();
    }

    [TestMethod]
    public void SaveKeepsTheCollectedTimeCapsulesWithTheirContent()
    {
        GameData saved = new() { CollectedTimeCapsules = [new CollectedTimeCapsule("capsule-a", "Greetings", "We were here", "a.jpg")] };

        using MemoryStream output = new();
        serializer.Serialize(output, saved);
        using MemoryStream input = new(output.ToArray());
        GameData loaded = serializer.Deserialize<GameData>(input);

        CollectedTimeCapsule capsule = loaded.CollectedTimeCapsules.Single();
        capsule.Id.Should().Be("capsule-a");
        capsule.Title.Should().Be("Greetings");
        capsule.Text.Should().Be("We were here");
        capsule.ImageUrl.Should().Be("a.jpg");
    }
}
