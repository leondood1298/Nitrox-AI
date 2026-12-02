using System.Reflection;
using NitroxClient.GameLogic;
using NitroxClient.MonoBehaviours;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
/// Broadcast items being added to containers except for:
/// - planters when they aren't subscribed to item adding 
/// </summary>
public sealed partial class ItemsContainer_NotifyAddItem_Patch : NitroxPatch, IDynamicPatch
{
    private static readonly MethodInfo TARGET_METHOD = Reflect.Method((ItemsContainer t) => t.NotifyAddItem(default));

    public static void Postfix(ItemsContainer __instance, InventoryItem item)
    {
        if (!Multiplayer.Main || !Multiplayer.Main.InitialSyncCompleted || item == null)
        {
            return;
        }

        // A planter's container is broadcast only while the Planter has subscribed to onAddItem: otherwise every client
        // does it itself (Planter.ReplaceItem puts a grown plant in place of its seed so)
        if (__instance.TryGetPlanter(out Planter planter) && !planter.subscribed)
        {
            return;
        }

        Resolve<ItemContainers>().BroadcastItemAdd(item.item, __instance.tr, __instance);
    }
}
