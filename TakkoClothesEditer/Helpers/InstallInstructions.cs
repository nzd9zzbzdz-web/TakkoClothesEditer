using System;
using System.Text;
using TakkoClothesEditer.Constants;
using static TakkoClothesEditer.Enums;

namespace TakkoClothesEditer.Helpers;

#nullable enable

/// <summary>
/// Explains what to do with a finished build.
/// </summary>
/// <remarks>
/// The tool previously stopped at "Build done" and an Open Folder button. For anyone who does not
/// already know the conventions of their target platform, that is the point at which the process
/// silently ends: they have a folder and no idea where it goes. This is the last gap between a
/// resource being built and it actually appearing in game, and it is where beginners get stuck.
/// </remarks>
public static class InstallInstructions
{
    public const string FileName = "HOW-TO-INSTALL.txt";

    /// <summary>
    /// Short form for the build-complete dialog: the essential steps and nothing else.
    /// </summary>
    public static string GetSummary(BuildResourceType resourceType, string projectName)
    {
        var name = string.IsNullOrWhiteSpace(projectName) ? "your_project" : projectName;

        return resourceType switch
        {
            BuildResourceType.FiveM =>
                $"Copy the '{name}' folder into your server's resources folder, " +
                $"then add this line to server.cfg:\n\n    ensure {name}",

            BuildResourceType.AltV =>
                $"Copy the '{name}' folder into your server's resources folder, " +
                $"then add \"{name}\" to the resources list in server.toml.",

            BuildResourceType.Singleplayer =>
                $"Copy dlc.rpf to:\n\n    mods/update/x64/dlcpacks/{name}/dlc.rpf\n\n" +
                "then register it in dlclist.xml.",

            _ => string.Empty
        };
    }

    /// <summary>
    /// Full instructions, written into the build output so they are still there when the user
    /// comes back to the folder later and the dialog is long gone.
    /// </summary>
    public static string GetFullText(BuildResourceType resourceType, string projectName, bool splitAddons, int addonCount)
    {
        var name = string.IsNullOrWhiteSpace(projectName) ? "your_project" : projectName;

        var builder = new StringBuilder();
        builder.AppendLine($"How to install '{name}'");
        builder.AppendLine(new string('=', 40));
        builder.AppendLine();
        builder.AppendLine($"Built by {GlobalConstants.APP_NAME} for {DescribeTarget(resourceType)}.");
        builder.AppendLine();

        if (splitAddons && addonCount > 1)
        {
            builder.AppendLine($"This project was built as {addonCount} separate resources, in numbered");
            builder.AppendLine($"folders ({name}_01, {name}_02, and so on). Every step below applies to");
            builder.AppendLine("each of them - install them all, or the drawables in the ones you skip");
            builder.AppendLine("will be missing in game.");
            builder.AppendLine();
        }

        switch (resourceType)
        {
            case BuildResourceType.FiveM:
                AppendFiveM(builder, name);
                break;
            case BuildResourceType.AltV:
                AppendAltV(builder, name);
                break;
            case BuildResourceType.Singleplayer:
                AppendSingleplayer(builder, name);
                break;
        }

        builder.AppendLine();
        builder.AppendLine("If clothing does not appear in game");
        builder.AppendLine(new string('-', 40));
        builder.AppendLine("- Confirm the resource actually started; a server console error on start");
        builder.AppendLine("  is the most common cause.");
        builder.AppendLine("- Clear your client cache, then rejoin.");
        builder.AppendLine("- If items appear but are untextured, a texture failed to convert. Rebuild");
        builder.AppendLine($"  and read the report {GlobalConstants.APP_NAME} shows before building.");

        return builder.ToString();
    }

    private static void AppendFiveM(StringBuilder builder, string name)
    {
        builder.AppendLine("1. Copy the folder next to this file into your server's resources folder.");
        builder.AppendLine("   A common layout is:");
        builder.AppendLine();
        builder.AppendLine($"       resources/[clothing]/{name}/");
        builder.AppendLine();
        builder.AppendLine("2. Add this line to server.cfg:");
        builder.AppendLine();
        builder.AppendLine($"       ensure {name}");
        builder.AppendLine();
        builder.AppendLine("   If you use a folder in square brackets such as [clothing], make sure that");
        builder.AppendLine("   folder is covered by your server.cfg, otherwise the resource is never");
        builder.AppendLine("   found.");
        builder.AppendLine();
        builder.AppendLine("3. Restart the server.");
    }

    private static void AppendAltV(StringBuilder builder, string name)
    {
        builder.AppendLine("1. Copy the folder next to this file into your server's resources folder:");
        builder.AppendLine();
        builder.AppendLine($"       resources/{name}/");
        builder.AppendLine();
        builder.AppendLine("2. Add the resource to server.toml:");
        builder.AppendLine();
        builder.AppendLine($"       resources = [ \"{name}\" ]");
        builder.AppendLine();
        builder.AppendLine("   If the list already exists, add the name to it rather than replacing it.");
        builder.AppendLine();
        builder.AppendLine("3. Restart the server.");
    }

    private static void AppendSingleplayer(StringBuilder builder, string name)
    {
        builder.AppendLine("This is a singleplayer DLC pack. It must be installed into a mods folder,");
        builder.AppendLine("never directly into the game directory - installing into the game files");
        builder.AppendLine("themselves risks your installation and breaks online play.");
        builder.AppendLine();
        builder.AppendLine("1. Copy dlc.rpf to:");
        builder.AppendLine();
        builder.AppendLine($"       mods/update/x64/dlcpacks/{name}/dlc.rpf");
        builder.AppendLine();
        builder.AppendLine("2. Open this file with OpenIV:");
        builder.AppendLine();
        builder.AppendLine("       mods/update/update.rpf/common/data/dlclist.xml");
        builder.AppendLine();
        builder.AppendLine("   and add this entry inside <Paths>:");
        builder.AppendLine();
        builder.AppendLine($"       <Item>dlcpacks:/{name}/</Item>");
        builder.AppendLine();
        builder.AppendLine("3. Start the game with a mods-folder-aware launcher.");
        builder.AppendLine();
        builder.AppendLine("Do not use this build on FiveM or alt:V servers - build the matching");
        builder.AppendLine("resource type for those instead.");
    }

    private static string DescribeTarget(BuildResourceType resourceType) => resourceType switch
    {
        BuildResourceType.FiveM => "FiveM",
        BuildResourceType.AltV => "alt:V",
        BuildResourceType.Singleplayer => "GTA V singleplayer",
        _ => resourceType.ToString()
    };
}
