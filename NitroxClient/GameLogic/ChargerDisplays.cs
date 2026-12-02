using System.Collections.Generic;

namespace NitroxClient.GameLogic;

/// <summary>
///     What a charger shows in a game that does not charge it (a player who does not simulate the base).
///     <para>
///     Only the base's holder charges; the others are told the charges. Their charger still has to show what a single
///     player would see for the base's power: the "insufficient power" screen when the base cannot pay for the charge,
///     and the charging hum while it can. Charger.Update decides both from the batteries and the relay, so the same
///     decision is taken here from the same inputs, without charging anything.
///     </para>
/// </summary>
public static class ChargerDisplays
{
    /// <summary>
    ///     Mirrors the screen decision of Charger.Update: the powered screen unless something needs charge and the
    ///     relay has less power than one frame of charging asks for.
    /// </summary>
    /// <param name="batteries">Charge and capacity of each battery in the charger.</param>
    /// <param name="relayPower">The power the charger's relay has, or null when the charger has no relay.</param>
    public static bool ShowsPoweredScreen(IEnumerable<(float Charge, float Capacity)> batteries, float chargeSpeed, float deltaTime, float? relayPower)
    {
        if (relayPower is not { } power)
        {
            // Without a relay the game counts nothing to charge and shows the powered screen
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

    /// <summary>
    ///     The game plays the charging hum while it charges: something below capacity and the powered screen shown.
    /// </summary>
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
