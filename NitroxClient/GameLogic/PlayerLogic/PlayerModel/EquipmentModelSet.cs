using System.Collections.Generic;

namespace NitroxClient.GameLogic.PlayerLogic.PlayerModel;

/// <summary>
///     Which worn-equipment models are shown, decided as <c>Player.EquipmentChanged</c> does from <c>Player.equipmentModels</c>:
///     the models of the item in each slot, or the slot's default model when none of them is.
/// </summary>
public sealed class EquipmentModelSet<T> where T : class
{
    private readonly List<Slot> slots = [];

    public void AddSlot(string slotName, IReadOnlyList<KeyValuePair<TechType, T?>> models, T? defaultModel)
    {
        slots.Add(new Slot(slotName, models, defaultModel));
    }

    /// <param name="hiddenSlots">Slots hidden for now, as the game does for the gloves while the infection is revealed.</param>
    public List<KeyValuePair<T, bool>> GetVisibility(IReadOnlyDictionary<string, TechType> equipped, ICollection<string> hiddenSlots)
    {
        List<KeyValuePair<T, bool>> visibility = [];
        foreach (Slot slot in slots)
        {
            bool hidden = hiddenSlots.Contains(slot.Name);
            TechType inSlot = equipped.TryGetValue(slot.Name, out TechType techType) ? techType : TechType.None;
            bool anyShown = false;
            foreach (KeyValuePair<TechType, T?> model in slot.Models)
            {
                bool shown = !hidden && model.Key == inSlot;
                anyShown |= shown;
                if (model.Value != null)
                {
                    visibility.Add(new KeyValuePair<T, bool>(model.Value, shown));
                }
            }
            if (slot.DefaultModel != null)
            {
                visibility.Add(new KeyValuePair<T, bool>(slot.DefaultModel, !anyShown));
            }
        }
        return visibility;
    }

    private sealed record Slot(string Name, IReadOnlyList<KeyValuePair<TechType, T?>> Models, T? DefaultModel);
}
