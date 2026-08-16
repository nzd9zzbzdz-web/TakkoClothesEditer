using System.Collections.ObjectModel;
using System.Diagnostics;
using TakkoClothesEditer.Helpers;
using TakkoClothesEditer.Models.Drawable;
using TakkoClothesEditer.Models.Texture;
using static TakkoClothesEditer.Enums;

namespace TakkoClothesEditer.UnitTests.Helpers;

/// <summary>
/// Covers hashing and registration of drawables whose details are still loading.
/// </summary>
/// <remarks>
/// ComputeDrawableHash used to spin on <c>Task.Delay(100).Wait()</c> for up to five seconds
/// waiting for a drawable to finish loading. Its main caller registers every drawable in a
/// project from inside a Dispatcher callback, so opening a project with unloaded drawables froze
/// the UI for seconds per drawable. Hashing no longer waits, and registration defers instead of
/// blocking.
/// </remarks>
[Collection(DuplicateDetectorCollection.Name)]
public class DuplicateDetectorDeferredTests : IDisposable
{
    /// <summary>
    /// Generous enough to be immune to CI scheduling noise, while still an order of magnitude
    /// below the five seconds the old polling loop could burn.
    /// </summary>
    private const int NonBlockingThresholdMs = 1000;

    public DuplicateDetectorDeferredTests() => DuplicateDetector.Clear();

    public void Dispose() => DuplicateDetector.Clear();

    [Fact]
    public void ComputeDrawableHash_DoesNotWaitForLoadingToFinish()
    {
        var drawable = CreatePinnedLoadingDrawable(out var temp);
        using (temp)
        {
            var stopwatch = Stopwatch.StartNew();
            var hash = DuplicateDetector.ComputeDrawableHash(drawable);
            stopwatch.Stop();

            Assert.False(string.IsNullOrEmpty(hash));
            Assert.True(
                stopwatch.ElapsedMilliseconds < NonBlockingThresholdMs,
                $"ComputeDrawableHash blocked for {stopwatch.ElapsedMilliseconds}ms on a loading drawable.");
        }
    }

    [Fact]
    public void RegisterDrawable_ReturnsImmediatelyForALoadingDrawable()
    {
        var drawable = CreatePinnedLoadingDrawable(out var temp);
        using (temp)
        {
            var stopwatch = Stopwatch.StartNew();
            DuplicateDetector.RegisterDrawable(drawable);
            stopwatch.Stop();

            Assert.True(
                stopwatch.ElapsedMilliseconds < NonBlockingThresholdMs,
                $"RegisterDrawable blocked for {stopwatch.ElapsedMilliseconds}ms on a loading drawable.");
        }
    }

    [Fact]
    public async Task RegisterDrawable_StillIndexesADrawableThatWasLoading()
    {
        // Deferring must not mean dropping: the drawable has to end up in the index once its
        // details are available, otherwise duplicate detection silently misses it.
        var drawable = CreatePinnedLoadingDrawable(out var temp);
        using (temp)
        {
            DuplicateDetector.RegisterDrawable(drawable);

            await WaitUntil(() => drawable.DuplicateInfo.DuplicateGroupId != null);

            var group = DuplicateDetector.GetDrawablesInGroup(drawable.DuplicateInfo.DuplicateGroupId);
            Assert.NotNull(group);
            Assert.Contains(drawable, group);
        }
    }

    private static async Task WaitUntil(Func<bool> condition, int timeoutMs = 5000)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!condition() && stopwatch.ElapsedMilliseconds < timeoutMs)
        {
            await Task.Delay(25);
        }

        Assert.True(condition(), "Condition was not met before the timeout.");
    }

    /// <summary>
    /// Builds a drawable that reports <c>IsLoading</c> while having a readable file on disk.
    /// </summary>
    /// <remarks>
    /// The file is deliberately absent at construction time so the background .ydd loader never
    /// picks the drawable up - otherwise the real loader races the test and decides
    /// <c>IsLoading</c> itself. The file is created afterwards, and it starts with the RSC7
    /// resource magic so the drawable is not classified as encrypted, which would make
    /// ComputeDrawableHash bail out before reaching the code under test.
    /// </remarks>
    private static GDrawable CreatePinnedLoadingDrawable(out TestTempDirectory temp)
    {
        temp = new TestTempDirectory();
        var filePath = temp.FilePath("pinned.ydd");

        var drawable = new GDrawable(
            Guid.NewGuid(),
            filePath,
            SexType.male,
            isProp: false,
            (int)ComponentNumbers.jbib,
            number: 0,
            hasSkin: false,
            new ObservableCollection<GTexture>());

        Directory.CreateDirectory(Path.GetDirectoryName(filePath)!);
        File.WriteAllBytes(filePath, [(byte)'R', (byte)'S', (byte)'C', (byte)'7', 0, 0, 0, 0]);

        drawable.IsLoading = true;
        return drawable;
    }
}

/// <summary>
/// Serializes every test that touches the DuplicateDetector.
/// </summary>
/// <remarks>
/// The detector's index is static process-wide state, and xUnit runs test classes in parallel by
/// default. Clearing it in a constructor is therefore not enough on its own: a second class doing
/// the same concurrently wipes the first one's fixtures mid-test.
/// </remarks>
[CollectionDefinition(Name, DisableParallelization = true)]
public class DuplicateDetectorCollection
{
    public const string Name = "duplicate-detector";
}
