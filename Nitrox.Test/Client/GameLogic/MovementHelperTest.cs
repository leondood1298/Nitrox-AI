using NitroxClient.GameLogic;
using UnityEngine;

namespace Nitrox.Test.Client.GameLogic;

[TestClass]
public sealed class MovementHelperTest
{
    private const float PHYSICS_STEP = 0.02f;
    private const float SWIM_SPEED = 6f;

    [TestMethod]
    [DataRow(1, 1, DisplayName = "50 packets a second")]
    [DataRow(2, 3, DisplayName = "20 packets a second")]
    [DataRow(5, 5, DisplayName = "10 packets a second")]
    [DataRow(1, 4, DisplayName = "Uneven packets")]
    public void BodyFollowsSwimmer(int stepsAfterEvenPacket, int stepsAfterOddPacket)
    {
        float swimmer = 0f;
        float body = 0f;
        float correctionTime = 0f;
        int steps = 1;

        for (int packet = 0; packet < 200; packet++)
        {
            correctionTime = MovementHelper.GetCorrectionTime(correctionTime, steps * PHYSICS_STEP, PHYSICS_STEP);
            float velocity = MovementHelper.GetCorrectedVelocity(new Vector3(swimmer, 0f, 0f), Vector3.zero, new Vector3(body, 0f, 0f), correctionTime).x;

            steps = packet % 2 == 0 ? stepsAfterEvenPacket : stepsAfterOddPacket;
            body += velocity * steps * PHYSICS_STEP;
            swimmer += SWIM_SPEED * steps * PHYSICS_STEP;

            Math.Abs(swimmer - body).Should().BeLessThan(SWIM_SPEED * MovementHelper.MAX_CORRECTION_TIME);
        }
    }
}
