using System;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace TakkoClothesEditer.Helpers;

#nullable enable

/// <summary>
/// The single rule for what a project name may be.
/// </summary>
/// <remarks>
/// <para>
/// This used to be two different rules. The create/open dialog accepted anything that was not
/// empty and contained no characters illegal in a file name, while the build window separately
/// demanded 3-50 characters of lowercase letters, digits and underscores. A project could
/// therefore be created as "My Cool Pack", worked on for an hour, and only rejected at the moment
/// the user tried to build it - with no way to rename it.
/// </para>
/// <para>
/// The strict rule is the correct one, and it is not arbitrary: the project name becomes the
/// dlcName inside the generated .meta and .ymt, it is Jenkins-hashed into the variation data, and
/// it is used verbatim as a folder name. Uppercase and spaces are not safe in that position.
/// </para>
/// </remarks>
public static class ProjectNameValidator
{
    public const int MinLength = 3;
    public const int MaxLength = 50;

    /// <summary>Human-readable form of the rule, for display next to an input field.</summary>
    public const string RuleDescription = "3-50 characters: lowercase letters, numbers and underscores only";

    private static readonly Regex AllowedPattern = new("^[a-z0-9_]+$", RegexOptions.Compiled);

    /// <summary>
    /// Returns null when the name is acceptable, otherwise a message naming what is wrong.
    /// </summary>
    public static string? Validate(string? projectName)
    {
        if (string.IsNullOrWhiteSpace(projectName))
        {
            return "Project name cannot be empty";
        }

        if (projectName.Length < MinLength)
        {
            return $"Project name must be at least {MinLength} characters long";
        }

        if (projectName.Length > MaxLength)
        {
            return $"Project name cannot be longer than {MaxLength} characters";
        }

        if (!AllowedPattern.IsMatch(projectName))
        {
            return "Project name can only contain lowercase letters, numbers, and underscores";
        }

        return null;
    }

    public static bool IsValid(string? projectName) => Validate(projectName) == null;

    /// <summary>
    /// Best-effort conversion of arbitrary text into a valid project name, used to pre-fill the
    /// name when opening an existing addon whose file name does not follow the rule.
    /// </summary>
    /// <returns>A valid name, or an empty string if nothing usable could be salvaged.</returns>
    public static string Sanitize(string? projectName)
    {
        if (string.IsNullOrWhiteSpace(projectName))
        {
            return string.Empty;
        }

        var builder = new StringBuilder(projectName.Length);

        foreach (var character in projectName.Trim().ToLowerInvariant())
        {
            if (character is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '_')
            {
                builder.Append(character);
            }
            else if (character is ' ' or '-' or '.')
            {
                // Separators people actually type get folded to underscore rather than dropped,
                // so "My Cool Pack" suggests "my_cool_pack" instead of "mycoolpack".
                builder.Append('_');
            }
        }

        // Collapse runs of underscores introduced by the substitutions above, then trim them from
        // the ends so a name never starts or finishes on a separator.
        var collapsed = string.Join('_', builder.ToString().Split('_', StringSplitOptions.RemoveEmptyEntries));

        if (collapsed.Length > MaxLength)
        {
            collapsed = collapsed[..MaxLength].TrimEnd('_');
        }

        return collapsed.Length >= MinLength ? collapsed : string.Empty;
    }
}
