using System.Reflection;
using NitroxClient.GameLogic;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     An item for a full inventory waits until there is room. The server is told at once, or it would lose the item if
///     the player left first.
/// </summary>
public sealed partial class Inventory_AddPending_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((Inventory t) => t.AddPending(default(Pickupable)));

    public static void Postfix(Pickupable pickupable)
    {
        if (EnergyMixin_Select_Patch.Running)
        {
            return;
        }
        Resolve<Items>().Pending(pickupable);
    }
}
