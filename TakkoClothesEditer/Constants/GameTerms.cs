using System.Collections.Generic;

namespace TakkoClothesEditer.Constants;

#nullable enable

/// <summary>
/// Plain-language labels and explanations for the GTA clothing vocabulary.
/// </summary>
/// <remarks>
/// <para>
/// The component and prop slots, the flags and the render flags are all surfaced to the user as
/// the raw identifiers the game uses - <c>uppr</c>, <c>jbib</c>, <c>berd</c>, <c>p_ph_l_hand</c>,
/// <c>USE_PHYSICS_HAT_2</c>. Those are meaningful to someone who already knows GTA clothing
/// modding and opaque to everyone else, and they are the single biggest barrier for a newcomer.
/// </para>
/// <para>
/// This is display metadata only. The raw identifier remains the value everywhere: it is parsed
/// back out of file names during import, round-tripped through <c>Enum.Parse</c> when a drawable's
/// type is changed, and written into the generated resource. Labels must never become the value.
/// </para>
/// </remarks>
public static class GameTerms
{
    /// <summary>A human-readable name and a one-line explanation for a raw game identifier.</summary>
    public readonly record struct Term(string Label, string Description);

    /// <summary>
    /// Component slots. The numbering is fixed by the game; the descriptions describe what each
    /// slot actually holds on a freemode ped, which is not always what its name suggests.
    /// </summary>
    private static readonly Dictionary<string, Term> ComponentTerms = new()
    {
        ["head"] = new("Head", "The ped's head. Rarely replaced by clothing packs."),
        ["berd"] = new("Mask / Face", "Masks, balaclavas, scarves and anything covering the face."),
        ["hair"] = new("Hair", "Hairstyles. Often paired with a hat that shrinks it."),
        ["uppr"] = new("Torso / Arms", "The upper body and arms layer. Controls sleeve and glove shape."),
        ["lowr"] = new("Legs", "Trousers, shorts and skirts."),
        ["hand"] = new("Hands / Backpack", "Gloves and backpacks. Shares a slot, so they conflict."),
        ["feet"] = new("Shoes", "Footwear. Heels need the high-heels value set to sit on the floor."),
        ["teef"] = new("Teeth", "Dental accessories."),
        ["accs"] = new("Accessory", "Chains, ties, scarves and over-shirt accessories."),
        ["task"] = new("Vest / Armour", "Body armour, parachutes and tactical vests."),
        ["decl"] = new("Decal / Badge", "Logos, badges and printed decals layered over clothing."),
        ["jbib"] = new("Top / Jacket", "The outermost torso layer: shirts, jackets and hoodies."),
    };

    /// <summary>
    /// Prop anchor points. Props attach to a bone rather than replacing a body part.
    /// </summary>
    private static readonly Dictionary<string, Term> PropTerms = new()
    {
        ["p_head"] = new("Hat / Helmet", "Head props. Use hair scale to stop hair poking through."),
        ["p_eyes"] = new("Glasses", "Eyewear, including sunglasses and goggles."),
        ["p_ears"] = new("Earrings", "Ear props, worn on both ears at once."),
        ["p_mouth"] = new("Mouth", "Mouth props such as cigarettes and mouthguards."),
        ["p_lhand"] = new("Left Hand", "Items held in or worn on the left hand."),
        ["p_rhand"] = new("Right Hand", "Items held in or worn on the right hand."),
        ["p_lwrist"] = new("Left Wrist", "Watches and bracelets on the left wrist."),
        ["p_rwrist"] = new("Right Wrist", "Watches and bracelets on the right wrist."),
        ["p_hip"] = new("Hip", "Hip props such as holsters."),
        ["p_lfoot"] = new("Left Foot", "Left ankle props."),
        ["p_rfoot"] = new("Right Foot", "Right ankle props."),
        ["p_ph_l_hand"] = new("Left Hand (physics)", "Left-hand prop with physics attachment."),
        ["p_ph_r_hand"] = new("Right Hand (physics)", "Right-hand prop with physics attachment."),
    };

