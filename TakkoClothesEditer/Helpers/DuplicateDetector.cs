using TakkoClothesEditer.Models.Drawable;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace TakkoClothesEditer.Helpers;

public static class DuplicateDetector
{
    private static readonly Dictionary<string, List<GDrawable>> _drawableDuplicateGroups = new();

    /// <summary>
    /// Guards <see cref="_drawableDuplicateGroups"/> and <see cref="Version"/>.
    /// </summary>
    /// <remarks>
    /// Previously the index was only ever touched from the dispatcher, so it got away with no
    /// synchronisation. Registration can now complete on a background thread once a drawable
    /// finishes loading, so every read and write has to be guarded.
    /// </remarks>
    private static readonly object _gate = new();

    public static string ComputeDrawableHash(GDrawable drawable)
    {
        if (drawable == null || drawable.IsReserved || drawable.IsEncrypted)
            return null;

        try
        {
            if (!File.Exists(drawable.FullFilePath))
                return null;

            var fileInfo = new FileInfo(drawable.FullFilePath);
            var fileSize = fileInfo.Length;

            // Deliberately does not wait for Details to finish loading. This used to spin on
            // Task.Delay(100).Wait() for up to five seconds per drawable, and its main caller
            // registers every drawable in a project from inside a Dispatcher callback - so
            // opening a project with unloaded drawables froze the UI for seconds at a time.
            // Callers are responsible for only hashing loaded drawables; RegisterDrawable defers
            // until DetailsLoaded completes rather than blocking.
            var hashComponents = new List<string>
            {
                fileSize.ToString(),
                drawable.TypeNumeric.ToString(),
                drawable.IsProp.ToString(),
                drawable.Sex.ToString()
            };

            if (drawable.Details != null)
            {
                if (drawable.Details.AllModels != null)
                {
                    foreach (var modelPair in drawable.Details.AllModels)
                    {
                        if (modelPair.Value != null)
                        {
                            hashComponents.Add($"{modelPair.Key}:{modelPair.Value.PolyCount}");
                        }
                    }
                }

                hashComponents.Add(drawable.Details.TexturesCount.ToString());
            }

            var combinedString = string.Join("|", hashComponents);
            var hashBytes = MD5.HashData(System.Text.Encoding.UTF8.GetBytes(combinedString));
            return Convert.ToBase64String(hashBytes);
        }
        catch (Exception ex)
        {
            Helpers.ErrorLogHelper.LogError($"Error computing drawable hash: {ex.Message}", ex);
            return null;
        }
    }

    public static List<GDrawable> CheckDrawableDuplicate(GDrawable drawable)
    {
        if (drawable == null || drawable.IsReserved)
            return null;

        var hash = ComputeDrawableHash(drawable);
        if (string.IsNullOrEmpty(hash))
            return null;

        lock (_gate)
        {
            return _drawableDuplicateGroups.TryGetValue(hash, out var existingGroup)
                ? existingGroup
                : null;
        }
    }

    public static Dictionary<GDrawable, List<GDrawable>> CheckDrawableDuplicatesBatch(IEnumerable<GDrawable> drawables)
    {
        var result = new Dictionary<GDrawable, List<GDrawable>>();

        if (drawables == null)
            return result;

        foreach (var drawable in drawables)
        {
            if (drawable == null || drawable.IsReserved)
                continue;

            var existingDuplicates = CheckDrawableDuplicate(drawable);
            if (existingDuplicates != null && existingDuplicates.Count > 0)
            {
                result[drawable] = existingDuplicates;
            }
        }

        return result;
    }

    /// <summary>
    /// How long a deferred registration waits for a drawable's details before giving up.
    /// </summary>
    private static readonly TimeSpan DetailsLoadTimeout = TimeSpan.FromMinutes(2);

    public static void RegisterDrawable(GDrawable drawable)
    {
        if (drawable == null || drawable.IsReserved)
            return;

        if (drawable.IsLoading)
        {
            // The hash includes per-LOD polygon counts, so registering now would index the
            // drawable under a hash it will never produce again once loading completes, and it
            // would silently stop matching its own duplicates. Defer instead of blocking the
            // caller, which is usually the UI thread.
            _ = RegisterWhenLoadedAsync(drawable, Version);
            return;
        }

        RegisterLoadedDrawable(drawable);
    }

