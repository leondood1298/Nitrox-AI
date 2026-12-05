using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Nitrox.Model.DataStructures;
using NitroxClient.GameLogic;
using NitroxClient.GameLogic.Helper;
using NitroxPatcher.PatternMatching;
using static System.Reflection.Emit.OpCodes;

namespace NitroxPatcher.Patches.Dynamic;

/// <summary>
///     An item a Prawn Suit's claw picks is reported before it goes into storage, as <see cref="Inventory.Pickup" /> does
///     for a hand, naming what it was picked from (see <see cref="ItemSources" />).
/// </summary>
public sealed partial class PickPrefab_AddToContainerAsync_Patch : NitroxPatch, IDynamicPatch
{
    internal static readonly MethodInfo TARGET_METHOD = AccessTools.EnumeratorMoveNext(Reflect.Method((PickPrefab t) => t.AddToContainerAsync(default, default)));

    private static readonly InstructionsPattern pattern = new()
    {
        { Reflect.Method((Pickupable t) => t.Initialize()), "Initialize" }
    };

    /*
     * component.Initialize();
     * ItemMade(pickPrefab, this.container, component);      <------- [INSERTED LINE]
     */
    public static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
    {
        return instructions.InsertAfterMarker(pattern, "Initialize", [
            new CodeInstruction(Ldloc_1),
            new CodeInstruction(Ldarg_0),
            new CodeInstruction(Ldfld, AccessTools.Field(TARGET_METHOD.DeclaringType, "container")),
            new CodeInstruction(Ldloc_3),
            new CodeInstruction(Call, ((Action<PickPrefab, ItemsContainer, Pickupable>)ItemMade).Method)
        ]);
    }

    private static void ItemMade(PickPrefab pickPrefab, ItemsContainer container, Pickupable pickupable)
    {
        if (!InventoryContainerHelper.TryGetOwnerId(container.tr, out NitroxId ownerId))
        {
            return;
        }
        Resolve<ItemSources>().Picking(pickPrefab);
        Resolve<Items>().PickedUp(pickupable.gameObject, pickupable.GetTechType(), ownerId);
    }
}
