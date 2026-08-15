using TakkoClothesEditer.Models;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using static TakkoClothesEditer.Controls.CustomMessageBox;
using Timer = System.Timers.Timer;

namespace TakkoClothesEditer.Helpers;

public class SaveFile
{
    public string FileName { get; set; }
    public DateTime SaveDate { get; set; }
}

public class SaveBackupFile
{
    public string FilePath { get; set; }
    public DateTime CreatedAt { get; set; }
}

/// <summary>
/// Thrown when a save file's schema version is newer than this build understands. Distinct from
/// a corrupt-file failure so the backup-recovery path can skip it - the backups belong to the
/// same project and were written by the same newer build, so they are equally unreadable.
/// </summary>
public class SaveFileVersionException : Exception
{
    public SaveFileVersionException(string message, int fileSchemaVersion, int supportedSchemaVersion)
        : base(message)
    {
        FileSchemaVersion = fileSchemaVersion;
        SupportedSchemaVersion = supportedSchemaVersion;
    }

    public int FileSchemaVersion { get; }

    public int SupportedSchemaVersion { get; }
}

    public static class SaveHelper
    {
        public const string AutoSaveFileName = "autosave.json";
        public const string AutoSaveExternalFileName = "autosave.external.json";
        private const string BackupFolderName = "save-backups";
        private const int MaxBackupVersions = 5;

        /// <summary>
        /// Schema version written by this build.
        /// <para>
        /// Bump this whenever the serialized shape of <see cref="AddonManager"/>, <c>Addon</c>,
        /// <c>GDrawable</c>, <c>GTexture</c> or <c>GTextureEmbedded</c> changes in a way that an
        /// older save file cannot satisfy - a renamed property, a changed unit, a moved field -
        /// and add the matching step to <see cref="MigrateLoadedSave"/>. Purely additive
        /// properties do not need a bump: System.Text.Json leaves absent members at their
        /// default.
        /// </para>
        /// </summary>
        public const int CurrentSchemaVersion = 1;

        /// <summary>
        /// Version attributed to save files written before versioning existed. These have no
        /// <c>SchemaVersion</c> property at all and are structurally identical to v1.
        /// </summary>
        public const int LegacySchemaVersion = 0;
        public static string GetSaveFileName(bool isExternalProject)
        {
            return isExternalProject ? AutoSaveExternalFileName : AutoSaveFileName;
        }
        
        public static bool ProjectExists(string mainProjectsFolder, string projectName, out bool isExternal)
        {
            isExternal = false;
            
            if (string.IsNullOrEmpty(mainProjectsFolder) || string.IsNullOrEmpty(projectName))
                return false;
                
            var projectPath = Path.Combine(mainProjectsFolder, projectName.Trim());
            
            if (File.Exists(Path.Combine(projectPath, AutoSaveFileName)))
                return true;
                
            if (File.Exists(Path.Combine(projectPath, AutoSaveExternalFileName)))
            {
                isExternal = true;
                return true;
            }
            
            return false;
        }

    public static string SavesPath { get; private set; }
    private static Timer _timer;
    public static event Action SaveCreated;

    public static event Action<double> AutoSaveProgress;
    public static event Action<int> RemainingSecondsChanged;
    private static int _autoSaveInterval = 60000; // 60 seconds
    private static int _elapsedTime = 0;

    private static SemaphoreSlim _semaphore = new(1);

    public static bool HasUnsavedChanges { get; set; }
    public static bool SavingPaused { get; set; }

   
    private static readonly JsonSerializerOptions _serializerOptions = new() { WriteIndented = false };

    public static JsonSerializerOptions SerializerOptions => _serializerOptions;

    static SaveHelper()
    {
        var appdataPath = AppDataHelper.GetLocalAppDataPath();
        var exeName = Assembly.GetExecutingAssembly().GetName().Name;

        SavesPath = Path.Combine(appdataPath, exeName, "saves");
        Directory.CreateDirectory(SavesPath);
    }

    public static void Init()
    {
        _timer = new Timer(100);
        _timer.Elapsed += OnAutoSaveTick;
        _timer.Start();
    }

    private static int _pausedWithChangesTime = 0;
    private static bool _pausedWarningLogged = false;

    private static async void OnAutoSaveTick(object sender, System.Timers.ElapsedEventArgs e)
    {
        if (SavingPaused || !HasUnsavedChanges)
        {
            if (SavingPaused && HasUnsavedChanges)
            {
                _pausedWithChangesTime += (int)_timer.Interval;
                if (!_pausedWarningLogged && _pausedWithChangesTime >= _autoSaveInterval)
                {
                    _pausedWarningLogged = true;
                    LogHelper.Log("Auto-save has been paused for over a minute while changes are pending. It will resume when the current operation finishes.", Views.LogType.Warning);
                }
            }
            else
            {
                _pausedWithChangesTime = 0;
                _pausedWarningLogged = false;
            }

            _elapsedTime = 0;
            AutoSaveProgress?.Invoke(0);
            RemainingSecondsChanged?.Invoke(0);
            return;
        }

        _pausedWithChangesTime = 0;
        _pausedWarningLogged = false;

        _elapsedTime += (int)_timer.Interval;
        double percentage = ((double)_elapsedTime / _autoSaveInterval) * 75.0;
        int remainingSeconds = Math.Max(0, (_autoSaveInterval - _elapsedTime) / 1000);
        
        if (_elapsedTime >= _autoSaveInterval)
        {
            await SaveAsync();
            _elapsedTime = 0;
            RemainingSecondsChanged?.Invoke(0);
            return;
        }
        AutoSaveProgress?.Invoke(percentage);
        RemainingSecondsChanged?.Invoke(remainingSeconds);
    }

    public static async Task SaveAsync()
    {
        if (!HasUnsavedChanges || SavingPaused) return;

        await _semaphore.WaitAsync();

        try
        {
            var timer = new Stopwatch();
            timer.Start();
            LogHelper.Log("Started saving...");

            try
            {
                var mainProjectsFolder = PersistentSettingsHelper.Instance.MainProjectsFolder;
                var projectName = MainWindow.AddonManager.ProjectName;
                var isExternalProject = MainWindow.AddonManager.IsExternalProject;

                if (string.IsNullOrEmpty(mainProjectsFolder) ||
                    string.IsNullOrEmpty(projectName) ||
                    !Directory.Exists(mainProjectsFolder))
                {
                    LogHelper.Log("Could not auto-save: Project folder not configured or project name not set", Views.LogType.Warning);
                    return;
                }

                var projectFolder = Path.Combine(mainProjectsFolder, projectName);
                Directory.CreateDirectory(projectFolder);

                var saveFileName = GetSaveFileName(isExternalProject);
                var autoSavePath = Path.Combine(projectFolder, saveFileName);
                await RotateSaveBackupAsync(autoSavePath);
                await WriteSaveFileAtomicallyAsync(autoSavePath);

                LogHelper.Log($"Auto-saved to {autoSavePath} in {timer.ElapsedMilliseconds}ms");
                SaveCreated?.Invoke();
                SetUnsavedChanges(false);
            }
            catch (Exception ex)
            {
                LogHelper.Log($"Auto-save failed: {ex.Message}", Views.LogType.Error);
            }
        }
        finally
        {
            _semaphore.Release();
        }
    }

    public static void SetUnsavedChanges(bool status)
    {
        HasUnsavedChanges = status;

        MainWindow.Instance.Dispatcher.Invoke(() =>
        {
            string unsavedText = " (Unsaved changes)";
            bool titleContainsUnsaved = MainWindow.Instance.Title.Contains(unsavedText);

            if (status && !titleContainsUnsaved)
            {
                MainWindow.Instance.Title += unsavedText;
            }
            else if (!status && titleContainsUnsaved)
            {
                MainWindow.Instance.Title = MainWindow.Instance.Title.Replace(unsavedText, "");
            }
        });
    }

    public static bool CheckUnsavedChangesMessage()
    {
        if (!HasUnsavedChanges) return true;

        bool result = false;

        MainWindow.Instance.Dispatcher.Invoke(() =>
        {
            var clickResult = Show("You have unsaved changes. Do you want to continue with this action?", "Unsaved changes", CustomMessageBoxButtons.OKCancel, CustomMessageBoxIcon.Warning);

            result = clickResult == CustomMessageBoxResult.OK;
        });

        return result;
    }


    public static async Task LoadSaveFileAsync(string filePath)
    {
        try
        {
            await LoadSaveFileCoreAsync(filePath);
        }
        catch (SaveFileVersionException)
        {
            // Not corruption - the file is simply newer than this build. Every backup for this
            // project came from that same newer build, so offering one would only fail again.
            throw;
        }
        catch (Exception ex)
        {
            LogHelper.Log($"Failed to load save from {filePath}: {ex.Message}", Views.LogType.Error);

            var backupFiles = GetBackupSaveFiles(filePath);
            if (backupFiles.Count == 0)
            {
                throw;
            }

            var useBackup = false;
            MainWindow.Instance.Dispatcher.Invoke(() =>
            {
                var newestBackup = backupFiles[0];
                var message =
                    $"This save file could not be loaded and is probably broken.\n\n" +
                    $"Save file:\n{filePath}\n\n" +
                    $"Error:\n{ex.Message}\n\n" +
                    $"Found {backupFiles.Count} backup save(s). The newest backup was created on {newestBackup.CreatedAt:g}.\n\n" +
                    "Do you want to load the newest working backup instead?";

                var result = Show(message, "Broken Save File", CustomMessageBoxButtons.YesNo, CustomMessageBoxIcon.Warning);
                useBackup = result == CustomMessageBoxResult.Yes;
            });

            if (!useBackup)
            {
                throw;
            }

            Exception lastBackupException = null;
            foreach (var backupFile in backupFiles)
            {
                try
                {
                    await LoadSaveFileCoreAsync(backupFile.FilePath, filePath);
                    LogHelper.Log($"Recovered project from backup save: {backupFile.FilePath}", Views.LogType.Warning);

                    MainWindow.Instance.Dispatcher.Invoke(() =>
                    {
                        Show($"Loaded backup save:\n{backupFile.FilePath}", "Backup Loaded", CustomMessageBoxButtons.OKOnly, CustomMessageBoxIcon.Information);
                    });

                    return;
                }
                catch (Exception backupException)
                {
                    lastBackupException = backupException;
                    LogHelper.Log($"Backup save failed to load ({backupFile.FilePath}): {backupException.Message}", Views.LogType.Error);
                }
            }

            throw new InvalidOperationException("The original save file and all available backups failed to load.", lastBackupException ?? ex);
        }
    }

    private static async Task LoadSaveFileCoreAsync(string filePath, string recentProjectFilePath = null)
    {
        try
        {
            FileHelper.SetLoadContext(filePath);

            AddonManager addonManager;
            await using (var stream = File.OpenRead(filePath))
            {
                addonManager = await Task.Run(async () =>
                    await JsonSerializer.DeserializeAsync<AddonManager>(stream, SerializerOptions))
                    ?? throw new InvalidOperationException("Failed to deserialize save file.");
            }

            MigrateLoadedSave(addonManager, filePath);

            var fileName = Path.GetFileName(filePath);
            var isExternalFromFileName = fileName.Equals(AutoSaveExternalFileName, StringComparison.OrdinalIgnoreCase);

            var isExternalProject = addonManager.IsExternalProject || isExternalFromFileName;

            foreach (var addon in addonManager.Addons)
            {
                foreach (var drawable in addon.Drawables)
                {
                    if (!string.IsNullOrEmpty(drawable.FilePath) && drawable.FilePath.Contains("reservedDrawable.ydd"))
                    {
                        drawable.IsReserved = true;
                    }
                }
            }

            MainWindow.AddonManager.Addons.Clear();
            foreach (var addon in addonManager.Addons)
            {
                MainWindow.AddonManager.Addons.Add(addon);
            }

            MainWindow.AddonManager.ProjectName = addonManager.ProjectName;
            MainWindow.AddonManager.IsExternalProject = isExternalProject;

            MainWindow.AddonManager.Groups.Clear();
            if (addonManager.Groups != null)
            {
                foreach (var group in addonManager.Groups)
                {
                    MainWindow.AddonManager.Groups.Add(group);
                }
            }

            MainWindow.AddonManager.Tags.Clear();
            if (addonManager.Tags != null)
            {
                foreach (var tag in addonManager.Tags)
                {
                    MainWindow.AddonManager.Tags.Add(tag);
                }
            }

            int drawableCount = addonManager.Addons.Sum(a => a.Drawables.Count);
            int addonCount = addonManager.Addons.Count;

            PersistentSettingsHelper.Instance.AddRecentProject(
                recentProjectFilePath ?? filePath,
                addonManager.ProjectName ?? Path.GetFileNameWithoutExtension(filePath),
                drawableCount,
                addonCount,
                isExternal: isExternalProject
            );

            LogHelper.Log("Scanning project for duplicate drawables in the background...");
            DuplicateDetector.Clear();
            var scanVersion = DuplicateDetector.Version;
            var drawablesToScan = MainWindow.AddonManager.Addons.SelectMany(a => a.Drawables).ToList();

            
            _ = Task.Run(async () =>
            {
                try
                {
                    var loadTasks = drawablesToScan.Where(d => !d.IsReserved).Select(d => d.DetailsLoaded).ToArray();
                    var allLoaded = Task.WhenAll(loadTasks);
                    await Task.WhenAny(allLoaded, Task.Delay(TimeSpan.FromMinutes(5)));

                    await MainWindow.Instance.Dispatcher.InvokeAsync(() =>
                    {
                        if (DuplicateDetector.Version != scanVersion)
                        {
                            return;
                        }

                        foreach (var drawable in drawablesToScan)
                        {
                            DuplicateDetector.RegisterDrawable(drawable);
                        }

                        LogHelper.Log($"Duplicate scan complete. Found {DuplicateDetector.GetDuplicateGroupCount()} duplicate drawable groups.");
                    }, System.Windows.Threading.DispatcherPriority.Background);

                    // Loading parses many YDD files whose buffers land on the large object heap;
                    // compact it once so the freed memory is actually returned to the OS.
                    GCSettings.LargeObjectHeapCompactionMode = GCLargeObjectHeapCompactionMode.CompactOnce;
                    GC.Collect();
                }
                catch (Exception ex)
                {
                    LogHelper.Log($"Background duplicate scan failed: {ex.Message}", Views.LogType.Warning);
                }
            });

            LogHelper.Log($"Loaded save from: {filePath}");
        }
        finally
        {
            FileHelper.ClearLoadContext();
        }
    }

    /// <summary>
    /// How a save file's schema version relates to the version this build writes.
    /// </summary>
    public enum SaveCompatibility
    {
        /// <summary>Written by this build's schema - load as-is.</summary>
        Current,

        /// <summary>Older schema - loadable, and upgraded on the next save.</summary>
        Upgradable,

        /// <summary>Written by a newer build - loading it may silently drop data.</summary>
        TooNew
    }

    /// <summary>
    /// Classifies a save file's schema version. Pure, so it can be tested without a UI.
    /// </summary>
    public static SaveCompatibility GetSaveCompatibility(int fileSchemaVersion)
    {
        if (fileSchemaVersion > CurrentSchemaVersion)
        {
            return SaveCompatibility.TooNew;
        }

        return fileSchemaVersion < CurrentSchemaVersion
            ? SaveCompatibility.Upgradable
            : SaveCompatibility.Current;
    }

    /// <summary>
    /// Applies any schema migrations needed to bring a freshly deserialized save up to
    /// <see cref="CurrentSchemaVersion"/>.
    /// </summary>
    /// <exception cref="SaveFileVersionException">
    /// The file was written by a newer build than this one.
    /// </exception>
    private static void MigrateLoadedSave(AddonManager loaded, string filePath)
    {
        var fileVersion = loaded.SchemaVersion;

        switch (GetSaveCompatibility(fileVersion))
        {
            case SaveCompatibility.TooNew:
                // Refuse rather than offering an "open anyway": anything this build does not
                // understand would be dropped on load, and the next autosave - which fires 60
                // seconds later, unprompted - would write that loss straight back over the file.
                throw new SaveFileVersionException(
                    $"This project was saved by a newer version of TakkoClothesEditer.\n\n" +
                    $"File schema: v{fileVersion}\nThis version supports: v{CurrentSchemaVersion}\n\n" +
                    "Please update TakkoClothesEditer to open it.",
                    fileVersion,
                    CurrentSchemaVersion);

            case SaveCompatibility.Upgradable:
                // v0 -> v1: v0 is the pre-versioning format. It is structurally identical to v1,
                // so there is nothing to transform - the file is upgraded simply by being saved
                // again with the current version stamped on it.
                LogHelper.Log($"Save file '{Path.GetFileName(filePath)}' uses schema v{fileVersion}; it will be upgraded to v{CurrentSchemaVersion} on the next save.");
                break;
        }
    }

    private static async Task RotateSaveBackupAsync(string saveFilePath)
    {
        if (!File.Exists(saveFilePath))
        {
            return;
        }

        try
        {
            var backupFolder = GetBackupFolder(saveFilePath);
            Directory.CreateDirectory(backupFolder);

            var timestamp = DateTime.Now.ToString("yyyyMMdd-HHmmss-fff");
            var backupFileName = $"{Path.GetFileNameWithoutExtension(saveFilePath)}.{timestamp}.json";
            var backupPath = Path.Combine(backupFolder, backupFileName);

            File.Copy(saveFilePath, backupPath, overwrite: false);
            await Task.Run(() => PruneOldBackups(saveFilePath));
        }
        catch (Exception ex)
        {
            LogHelper.Log($"Could not create save backup: {ex.Message}", Views.LogType.Warning);
        }
    }

    private static async Task WriteSaveFileAtomicallyAsync(string saveFilePath)
    {
        var projectFolder = Path.GetDirectoryName(saveFilePath) ?? throw new InvalidOperationException("Save file has no parent folder.");
        var tempPath = Path.Combine(projectFolder, $"{Path.GetFileName(saveFilePath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            // Serialize straight to the temp file instead of building a multi-MB string first.
            using (var stream = File.Create(tempPath))
            {
                lock (AddonManager.AddonsLock)
                {
                    MainWindow.AddonManager.Groups.Clear();
                    foreach (var group in GroupManager.Instance.Groups)
                    {
                        MainWindow.AddonManager.Groups.Add(group);
                    }

                    // Stamp the version we are actually writing. This is what upgrades a project
                    // loaded from an older (or unversioned) save file the first time it is saved.
                    MainWindow.AddonManager.SchemaVersion = CurrentSchemaVersion;

                    JsonSerializer.Serialize(stream, MainWindow.AddonManager, SerializerOptions);
                }
            }

            
            await using (var validationStream = File.OpenRead(tempPath))
            {
                using var _ = await JsonDocument.ParseAsync(validationStream);
            }

            if (File.Exists(saveFilePath))
            {
                File.Replace(tempPath, saveFilePath, null);
            }
            else
            {
                File.Move(tempPath, saveFilePath);
            }
        }
        finally
        {
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }
        }
    }

    public static List<SaveBackupFile> GetBackupSaveFiles(string saveFilePath)
    {
        var backupFolder = GetBackupFolder(saveFilePath);
        if (!Directory.Exists(backupFolder))
        {
            return [];
        }

        var saveName = Path.GetFileNameWithoutExtension(saveFilePath);
        return Directory
            .GetFiles(backupFolder, $"{saveName}.*.json")
            .Select(path => new SaveBackupFile
            {
                FilePath = path,
                CreatedAt = File.GetCreationTime(path)
            })
            .OrderByDescending(file => file.CreatedAt)
            .ToList();
    }

    private static void PruneOldBackups(string saveFilePath)
    {
        var backupsToDelete = GetBackupSaveFiles(saveFilePath)
            .Skip(MaxBackupVersions)
            .ToList();

        foreach (var backupFile in backupsToDelete)
        {
            try
            {
                File.Delete(backupFile.FilePath);
            }
            catch (Exception ex)
            {
                LogHelper.Log($"Could not delete old save backup {backupFile.FilePath}: {ex.Message}", Views.LogType.Warning);
            }
        }
    }

    private static string GetBackupFolder(string saveFilePath)
    {
        var projectFolder = Path.GetDirectoryName(saveFilePath) ?? SavesPath;
        return Path.Combine(projectFolder, BackupFolderName);
    }
}
