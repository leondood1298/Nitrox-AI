using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using NitroxClient.GameLogic;
using Nitrox.Model.DataStructures;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Prevents chargers from working on remote clients since battery charging is synced directly on charge property modification (<see cref="Battery_charge_set_Patch"/>).
/// This works by postponing charge attempts again and again as long we don't have simulation ownership.
/// </summary>
public sealed partial class Charger_Update_Patch : NitroxPatch, IDynamicPatch
{
    public static readonly MethodInfo TARGET_METHOD = Reflect.Method((Charger t) => t.Update());

    /// <summary>
    ///     Charging only happens on the player simulating the base (see <see cref="CheckSimulation" />), so the base
    ///     power it draws is reported to whoever simulates the power sources.
    /// </summary>
    public static void Prefix(Charger __instance, out bool __state)
    {
        // Same condition as CheckSimulation: the charger's parent is what is simulated.
        __state = Resolve<BasePowerConsumptionForwarder>().EnterConsumerIfSimulated(__instance.transform.parent);
    }

    public static void Finalizer(bool __state)
    {
        if (__state)
        {
            Resolve<BasePowerConsumptionForwarder>().ExitConsumer();
        }
    }

    /*
     * bool flag = false;
     * Charger_Update_Patch.CheckSimulation(this); <--- [INSERTED LINE]
     * if (this.nextChargeAttemptTimer <= 0f)
     * ...
     * this.ToggleChargeSound(flag);
     * becomes
     * Charger_Update_Patch.ToggleChargeSound(this, flag);
     */
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        return new CodeMatcher(instructions).MatchEndForward([
                                                new CodeMatch(OpCodes.Stfld, Reflect.Field((Charger t) => t.nextChargeAttemptTimer)),
                                                new CodeMatch(OpCodes.Ldc_I4_0),
                                                new CodeMatch(OpCodes.Stloc_0),
                                            ])
                                            .Advance(1)
                                            .InsertAndAdvance([
                                                new CodeInstruction(OpCodes.Ldarg_0),
                                                new CodeInstruction(OpCodes.Call, Reflect.Method(() => CheckSimulation(default)))
                                            ])
                                            .MatchStartForward(new CodeMatch(OpCodes.Call, Reflect.Method((Charger t) => t.ToggleChargeSound(default))))
                                            .ThrowIfInvalid($"Could not find the charge sound in {nameof(Charger)}.{nameof(Charger.Update)}")
                                            .SetOperandAndAdvance(Reflect.Method(() => ToggleChargeSound(default, default)))
                                            .InstructionEnumeration();
    }

    public static void CheckSimulation(Charger charger)
    {
        // Only check when attempting to charge
        if (charger.nextChargeAttemptTimer > 0f)
        {
            return;
        }

        // In case we don't locally simulate the SubRoot responsible for this charger, we postpone the next charge attempt
        if (!IsSimulatedHere(charger))
        {
            // 5 seconds is the regular value between two attempts (see Update)
            charger.nextChargeAttemptTimer = 5f;

            // The screen the game's own attempt would have shown for this base's power, without charging
            PowerRelay relay = PowerSource.FindRelay(charger.transform);
            float? relayPower = relay ? relay.GetPower() : (float?)null;
            charger.ToggleUIPowered(ChargerDisplays.ShowsPoweredScreen(GetBatteries(charger), charger.chargeSpeed, DayNightCycle.main.deltaTime, relayPower));
            foreach (KeyValuePair<string, IBattery> entry in charger.batteries)
            {
                IBattery battery = entry.Value;
                if (battery != null && charger.slots.TryGetValue(entry.Key, out Charger.SlotDefinition slotDefinition))
                {
                    charger.UpdateVisuals(slotDefinition, battery.charge / battery.capacity);
                }
            }
        }
    }

    /// <summary>
    ///     Stands in for Charger.ToggleChargeSound at the end of Charger.Update. A game that does not charge never sets
    ///     the game's "charged" flag, so it hums while its screen says the base pays for the charge, as the holder's does.
    /// </summary>
    public static void ToggleChargeSound(Charger charger, bool charging)
    {
        if (!charging && charger.uiPowered && charger.uiPowered.activeSelf && !IsSimulatedHere(charger))
        {
            charging = ChargerDisplays.Hums(true, GetBatteries(charger));
        }
        charger.ToggleChargeSound(charging);
    }

    private static bool IsSimulatedHere(Charger charger)
    {
        return !charger.transform.parent.TryGetNitroxId(out NitroxId parentId) || Resolve<SimulationOwnership>().HasAnyLockType(parentId);
    }

    private static IEnumerable<(float Charge, float Capacity)> GetBatteries(Charger charger)
    {
        return charger.batteries.Values.Where(battery => battery != null).Select(battery => (battery.charge, battery.capacity));
    }
}
