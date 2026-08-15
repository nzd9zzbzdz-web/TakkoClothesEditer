using TakkoClothesEditer.Helpers;
using System;

namespace TakkoClothesEditer.Constants;

public static class GlobalConstants
{
    // Highest drawable number the game supports; numbering is 0-based (000-255).
    public const int MAX_DRAWABLE_NUMBER_LIMIT = 255;

    // Capacity of one addon. The user setting is the highest allowed drawable number,
    // so the count is that number + 1 (setting 255 -> numbers 000-255 -> 256 drawables).
    public static int MAX_DRAWABLES_IN_ADDON => SettingsHelper.Instance.MaxDrawableNumber + 1;

    public const int MAX_DRAWABLE_TEXTURES = 26;
    public const string ASSETS_FOLDER_NAME = "project_assets";

    /// <summary>
    /// Display name of this application, used anywhere a user-facing or generated-file label is
    /// needed. Kept as a constant so branding is not scattered across string literals.
    /// </summary>
    public const string APP_NAME = "TakkoClothesEditer";

    /// <summary>
    /// Master switch for the network services inherited from the upstream project this is
    /// derived from (grzyClothTool, GPLv3).
    /// <para>
    /// They are disabled because every one of them points at infrastructure owned by that
    /// project's author rather than by this one:
    /// </para>
    /// <list type="bullet">
    /// <item>the auto-updater downloads from that project's GitHub releases and replaces this
    /// executable in place, so leaving it on would silently turn this application back into
    /// grzyClothTool;</item>
    /// <item>the Sentry DSN and session-telemetry endpoints would send this application's users'
    /// crash reports and usage pings to a third party, on their quota;</item>
    /// <item>the patron list and changelog panels would show that project's supporters and
    /// release notes on this application's home screen.</item>
    /// </list>
    /// <para>
    /// Turn this on only after repointing the endpoints at infrastructure you control.
    /// </para>
    /// </summary>
    public const bool UPSTREAM_SERVICES_ENABLED = false;

    /// <summary>
    /// The project this application is derived from. Retained for attribution, which GPLv3
    /// requires, and used for the "based on" link in the status bar.
    /// </summary>
    public static readonly Uri UPSTREAM_PROJECT_URL = new("https://github.com/grzybeek/grzyClothTool");

    /// <summary>
    /// Upstream service host. Only reachable when <see cref="UPSTREAM_SERVICES_ENABLED"/> is set.
    /// </summary>
    public static readonly string UPSTREAM_TOOLS_URL = "https://grzy.tools";

    /// <summary>
    /// Upstream community invite. Only surfaced when <see cref="UPSTREAM_SERVICES_ENABLED"/> is
    /// set - it is not this application's support channel, and it must never be written into
    /// resources this application generates for its users.
    /// </summary>
    public static readonly Uri UPSTREAM_DISCORD_INVITE_URL = new("https://discord.gg/HCQutNhxWt");
}
