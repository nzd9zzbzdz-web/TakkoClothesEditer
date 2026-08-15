# TakkoClothesEditer (WIP)

**_Please be aware that this tool is still in a "WORK IN PROGRESS" state. It is likely that you will encounter bugs, missing features or functionality issues._**

**TakkoClothesEditer** is a free tool to easily create and manage your GTA 5 / FiveM addon clothing packs.

> **This is a modified version of [grzyClothTool](https://github.com/grzybeek/grzyClothTool) by [grzybeek](https://github.com/grzybeek)**, renamed and developed independently. It is not affiliated with, endorsed by, or supported by the original project. Please do not send TakkoClothesEditer bug reports to the grzyClothTool project.
>
> Released under the **GNU General Public License v3** — see [LICENSE](LICENSE).

##

# Features

- Easily preview your textures
- Easily preview ALL ped props
- Preview multiple drawables at once
- See how much your hair will shrink under hats in the 3D previewer
- Check how much height your heels require in the 3D previewer
- No need to worry about the per-addon drawable limit — it automatically splits into multiple addons for you
- Builds resources for FiveM, alt:V and Singleplayer
- Open source, so you are not running an obfuscated `.exe` that nobody can inspect

# Changes from upstream

- Renamed throughout, with its own settings and project folders (existing grzyClothTool settings and recent projects are migrated automatically on first run)
- The upstream project's network services are **disabled**: auto-update, Sentry crash reporting, session telemetry, and the patron/changelog panels. See `UPSTREAM_SERVICES_ENABLED` in [GlobalConstants.cs](TakkoClothesEditer/Constants/GlobalConstants.cs) — these point at infrastructure owned by the upstream author, and the auto-updater would have replaced this application with grzyClothTool
- Generated resources no longer embed the upstream project's Discord invite
- Continuous integration, save-file schema versioning, and golden-master coverage of the build output

# Credits

This tool would not exist without:

- **[grzybeek](https://github.com/grzybeek)** — author of [grzyClothTool](https://github.com/grzybeek/grzyClothTool), which this project is derived from
- **[dexyfex](https://github.com/dexyfex/CodeWalker)** — the 3D previewer and all GTA file-format handling come from CodeWalker. [Support dexyfex on Patreon](https://www.patreon.com/dexyfex)
- [JagodaMods](https://discord.gg/jagoda) — motivation and ideas for the original project 💖
- [ook](https://github.com/ook3d) — fixes and contributions to the original project

If you find the original project useful, please consider [sponsoring grzybeek](https://github.com/grzybeek/grzyClothTool?sponsor) or supporting them on [ko-fi](https://ko-fi.com/grzybeek).

# Building

Requires the **.NET 10 SDK** on Windows.

```
dotnet build TakkoClothesEditer.sln -c Debug
dotnet test TakkoClothesEditer.UnitTests/TakkoClothesEditer.UnitTests.csproj
```

Build the **solution**, not the app project directly — `TakkoClothesEditer.csproj` references `CodeWalker.dll` by path into `packages\`, which the CodeWalker projects produce. The solution declares that ordering; the app project alone does not.

The 3D preview needs a valid GTA V installation, configured in Settings.
