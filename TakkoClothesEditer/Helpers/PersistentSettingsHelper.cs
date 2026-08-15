using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace TakkoClothesEditer.Helpers;

/// <summary>
/// Manages application settings that persist across updates.
/// Settings are stored in %LocalAppData%\TakkoClothesEditer\settings.json
/// </summary>
public class PersistentSettingsHelper
{
    private static readonly Lazy<PersistentSettingsHelper> _instance = new(() => new PersistentSettingsHelper());
    public static PersistentSettingsHelper Instance => _instance.Value;

    private readonly string _settingsDirectory;
    private readonly string _settingsFilePath;
    private PersistentSettings _settings;

    /// <summary>
    /// Settings folder used before this project was renamed from grzyClothTool. Read once, on
    /// first run, so an existing installation's projects folder and recent-project list carry
    /// over instead of silently disappearing.
    /// </summary>
    private const string LegacySettingsFolderName = "grzyClothTool";

    private PersistentSettingsHelper()
    {
        _settingsDirectory = Path.Combine(AppDataHelper.GetLocalAppDataPath(), "TakkoClothesEditer");
        _settingsFilePath = Path.Combine(_settingsDirectory, "settings.json");

        LoadSettings();
    }

    private void LoadSettings()
    {
        try
        {
            if (File.Exists(_settingsFilePath))
            {
                string json = File.ReadAllText(_settingsFilePath);
                _settings = JsonSerializer.Deserialize<PersistentSettings>(json) ?? new PersistentSettings();
                return;
            }

            if (TryLoadLegacySettings(out var migrated))
            {
                _settings = migrated;

                // Persist immediately under the new name so the legacy folder is only ever read
                // once. The original is left untouched: an older install may still be in use, and
                // this migration must not be destructive.
                SaveSettings();
                return;
            }

            _settings = new PersistentSettings();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error loading persistent settings: {ex.Message}");
            _settings = new PersistentSettings();
        }
    }

    /// <summary>
    /// Attempts to read the pre-rename settings file. Returns false when there is nothing to
    /// migrate, or when the legacy file is unreadable - in which case a fresh start is the
    /// correct outcome rather than a hard failure at construction time.
    /// </summary>
    private static bool TryLoadLegacySettings(out PersistentSettings settings)
    {
        settings = null;

        try
        {
            var legacyPath = Path.Combine(AppDataHelper.GetLocalAppDataPath(), LegacySettingsFolderName, "settings.json");
            if (!File.Exists(legacyPath))
            {
                return false;
            }

            var legacy = JsonSerializer.Deserialize<PersistentSettings>(File.ReadAllText(legacyPath));
            if (legacy == null)
            {
                return false;
            }

            // The first-run wizard must not reappear for someone who already completed it.
            legacy.IsFirstRun = false;

            // Recent entries whose save file has since been deleted would only render as dead
            // rows on the home screen.
            legacy.RecentlyOpenedProjects = (legacy.RecentlyOpenedProjects ?? [])
                .Where(project => !string.IsNullOrEmpty(project.FilePath) && File.Exists(project.FilePath))
                .ToList();

            settings = legacy;
            Console.WriteLine($"Migrated settings from legacy folder '{LegacySettingsFolderName}'.");
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Could not migrate legacy settings: {ex.Message}");
            return false;
        }
    }

    private void SaveSettings()
    {
        try
        {
            Directory.CreateDirectory(_settingsDirectory);

            JsonSerializerOptions options = new()
            {
                WriteIndented = true
            };
            string json = JsonSerializer.Serialize(_settings, options);
            File.WriteAllText(_settingsFilePath, json);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error saving persistent settings: {ex.Message}");
        }
    }

    public bool IsFirstRun
    {
        get => _settings.IsFirstRun;
        set
        {
            if (_settings.IsFirstRun != value)
            {
                _settings.IsFirstRun = value;
                SaveSettings();
            }
        }
    }

    public string MainProjectsFolder
    {
        get => _settings.MainProjectsFolder ?? string.Empty;
        set
        {
            if (_settings.MainProjectsFolder != value)
            {
                _settings.MainProjectsFolder = value;
                SaveSettings();
            }
        }
    }

    public string SettingsFilePath => _settingsFilePath;

    public List<RecentProject> RecentlyOpenedProjects
    {
        get => _settings.RecentlyOpenedProjects ?? new List<RecentProject>();
        set
        {
            _settings.RecentlyOpenedProjects = value;
            SaveSettings();
        }
    }


    public void AddRecentProject(string filePath, string projectName, int drawableCount, int addonCount, bool isExternal = false)
    {
        var recentProjects = RecentlyOpenedProjects;
        
        recentProjects.RemoveAll(p => p.FilePath.Equals(filePath, StringComparison.OrdinalIgnoreCase));
        
        recentProjects.Insert(0, new RecentProject
        {
            FilePath = filePath,
            ProjectName = projectName,
            LastModified = DateTime.Now,
            DrawableCount = drawableCount,
            AddonCount = addonCount,
            IsExternal = isExternal
        });
        
        if (recentProjects.Count > 10)
        {
            recentProjects = [.. recentProjects.Take(10)];
        }
        
        RecentlyOpenedProjects = recentProjects;
    }

    public static bool IsRootDrive(string path)
    {
        try
        {
            string normalizedPath = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            string root = Path.GetPathRoot(normalizedPath);

            return string.Equals(normalizedPath, root?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar),
                                StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return true;
        }
    }
}


public class PersistentSettings
{
    public bool IsFirstRun { get; set; } = true;
    public string MainProjectsFolder { get; set; } = string.Empty;
    public List<RecentProject> RecentlyOpenedProjects { get; set; } = [];
}

public class RecentProject
{
    public string FilePath { get; set; }
    public string ProjectName { get; set; }
    public DateTime LastModified { get; set; }
    public int DrawableCount { get; set; }
    public int AddonCount { get; set; }
    public bool IsExternal { get; set; }
}
