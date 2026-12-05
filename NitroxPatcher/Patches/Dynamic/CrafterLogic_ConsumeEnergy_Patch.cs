using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     The power cost of starting a craft is paid on the crafting client only (GhostCrafter.Craft is the only caller),
///     so it is reported to whoever simulates the power source.
/// </summary>
public sealed partial class CrafterLogic_ConsumeEnergy_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method(() => CrafterLogic.ConsumeEnergy(default, default));

    public static void Prefix()
    {
        Resolve<BasePowerConsumptionForwarder>().EnterConsumer();
    }

    public static void Finalizer()
    {
        Resolve<BasePowerConsumptionForwarder>().ExitConsumer();
    }
}
