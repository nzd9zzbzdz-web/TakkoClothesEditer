using System.Collections.Generic;
using System.Linq;

namespace TakkoClothesEditer.Constants;

#nullable enable

/// <summary>
/// Explains the concepts behind GTA clothing, as opposed to the individual identifiers covered by
/// <see cref="GameTerms"/>.
/// </summary>
/// <remarks>
/// Knowing that <c>uppr</c> means the torso does not tell you what a drawable is, why numbers
/// shift when you delete one, or what the difference between a component and a prop is. The tool
/// assumed all of that throughout, which made it usable only by people who had already learned it
/// somewhere else.
/// </remarks>
public static class Glossary
{
    public sealed record Entry(string Category, string Term, string Explanation);

    /// <summary>
    /// Ordered roughly as a newcomer meets them: the asset types first, then the model, then the
    /// per-item settings that most often go wrong.
    /// </summary>
    private static readonly List<Entry> AllEntries =
    [
        new("Files", ".ydd (drawable)",
            "The 3D model file for one piece of clothing. One .ydd is one item - a jacket, a pair " +
            "of shoes - including all of its level-of-detail versions."),

        new("Files", ".ytd (texture dictionary)",
            "A container holding one texture image. The game only loads textures in this format, " +
            "so PNG, JPG and DDS files you import are converted into .ytd when you build."),

        new("Files", ".ymt (variation metadata)",
            "Generated for you. It tells the game which drawables exist, how many texture " +
            "variants each has, and their settings. You never edit it by hand with this tool."),

        new("Files", ".yld (cloth physics)",
            "Optional physics data that makes part of a garment move - a coat tail, a loose " +
            "skirt. Attached to a drawable, not used on its own."),

        new("Concepts", "Drawable",
            "One wearable item in one slot. A drawable has a number within its slot, and one or " +
            "more texture variants (colourways)."),

        new("Concepts", "Component vs prop",
            "A component replaces part of the body - torso, legs, feet. A prop attaches to a " +
            "bone instead: hats, glasses, watches. They are numbered separately, so a component " +
            "and a prop can both be number 0 without clashing."),

        new("Concepts", "Drawable number",
            "The index the game uses to select an item, unique within its slot and gender. This " +
            "tool assigns numbers automatically and keeps them contiguous from 0, which is why " +
            "deleting an item renumbers everything after it."),

        new("Concepts", "Texture variant",
            "An alternative colour or pattern for the same model, lettered a, b, c and so on. " +
            "The game shows them as colour options for the item."),

        new("Concepts", "Reserved slot",
            "A placeholder that occupies a drawable number without providing a real model. Use " +
            "it to keep the numbers of later items stable when you remove something, so existing " +
            "saved outfits do not shift onto the wrong clothes."),

        new("Concepts", "Addon",
            "One shipped pack. A slot can hold a limited number of drawables, so when you exceed " +
            "it the tool starts a second addon automatically. Each addon becomes its own set of " +
            "generated files."),

        new("Settings", "Has Skin (_r vs _u)",
            "Whether the item's texture is tinted by the ped's skin tone. Turn it on for anything " +
            "showing bare skin - short sleeves, open necklines - so it matches every character. " +
            "Leave it off for fully covering garments. Getting this wrong is the most common " +
            "cause of an item looking right on one character and wrong on another. Skin-aware " +
            "items are named _r with _whi textures; fixed ones are _u with _uni."),

        new("Settings", "High heels",
            "Raises the ped so a heeled shoe rests on the floor rather than sinking into it. If " +
            "shoes look like they are standing in the ground, this is why. Check the result in " +
            "the 3D preview rather than guessing at the number."),

        new("Settings", "Hair scale",
            "Shrinks hair while a hat is worn, so it does not poke through. Only applies to head " +
            "props. Too much makes the head look bald around the hat."),

        new("Settings", "First person file",
            "An alternative model shown when the camera is in first person, usually with the " +
            "sleeves or hood cut back so they do not fill the screen."),

        new("Settings", "Flags",
            "Per-item switches the game reads for situational behaviour - hidden in vehicles, " +
            "counts as armour, used as an automatic helmet. Most items need none of them."),

        new("Projects", "Self-contained vs external",
            "Self-contained copies every model and texture into the project folder, so the " +
            "project can be moved or shared and will not break. External leaves files where they " +
            "are and only records their paths, which saves disk space but breaks if you move or " +
            "delete the originals."),

        new("Projects", "Group vs tag",
            "Both are for your own organisation and neither affects the game. Groups also decide " +
            "the folder layout inside a FiveM build; tags are only for searching."),

        new("Projects", "Optimize",
            "Records that a texture should be resized or recompressed, and applies it when you " +
            "build. Your original files are never modified, so you can change your mind."),
    ];

    public static IReadOnlyList<Entry> Entries => AllEntries;

    /// <summary>Distinct categories, in the order they first appear.</summary>
    public static IReadOnlyList<string> Categories =>
        [.. AllEntries.Select(entry => entry.Category).Distinct()];

    /// <summary>
    /// Case-insensitive search across term, explanation and category. An empty query returns
    /// everything.
    /// </summary>
    public static IReadOnlyList<Entry> Search(string? query)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return AllEntries;
        }

        var trimmed = query.Trim();

        return [.. AllEntries.Where(entry =>
            entry.Term.Contains(trimmed, System.StringComparison.OrdinalIgnoreCase) ||
            entry.Explanation.Contains(trimmed, System.StringComparison.OrdinalIgnoreCase) ||
            entry.Category.Contains(trimmed, System.StringComparison.OrdinalIgnoreCase))];
    }
}
