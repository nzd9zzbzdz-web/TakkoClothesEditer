using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using TakkoClothesEditer.Models;
using TakkoClothesEditer.Models.Drawable;

namespace TakkoClothesEditer.Helpers;

#nullable enable

/// <summary>How badly a problem will affect the built resource.</summary>
public enum BuildIssueSeverity
{
    /// <summary>The resource will build, but something may look wrong in game.</summary>
    Warning,

    /// <summary>The resource will build but is known to be broken, or the build itself will fail.</summary>
    Error
}

/// <summary>A single problem found in the project, attributed to the drawable that owns it.</summary>
public sealed record BuildIssue(
    BuildIssueSeverity Severity,
    string Category,
    string AddonName,
    string DrawableName,
    string Detail);

/// <summary>Everything wrong with a project, ready to be shown before a build starts.</summary>
public sealed class BuildValidationReport
{
    public BuildValidationReport(IReadOnlyList<BuildIssue> issues)
    {
        Issues = issues;
    }

    public IReadOnlyList<BuildIssue> Issues { get; }

    public int ErrorCount => Issues.Count(issue => issue.Severity == BuildIssueSeverity.Error);

    public int WarningCount => Issues.Count(issue => issue.Severity == BuildIssueSeverity.Warning);

    public bool HasErrors => ErrorCount > 0;

    public bool HasIssues => Issues.Count > 0;

    /// <summary>Issues grouped by category, errors first, for display.</summary>
    public IReadOnlyList<IGrouping<string, BuildIssue>> ByCategory =>
        [.. Issues
            .OrderByDescending(issue => issue.Severity)
            .ThenBy(issue => issue.Category, StringComparer.Ordinal)
            .GroupBy(issue => issue.Category)];

    /// <summary>One-line summary suitable for a status area.</summary>
    public string Summary
    {
        get
        {
            if (!HasIssues)
            {
                return "No problems found.";
            }

            var parts = new List<string>();
            if (ErrorCount > 0)
            {
                parts.Add($"{ErrorCount} problem{(ErrorCount == 1 ? "" : "s")} that will break the resource");
            }

            if (WarningCount > 0)
            {
                parts.Add($"{WarningCount} warning{(WarningCount == 1 ? "" : "s")}");
            }

            return string.Join(", ", parts);
        }
    }
}

/// <summary>
/// Collects everything the tool already knows is wrong with a project into a single report.
/// </summary>
/// <remarks>
/// None of these checks are new - they are the same ones behind the warning icons in the drawable
/// list, plus the file-existence checks the build performs implicitly by failing. What was missing
/// was any point at which a user sees them together. Previously the only ways to discover a
/// problem were to hover the right icon among hundreds, or to build, install the resource and
/// notice an item rendering wrongly in game.
/// </remarks>
public static class BuildValidator
{
    public const string MissingFilesCategory = "Missing files";
    public const string NoTexturesCategory = "Drawables with no textures";
    public const string TextureCategory = "Textures needing optimization";
    public const string ModelCategory = "Model problems";
    public const string HighHeelsCategory = "Shoes without high heels set";
    public const string UnreadableCategory = "Unreadable drawables";

    public static BuildValidationReport Validate(IEnumerable<Addon>? addons)
    {
        var issues = new List<BuildIssue>();

        foreach (var addon in addons ?? [])
        {
            foreach (var drawable in addon.Drawables ?? [])
            {
                if (drawable == null || drawable.IsReserved)
                {
                    // Reserved slots are intentional placeholders; they ship a stub model on
                    // purpose and must not be reported as missing content.
                    continue;
                }

                ValidateDrawable(addon, drawable, issues);
            }
        }

        return new BuildValidationReport(issues);
    }

    private static void ValidateDrawable(Addon addon, GDrawable drawable, List<BuildIssue> issues)
    {
        var addonName = addon.Name ?? string.Empty;
        var drawableName = drawable.Name ?? string.Empty;

        void Add(BuildIssueSeverity severity, string category, string detail) =>
            issues.Add(new BuildIssue(severity, category, addonName, drawableName, detail));

        // A missing source file is an error rather than a warning: the build either fails
        // outright or silently omits the file, and the item is then absent in game.
        if (!FileExists(drawable.FullFilePath))
        {
            Add(BuildIssueSeverity.Error, MissingFilesCategory,
                $"The model file is missing: {Describe(drawable.FilePath)}");
        }

        var textures = drawable.Textures;
        if (textures == null || textures.Count == 0)
        {
            Add(BuildIssueSeverity.Error, NoTexturesCategory,
                "Has no textures, so it cannot be selected in game.");
        }
        else
        {
            foreach (var texture in textures)
            {
                if (!FileExists(texture.FullFilePath))
                {
                    Add(BuildIssueSeverity.Error, MissingFilesCategory,
                        $"Texture '{texture.DisplayName}' is missing: {Describe(texture.FilePath)}");
                    continue;
                }

                // Already-scheduled optimization resolves the problem at build time, so it is not
                // worth reporting.
                var details = texture.TxtDetails;
                if (details?.IsOptimizeNeeded == true && !texture.IsOptimizedDuringBuild)
                {
                    Add(BuildIssueSeverity.Warning, TextureCategory,
                        $"Texture '{texture.DisplayName}': {FirstLine(details.IsOptimizeNeededTooltip)}");
                }
            }
        }

        if (drawable.IsEncrypted)
        {
            Add(BuildIssueSeverity.Warning, UnreadableCategory,
                "Could not be read, so it was not checked. It is copied into the build unchanged.");
        }

        // IgnoreWarnings is a deliberate per-drawable opt-out; honour it here too, otherwise the
        // report re-raises exactly what the user dismissed.
        if (drawable.IgnoreWarnings)
        {
            return;
        }

        var modelDetails = drawable.Details;
        if (modelDetails == null)
        {
            return;
        }

        if (modelDetails.HasHighHeelsWarning)
        {
            Add(BuildIssueSeverity.Warning, HighHeelsCategory,
                "May sit below the floor. Consider enabling High heels and checking in the 3D preview.");
        }

        foreach (var line in SplitTooltip(modelDetails.Tooltip))
        {
            // The texture lines are reported per-texture above with their own names, which is more
            // useful than the drawable-level summary the tooltip carries.
            if (line.StartsWith("Some textures have warnings", StringComparison.OrdinalIgnoreCase) ||
                line.StartsWith("Shoes might be under floor", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (line.StartsWith("Drawable has no textures", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            Add(BuildIssueSeverity.Warning, ModelCategory, line);
        }
    }

    private static bool FileExists(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            return File.Exists(path);
        }
        catch
        {
            // A malformed or inaccessible path is, for the user's purposes, a missing file.
            return false;
        }
    }

    private static string Describe(string? path) =>
        string.IsNullOrWhiteSpace(path) ? "(no path set)" : path;

    private static string FirstLine(string? text) =>
        SplitTooltip(text).FirstOrDefault() ?? string.Empty;

    private static IEnumerable<string> SplitTooltip(string? tooltip)
    {
        if (string.IsNullOrWhiteSpace(tooltip))
        {
            return [];
        }

        return tooltip
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Trim())
            .Where(line => line.Length > 0);
    }
}