    /// <summary>
    /// Component flags, written into the .ymt as a bitmask. Wrong values here mostly show up as
    /// the item behaving oddly in specific situations rather than failing outright.
    /// </summary>
    private static readonly Dictionary<string, Term> FlagTerms = new()
    {
        ["BULKY"] = new("Bulky", "Marks the item as bulky. The game hides some other items when worn."),
        ["JOB"] = new("Job outfit", "Part of a job or role outfit."),
        ["SUNNY"] = new("Sunny weather", "Preferred by random peds in sunny weather."),
        ["WET"] = new("Wet weather", "Preferred by random peds in wet weather."),
        ["COLD"] = new("Cold weather", "Preferred by random peds in cold weather."),
        ["NOT_IN_CAR"] = new("Not in vehicles", "Hidden while the ped is in a vehicle."),
        ["BIKE_ONLY"] = new("Bikes only", "Only worn while on a bike."),
        ["NOT_INDOORS"] = new("Not indoors", "Hidden while the ped is indoors."),
        ["FIRE_RETARDENT"] = new("Fire retardant", "Treated as fire-resistant."),
        ["ARMOURED"] = new("Armoured", "Counts as body armour."),
        ["LIGHTLY_ARMOURED"] = new("Lightly armoured", "Counts as light body armour."),
        ["HIGH_DETAIL"] = new("High detail", "Keeps full detail at distance. Costs performance."),
        ["DEFAULT_HELMET"] = new("Default helmet", "Used as the automatic helmet on a bike."),
        ["RANDOM_HELMET"] = new("Random helmet", "Eligible as a random automatic helmet."),
        ["SCRIPT_HELMET"] = new("Script helmet", "Reserved for helmets applied by script."),
        ["FLIGHT_HELMET"] = new("Flight helmet", "Used as the automatic helmet in aircraft."),
        ["HIDE_IN_FIRST_PERSON"] = new("Hide in first person", "Hidden when the camera is in first person."),
        ["USE_PHYSICS_HAT_2"] = new("Hat physics", "Enables the secondary hat physics behaviour."),
        ["PILOT_HELMET"] = new("Pilot helmet", "Used as the automatic pilot helmet."),
        ["WET_MORE_WET"] = new("Shows water more", "Darkens more than usual when wet."),
        ["WET_LESS_WET"] = new("Shows water less", "Darkens less than usual when wet."),
    };

    /// <summary>Prop render flags, which control how transparency is drawn.</summary>
    private static readonly Dictionary<string, Term> RenderFlagTerms = new()
    {
        ["PRF_ALPHA"] = new("PRF_ALPHA (soft transparency)", "For gradual transparency, such as glass or netting."),
        ["PRF_DECAL"] = new("PRF_DECAL (decal)", "For decals layered onto a surface."),
        ["PRF_CUTOUT"] = new("PRF_CUTOUT (hard edges)", "For fully opaque or fully invisible pixels, such as hair cards."),
    };

    /// <summary>Ped genders, capitalised for display.</summary>
    private static readonly Dictionary<string, Term> GenderTerms = new()
    {
        ["male"] = new("Male", "The mp_m_freemode_01 ped."),
        ["female"] = new("Female", "The mp_f_freemode_01 ped."),
    };

    /// <summary>
    /// Every term, keyed by its raw identifier. Lookups are exact and case-sensitive, matching how
    /// the identifiers are produced by <c>Enum.GetName</c>. The sets do not overlap - no component
    /// name collides with a prop name, flag, render flag or gender - so a single flat map is safe
    /// for a control that does not know which kind of value it is showing.
    /// </summary>
    private static readonly Dictionary<string, Term> AllTerms = Merge(
        ComponentTerms, PropTerms, FlagTerms, RenderFlagTerms, GenderTerms);

    private static Dictionary<string, Term> Merge(params Dictionary<string, Term>[] sources)
    {
        var merged = new Dictionary<string, Term>();

        foreach (var source in sources)
        {
            foreach (var (key, value) in source)
            {
                merged[key] = value;
            }
        }

        return merged;
    }

    /// <summary>
    /// Looks up a term, or returns null when the identifier is not one this table describes -
    /// audio identifiers, for example, pass through untouched.
    /// </summary>
    public static Term? Find(string? rawIdentifier)
    {
        if (string.IsNullOrEmpty(rawIdentifier))
        {
            return null;
        }

        return AllTerms.TryGetValue(rawIdentifier, out var term) ? term : null;
    }

    /// <summary>
    /// The display label for an identifier, formatted as "Friendly Name (raw)" so the technical
    /// token stays visible for people who already know it. Unknown identifiers are returned as-is.
    /// </summary>
    public static string GetLabel(string? rawIdentifier)
    {
        var term = Find(rawIdentifier);

        return term.HasValue
            ? $"{term.Value.Label} ({rawIdentifier})"
            : rawIdentifier ?? string.Empty;
    }

    /// <summary>
    /// The explanation for an identifier, or an empty string when there is nothing to add.
    /// </summary>
    public static string GetDescription(string? rawIdentifier)
    {
        return Find(rawIdentifier)?.Description ?? string.Empty;
    }
}
