using System.Collections.Generic;

namespace NitroxClient.GameLogic;

/// <summary>
///     The screen and hum of a charger on a client that does not simulate the base, decided from the same inputs as
///     Charger.Update without charging anything.
/// </summary>
public static class ChargerDisplays
{
    public static bool ShowsPoweredScreen(IEnumerable<(float Charge, float Capacity)> batteries, float chargeSpeed, float deltaTime, float? relayPower)
    {
        if (relayPower is not { } power)
        {
            return true;
        }
        int toCharge = 0;
        float wanted = 0f;
        foreach ((float charge, float capacity) in batteries)
        {
            if (charge >= capacity)
            {
                continue;
            }
            toCharge++;
            float step = deltaTime * chargeSpeed * capacity;
            if (charge + step > capacity)
            {
                step = capacity - charge;
            }
            wanted += step;
        }
        if (toCharge == 0)
        {
            return true;
        }
        return wanted > 0f && power > wanted;
    }

    public static bool Hums(bool poweredScreenShown, IEnumerable<(float Charge, float Capacity)> batteries)
    {
        if (!poweredScreenShown)
        {
            return false;
        }
        foreach ((float charge, float capacity) in batteries)
        {
            if (charge < capacity)
            {
                return true;
            }
        }
        return false;
    }
}
