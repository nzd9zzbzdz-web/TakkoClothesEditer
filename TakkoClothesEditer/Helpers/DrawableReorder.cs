using System.Collections.Generic;
using System.Linq;
using TakkoClothesEditer.Models.Drawable;

namespace TakkoClothesEditer.Helpers;

/// <summary>
/// Reordering and renumbering of drawables within a component slot.
/// </summary>
/// <remarks>
/// Extracted from the drawable list's drag-and-drop handler so the numbering rule can be tested.
/// The rule is not a UI concern: a drawable's number is its index in the game's variation data,
/// and the set that index must be unique within is every drawable sharing the same
/// (component type, gender, component-or-prop) identity.
/// </remarks>
public static class DrawableReorder
{
    /// <summary>
    /// Identity of the slot a drawable's number must be unique within. Groups are deliberately
    /// not part of this: they are a display and output-folder convenience invented by this tool,
    /// and the game knows nothing about them.
    /// </summary>
    private static (int TypeNumeric, Enums.SexType Sex, bool IsProp) SlotOf(GDrawable drawable) =>
        (drawable.TypeNumeric, drawable.Sex, drawable.IsProp);

    /// <summary>
    /// Returns every drawable occupying the same numbering slot as <paramref name="drawable"/>,
    /// in current number order.
    /// </summary>
    public static List<GDrawable> GetSlotSiblings(IEnumerable<GDrawable> allDrawables, GDrawable drawable)
    {
        var slot = SlotOf(drawable);

        return allDrawables
            .Where(candidate => SlotOf(candidate) == slot)
            .OrderBy(candidate => candidate.Number)
            .ToList();
    }

    /// <summary>
    /// Moves <paramref name="moved"/> to <paramref name="target"/>'s position and renumbers the
    /// whole slot 0..n-1. Returns the slot in its new order, or null when nothing moved.
    /// </summary>
    /// <remarks>
    /// This previously filtered the renumbered set by <c>Group</c> as well, so a slot split across
    /// two groups had each group independently renumbered from zero. Two drawables then shared the
    /// same component index, and in game the later one silently replaced the earlier.
    /// </remarks>
    public static List<GDrawable> MoveWithinSlot(
        IEnumerable<GDrawable> allDrawables,
        GDrawable moved,
        GDrawable target,
        bool insertAfter)
    {
        if (moved == null || target == null || ReferenceEquals(moved, target))
        {
            return null;
        }

        // Callers reject cross-slot drops before reaching here; guard anyway so a future caller
        // cannot quietly corrupt two slots at once.
        if (SlotOf(moved) != SlotOf(target))
        {
            return null;
        }

        var siblings = GetSlotSiblings(allDrawables, moved);

        var oldIndex = siblings.IndexOf(moved);
        var targetIndex = siblings.IndexOf(target);
        if (oldIndex < 0 || targetIndex < 0)
        {
            return null;
        }

        var newIndex = insertAfter ? targetIndex + 1 : targetIndex;
        if (oldIndex < newIndex)
        {
            newIndex--;
        }

        if (oldIndex == newIndex)
        {
            return null;
        }

        siblings.RemoveAt(oldIndex);
        siblings.Insert(newIndex, moved);

        Renumber(siblings);

        return siblings;
    }

    /// <summary>
    /// Assigns sequential numbers 0..n-1 in list order.
    /// </summary>
    public static void Renumber(IReadOnlyList<GDrawable> orderedSlot)
    {
        for (var i = 0; i < orderedSlot.Count; i++)
        {
            orderedSlot[i].Number = i;

            // The Number setter only refreshes the name when the value actually changed, so
            // entries that kept their number still need an explicit refresh.
            orderedSlot[i].SetDrawableName();
        }
    }
}
