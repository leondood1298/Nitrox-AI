using NitroxClient.GameLogic.PlayerLogic;
using UnityEngine;

namespace Nitrox.Test.Client.GameLogic.PlayerLogic;

[TestClass]
public sealed class RemoteBodyPlacementTest
{
    /// <summary>
    ///     A quarter turn to the right about the vertical axis; Quaternion.Euler is native to Unity and cannot run here.
    /// </summary>
    private static readonly Quaternion facingEast = new(0, 0.70710678f, 0, 0.70710678f);

    [TestMethod]
    public void PlayerInOpenWaterStandsWhereTheServerKeepsThem()
    {
        Quaternion facing = facingEast;

        (Vector3 position, Quaternion rotation) = RemoteBodyPlacement.Place(new Vector3(10, -5, 20), facing, false, Vector3.zero, Quaternion.identity);

        position.Should().Be(new Vector3(10, -5, 20));
        rotation.Should().Be(facing);
    }

    [TestMethod]
    public void PlayerInATurnedCyclopsStandsInItWhereverItWent()
    {
        Quaternion cyclopsFacingEast = facingEast;

        (Vector3 position, Quaternion rotation) = RemoteBodyPlacement.Place(new Vector3(0, 0, 2), Quaternion.identity, true, new Vector3(100, -20, 100), cyclopsFacingEast);

        (position - new Vector3(102, -20, 100)).magnitude.Should().BeLessThan(0.001f);
        Quaternion.Angle(rotation, cyclopsFacingEast).Should().BeLessThan(0.01f);
    }

    [TestMethod]
    public void PlayerInATurnedBaseFacesTheWayTheyLastLooked()
    {
        // The server keeps the player's rotation under the base as the world's turned back by the base's.
        Quaternion baseFacingEast = facingEast;
        Quaternion lookingAlongTheBase = Quaternion.identity;

        (Vector3 position, Quaternion rotation) = RemoteBodyPlacement.Place(new Vector3(0, 0, 1), lookingAlongTheBase, true, new Vector3(5, 5, 5), baseFacingEast);

        (position - new Vector3(6, 5, 5)).magnitude.Should().BeLessThan(0.001f);
        Quaternion.Angle(rotation, facingEast).Should().BeLessThan(0.01f);
    }
}
