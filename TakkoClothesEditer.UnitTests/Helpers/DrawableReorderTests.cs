using System.Collections.ObjectModel;
using TakkoClothesEditer.Helpers;
using TakkoClothesEditer.Models.Drawable;
using TakkoClothesEditer.Models.Texture;
using static TakkoClothesEditer.Enums;

namespace TakkoClothesEditer.UnitTests.Helpers;

public class DrawableReorderTests
{
    [Fact]
    public void MoveWithinSlot_RenumbersAcrossGroups_SoIndicesStayUnique()
    {
        // The defect this pins: reordering used to renumber only the drawables sharing the
        // dragged item's Group. A component slot split across two groups therefore had each
        // group renumbered from zero independently, producing two drawables with the same
        // component index - in game, the later one silently replaced the earlier.
        var shirts = new[]
        {
            MakeDrawable(type: 3, number: 0, group: "shirts"),
            MakeDrawable(type: 3, number: 1, group: "shirts"),
        };
        var jackets = new[]
        {
            MakeDrawable(type: 3, number: 2, group: "jackets"),
            MakeDrawable(type: 3, number: 3, group: "jackets"),
        };

        var all = shirts.Concat(jackets).ToList();

        // Reorder entirely within the "jackets" group.
        DrawableReorder.MoveWithinSlot(all, moved: jackets[1], target: jackets[0], insertAfter: false);

        var numbers = all.Select(d => d.Number).OrderBy(n => n).ToList();
        Assert.Equal([0, 1, 2, 3], numbers);
        Assert.Equal(numbers.Count, numbers.Distinct().Count());
    }

    [Fact]
    public void MoveWithinSlot_MovingDownPlacesItemAtTargetPosition()
    {
        var slot = BuildSlot(4);

        DrawableReorder.MoveWithinSlot(slot, moved: slot[0], target: slot[2], insertAfter: false);

        // a b c d  ->  move a before c  ->  b c a d is wrong; the item lands *at* c's index,
        // which after removing a is index 1, so the expected order is b, a, c, d.
        Assert.Equal(["b", "a", "c", "d"], OrderByNumber(slot));
    }

    [Fact]
    public void MoveWithinSlot_InsertAfterPlacesItemBelowTarget()
    {
        var slot = BuildSlot(4);

        DrawableReorder.MoveWithinSlot(slot, moved: slot[0], target: slot[2], insertAfter: true);

        Assert.Equal(["b", "c", "a", "d"], OrderByNumber(slot));
    }

    [Fact]
    public void MoveWithinSlot_MovingUpPlacesItemAtTargetPosition()
    {
        var slot = BuildSlot(4);

        DrawableReorder.MoveWithinSlot(slot, moved: slot[3], target: slot[1], insertAfter: false);

        Assert.Equal(["a", "d", "b", "c"], OrderByNumber(slot));
    }

    [Fact]
    public void MoveWithinSlot_LeavesOtherSlotsUntouched()
    {
        var shirts = BuildSlot(3, type: 3);
        var shoes = BuildSlot(3, type: 6, tagPrefix: "shoe");
        var all = shirts.Concat(shoes).ToList();

        DrawableReorder.MoveWithinSlot(all, moved: shirts[0], target: shirts[2], insertAfter: true);

        Assert.Equal([0, 1, 2], shoes.Select(d => d.Number).ToList());
    }

    [Fact]
    public void MoveWithinSlot_IgnoresCrossSlotMoves()
    {
        var shirt = MakeDrawable(type: 3, number: 0);
        var shoe = MakeDrawable(type: 6, number: 0);

        var result = DrawableReorder.MoveWithinSlot([shirt, shoe], moved: shirt, target: shoe, insertAfter: false);

        Assert.Null(result);
        Assert.Equal(0, shirt.Number);
        Assert.Equal(0, shoe.Number);
    }

    [Fact]
    public void MoveWithinSlot_IgnoresNoOpMove()
    {
        var slot = BuildSlot(3);

        Assert.Null(DrawableReorder.MoveWithinSlot(slot, moved: slot[1], target: slot[1], insertAfter: false));

        // Dropping just above the next item is the same position it already occupies.
        Assert.Null(DrawableReorder.MoveWithinSlot(slot, moved: slot[1], target: slot[2], insertAfter: false));
    }

    [Fact]
    public void MoveWithinSlot_SeparatesGendersIntoDifferentSlots()
    {
        // Male and female share a component type but are independent numbering spaces.
        var male = MakeDrawable(type: 3, number: 0, sex: SexType.male);
        var female = MakeDrawable(type: 3, number: 0, sex: SexType.female);

        var result = DrawableReorder.MoveWithinSlot([male, female], moved: male, target: female, insertAfter: false);

        Assert.Null(result);
    }

    [Fact]
    public void MoveWithinSlot_SeparatesPropsFromComponents()
    {
        var component = MakeDrawable(type: 0, number: 0, isProp: false);
        var prop = MakeDrawable(type: 0, number: 0, isProp: true);

        var result = DrawableReorder.MoveWithinSlot([component, prop], moved: component, target: prop, insertAfter: false);

        Assert.Null(result);
    }

    [Fact]
    public void Renumber_RefreshesNamesEvenWhenNumberIsUnchanged()
    {
        var drawable = MakeDrawable(type: 3, number: 0, hasSkin: false);
        drawable.HasSkin = true;

        DrawableReorder.Renumber([drawable]);

        Assert.Equal("uppr_000_r", drawable.Name);
    }

    private static List<GDrawable> BuildSlot(int count, int type = 3, string tagPrefix = null)
    {
        return Enumerable.Range(0, count)
            .Select(i => MakeDrawable(type: type, number: i, tag: tagPrefix ?? ((char)('a' + i)).ToString()))
            .ToList();
    }

    private static List<string> OrderByNumber(IEnumerable<GDrawable> drawables)
    {
        return drawables.OrderBy(d => d.Number).Select(d => d.DisplayName).ToList();
    }

    private static GDrawable MakeDrawable(
        int type,
        int number,
        string group = null,
        SexType sex = SexType.male,
        bool isProp = false,
        bool hasSkin = false,
        string tag = null)
    {
        // A non-existent path keeps the background .ydd loader from doing any work; none of the
        // numbering logic touches the file.
        var drawable = new GDrawable(
            Guid.NewGuid(),
            Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.ydd"),
            sex,
            isProp,
            type,
            number,
            hasSkin,
            [])
        {
            Group = group,
        };

        // DisplayName is unused by the reorder logic, so it doubles as a readable identity in
        // assertions about ordering.
        drawable.DisplayName = tag ?? number.ToString();
        return drawable;
    }
}