    private static async Task RegisterWhenLoadedAsync(GDrawable drawable, long registeredAtVersion)
    {
        try
        {
            await drawable.DetailsLoaded.WaitAsync(DetailsLoadTimeout).ConfigureAwait(false);
        }
        catch (TimeoutException)
        {
            ErrorLogHelper.LogError($"Timed out waiting for '{drawable.Name}' to load; it was not added to the duplicate index.", null);
            return;
        }
        catch (Exception ex)
        {
            ErrorLogHelper.LogError($"Could not register '{drawable.Name}' for duplicate detection: {ex.Message}", ex);
            return;
        }

        // The project may have been closed or replaced while we waited; Clear() bumps Version.
        if (Version != registeredAtVersion)
        {
            return;
        }

        RegisterLoadedDrawable(drawable);
    }

    private static void RegisterLoadedDrawable(GDrawable drawable)
    {
        // Hashing touches the file system, so it stays outside the lock.
        var hash = ComputeDrawableHash(drawable);
        if (string.IsNullOrEmpty(hash))
            return;

        GDrawable[] affected = [];

        lock (_gate)
        {
            if (!_drawableDuplicateGroups.TryGetValue(hash, out List<GDrawable> value))
            {
                value = [];
                _drawableDuplicateGroups[hash] = value;
            }

            if (!value.Contains(drawable))
            {
                value.Add(drawable);
                affected = [.. value];
            }
        }

        ApplyDuplicateInfo(hash, affected);
    }

    public static void UnregisterDrawable(GDrawable drawable)
    {
        if (drawable == null || drawable.DuplicateInfo == null)
            return;

        var hash = drawable.DuplicateInfo.DuplicateGroupId;
        if (string.IsNullOrEmpty(hash))
            return;

        GDrawable[] affected = [];

        lock (_gate)
        {
            if (_drawableDuplicateGroups.TryGetValue(hash, out var group))
            {
                group.Remove(drawable);

                if (group.Count == 0)
                {
                    _drawableDuplicateGroups.Remove(hash);
                }
                else
                {
                    affected = [.. group];
                }
            }
        }

        ApplyDuplicateInfo(hash, affected);

        drawable.DuplicateInfo.DuplicateGroupId = null;
        drawable.DuplicateInfo.DuplicateCount = 0;
    }

    /// <summary>
    /// Publishes duplicate-group membership onto the drawables themselves.
    /// </summary>
    /// <remarks>
    /// Deliberately called outside <see cref="_gate"/>. Assigning to DuplicateInfo raises
    /// PropertyChanged, and WPF marshals cross-thread notifications to the dispatcher
    /// synchronously - so doing this while holding the lock would deadlock as soon as a deferred
    /// registration completed on a background thread while the UI thread was waiting to enter it.
    /// </remarks>
    private static void ApplyDuplicateInfo(string hash, GDrawable[] group)
    {
        foreach (var drawable in group)
        {
            if (drawable.DuplicateInfo.DuplicateGroupId != hash)
            {
                drawable.DuplicateInfo.DuplicateGroupId = hash;
            }

            drawable.DuplicateInfo.DuplicateCount = group.Length;
        }
    }

    public static List<GDrawable> GetDrawablesInGroup(string hash)
    {
        if (string.IsNullOrEmpty(hash))
            return null;

        lock (_gate)
        {
            return _drawableDuplicateGroups.TryGetValue(hash, out var group) ? group : null;
        }
    }

    private static long _version;

    public static long Version
    {
        get { lock (_gate) { return _version; } }
    }

    public static void Clear()
    {
        lock (_gate)
        {
            _drawableDuplicateGroups.Clear();
            _version++;
        }
    }

    public static int GetDuplicateGroupCount()
    {
        lock (_gate)
        {
            return _drawableDuplicateGroups.Count(kvp => kvp.Value.Count > 1);
        }
    }


    public static void RescanDrawables()
    {
        Clear();

        if (MainWindow.AddonManager?.Addons == null)
            return;

        foreach (var addon in MainWindow.AddonManager.Addons)
        {
            if (addon.Drawables == null)
                continue;

            foreach (var drawable in addon.Drawables)
            {
                if (drawable != null && !drawable.IsReserved)
                {
                    RegisterDrawable(drawable);
                }
            }
        }
    }
}
