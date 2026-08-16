using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using CodeWalker.GameFiles;
using ImageMagick;
using TakkoClothesEditer.Helpers;
using TakkoClothesEditer.Models;
using TakkoClothesEditer.Models.Drawable;
using TakkoClothesEditer.Models.Texture;
using static TakkoClothesEditer.Enums;

namespace TakkoClothesEditer.UnitTests.Build;

/// <summary>
/// Golden-master coverage for all three resource builders.
/// <para>
/// This exists so the build pipeline can be refactored - extracting the shared drawable/texture
/// stage out of three near-identical builders, making them stateless - with proof that the bytes
/// landing on disk did not move. It deliberately asserts the entire output tree rather than
/// individual helpers, because the tree is the actual product.
/// </para>
/// <para>
/// The .ydd fixtures are opaque byte blobs, not real GTA resources: the builders copy .ydd files
/// through verbatim, so the emitted tree, the naming and the generated metadata are all exercised
/// faithfully without shipping game assets. The textures are real, however - the fixture mixes
/// .ytd and .png sources, because how each builder handles a non-YTD source is precisely where
/// they diverge.
/// </para>
/// <para>
/// <b>To re-baseline after an intentional output change:</b> set <c>GRZY_GOLDEN_MASTER_UPDATE=1</c>
/// and run these tests once, then review the diff to the baseline files before committing them.
/// </para>
/// </summary>
[Collection(BuildGoldenMasterCollection.Name)]
public class BuildGoldenMasterTests
{
    /// <summary>
    /// Fixed timestamp for the singleplayer setup2.xml, so dlc.rpf hashes reproducibly.
    /// </summary>
    private static readonly DateTimeOffset FixedBuildTimestamp = new(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);

    [Theory]
    [InlineData(BuildResourceType.FiveM, "fivem")]
    [InlineData(BuildResourceType.AltV, "altv")]
    [InlineData(BuildResourceType.Singleplayer, "singleplayer")]
    public async Task Build_MatchesGoldenMaster(BuildResourceType target, string baselineName)
    {
        using var temp = new TestTempDirectory();
        var actual = await BuildFixtureProjectAsync(temp, "goldenmaster", "build-1", target);

        if (Environment.GetEnvironmentVariable("GRZY_GOLDEN_MASTER_UPDATE") == "1")
        {
            var sourcePath = BaselineSourcePath(baselineName);
            Directory.CreateDirectory(Path.GetDirectoryName(sourcePath)!);
            await File.WriteAllTextAsync(sourcePath, actual);
            Assert.Fail($"Golden master re-baselined at {sourcePath}. Review the diff, then re-run without GRZY_GOLDEN_MASTER_UPDATE.");
        }

        var baselinePath = BaselineOutputPath(baselineName);
        Assert.True(File.Exists(baselinePath), $"Missing golden-master baseline at {baselinePath}. Run with GRZY_GOLDEN_MASTER_UPDATE=1 to create it.");

        var expected = Normalize(await File.ReadAllTextAsync(baselinePath));

        Assert.Equal(expected, Normalize(actual));
    }

    [Theory]
    [InlineData(BuildResourceType.FiveM)]
    [InlineData(BuildResourceType.AltV)]
    [InlineData(BuildResourceType.Singleplayer)]
    public async Task Build_IsDeterministic(BuildResourceType target)
    {
        // Guards against a timestamp, GUID or hash-set ordering leaking into the output, which
        // would make the golden master flaky and, more importantly, make builds irreproducible.
        using var temp = new TestTempDirectory();

        var first = await BuildFixtureProjectAsync(temp, "goldenmaster", "build-1", target);
        var second = await BuildFixtureProjectAsync(temp, "goldenmaster", "build-2", target);

        Assert.Equal(first, second);
    }

    [Fact]
    public async Task FiveMBuild_UsesExpectedGtaNamingConventions()
    {
        // The manifest comparison above catches any change to these, but a failure there is a
        // wall of hashes. These assertions name the convention that broke.
        using var temp = new TestTempDirectory();
        var paths = ManifestPaths(await BuildFixtureProjectAsync(temp, "goldenmaster", "build-1", BuildResourceType.FiveM));

        // Components are prefixed with the ped name; props get the extra _p segment.
        Assert.Contains("stream/[male]/uppr/mp_m_freemode_01_goldenmaster^uppr_000_u.ydd", paths);
        Assert.Contains("stream/[male]/p_head/mp_m_freemode_01_p_goldenmaster^p_head_000.ydd", paths);

        // Skin-aware drawables use _r / _whi; non-skin use _u / _uni.
        Assert.Contains("stream/[male]/uppr/mp_m_freemode_01_goldenmaster^uppr_001_r.ydd", paths);
        Assert.Contains("stream/[male]/uppr/mp_m_freemode_01_goldenmaster^uppr_diff_001_a_whi.ytd", paths);
        Assert.Contains("stream/[male]/uppr/mp_m_freemode_01_goldenmaster^uppr_diff_000_a_uni.ytd", paths);

        // Texture variants are lettered, not numbered.
        Assert.Contains("stream/[male]/uppr/mp_m_freemode_01_goldenmaster^uppr_diff_000_b_uni.ytd", paths);

        // Groups become folders, and only in the FiveM layout.
        Assert.Contains("stream/[female]/winter/jackets/jbib/mp_f_freemode_01_goldenmaster^jbib_000_u.ydd", paths);

        // High heels and hair scale each emit creature metadata for their gender.
        Assert.Contains("stream/mp_creaturemetadata_f_goldenmaster.ymt", paths);
        Assert.Contains("stream/mp_creaturemetadata_m_goldenmaster.ymt", paths);

        // One ShopPedApparel meta and one variation ymt per gender, plus the manifest.
        Assert.Contains("mp_m_freemode_01_goldenmaster.meta", paths);
        Assert.Contains("mp_f_freemode_01_goldenmaster.meta", paths);
        Assert.Contains("stream/mp_m_freemode_01_goldenmaster.ymt", paths);
        Assert.Contains("stream/mp_f_freemode_01_goldenmaster.ymt", paths);
        Assert.Contains("fxmanifest.lua", paths);
    }

    [Theory]
    [InlineData(BuildResourceType.FiveM)]
    [InlineData(BuildResourceType.AltV)]
    public async Task Build_EmitsEveryTextureAsYtdRegardlessOfSourceFormat(BuildResourceType target)
    {
        // The game only loads .ytd. A source imported as .png must be converted and named .ytd;
        // emitting it under its source extension - or worse, copying the raw PNG bytes across -
        // produces a resource whose textures silently never load.
        //
        // Singleplayer is covered by its own test below, because its output is a single dlc.rpf
        // archive rather than loose files.
        using var temp = new TestTempDirectory();
        var paths = ManifestPaths(await BuildFixtureProjectAsync(temp, "goldenmaster", "build-1", target));

        var textureLikePaths = paths
            .Where(path => !path.EndsWith(".ydd", StringComparison.OrdinalIgnoreCase))
            .Where(path => path.Contains("_diff_", StringComparison.OrdinalIgnoreCase))
            .ToList();

        Assert.NotEmpty(textureLikePaths);
        Assert.All(textureLikePaths, path =>
            Assert.EndsWith(".ytd", path, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task SingleplayerBuild_EmitsEveryTextureAsYtdInsideTheArchive()
    {
        // Singleplayer packs everything into a single dlc.rpf, so the file-tree manifest cannot
        // see the texture names. The same rule applies inside the archive: the game only loads
        // .ytd, so a source imported as .png must have been converted, not carried across.
        using var temp = new TestTempDirectory();
        await BuildFixtureProjectAsync(temp, "goldenmaster", "build-1", BuildResourceType.Singleplayer);

        var entryNames = ReadRpfEntryNames(temp.FilePath("build-1", "build_output", "dlc.rpf"));

        var textureEntries = entryNames
            .Where(name => name.Contains("_diff_", StringComparison.OrdinalIgnoreCase))
            .ToList();

        Assert.NotEmpty(textureEntries);
        Assert.All(textureEntries, name =>
            Assert.EndsWith(".ytd", name, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Lists every file entry inside an .rpf archive, including nested archives.
    /// </summary>
    private static List<string> ReadRpfEntryNames(string rpfPath)
    {
        Assert.True(File.Exists(rpfPath), $"Expected an archive at {rpfPath}.");

        var rpf = new RpfFile(rpfPath, Path.GetFileName(rpfPath));
        rpf.ScanStructure(_ => { }, _ => { });

        var names = new List<string>();
        CollectEntryNames(rpf, names);

        return names
            .Where(name => !string.IsNullOrEmpty(name))
            .OrderBy(name => name, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>
    /// Walks an archive and every archive nested inside it. The singleplayer layout puts the
    /// drawables and textures in per-gender .rpf files inside dlc.rpf, so the root archive's own
    /// entry list does not reach them.
    /// </summary>
    private static void CollectEntryNames(RpfFile rpf, List<string> names)
    {
        foreach (var entry in rpf.AllEntries ?? [])
        {
            if (entry is RpfFileEntry fileEntry)
            {
                names.Add(fileEntry.Name);
            }
        }

        foreach (var child in rpf.Children ?? [])
        {
            CollectEntryNames(child, names);
        }
    }

    /// <summary>
    /// Builds a fixed, representative project and returns a stable text manifest of the output:
    /// one line per file, sorted, with a truncated SHA-256 and the byte count.
    /// </summary>
    private static async Task<string> BuildFixtureProjectAsync(
        TestTempDirectory temp,
        string projectName,
        string runFolder,
        BuildResourceType target)
    {
        var assets = temp.FilePath(runFolder, "assets");
        Directory.CreateDirectory(assets);

        var manager = new AddonManager { ProjectName = projectName };
        MainWindow.SetAddonManagerForTesting(manager);

        var addon = new Addon("Addon 1");

        // Male torso, no skin, two .ytd texture variants.
        addon.Drawables.Add(MakeDrawable(assets, SexType.male, isProp: false, type: 3, number: 0, hasSkin: false, ".ytd", ".ytd"));

        // Male torso, skin-aware, which switches the naming to _r / _whi.
        addon.Drawables.Add(MakeDrawable(assets, SexType.male, isProp: false, type: 3, number: 1, hasSkin: true, ".ytd"));

        // Female shoes with high heels, which drives creature metadata generation.
        var heels = MakeDrawable(assets, SexType.female, isProp: false, type: 6, number: 0, hasSkin: false, ".ytd");
        heels.EnableHighHeels = true;
        heels.HighHeelsValue = 1.5f;
        addon.Drawables.Add(heels);

        // A prop hat with hair scale, exercising the _p naming branch and prop metadata.
        var hat = MakeDrawable(assets, SexType.male, isProp: true, type: 0, number: 0, hasSkin: false, ".ytd");
        hat.EnableHairScale = true;
        hat.HairScaleValue = 0.35f;
        addon.Drawables.Add(hat);

        // A grouped drawable carrying a .png source alongside a .ytd one. Groups only affect the
        // FiveM folder layout; the mixed source formats are what separate the three builders.
        var grouped = MakeDrawable(assets, SexType.female, isProp: false, type: 11, number: 0, hasSkin: false, ".ytd", ".png");
        grouped.Group = "winter/jackets";
        addon.Drawables.Add(grouped);

        manager.Addons.Add(addon);

        // CleanupBuildOutputDirectory only wipes paths ending in "build_output"; honour that.
        var buildPath = temp.FilePath(runFolder, "build_output");
        Directory.CreateDirectory(buildPath);

        BuildResourceHelper.BuildTimestampProvider = () => FixedBuildTimestamp;
        try
        {
            var helper = new BuildResourceHelper(projectName, buildPath, new Progress<int>(), target, splitAddons: false);

            switch (target)
            {
                case BuildResourceType.FiveM:
                    await helper.BuildFiveMResource();
                    break;
                case BuildResourceType.AltV:
                    await helper.BuildAltVResource();
                    break;
                case BuildResourceType.Singleplayer:
                    await helper.BuildSingleplayerResource();
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(target), target, null);
            }
        }
        finally
        {
            BuildResourceHelper.BuildTimestampProvider = () => DateTimeOffset.UtcNow;
        }

        return DescribeTree(buildPath);
    }

    private static GDrawable MakeDrawable(
        string assetsFolder,
        SexType sex,
        bool isProp,
        int type,
        int number,
        bool hasSkin,
        params string[] textureExtensions)
    {
        var typeName = EnumHelper.GetName(type, isProp);

        var textures = new ObservableCollection<GTexture>();
        for (var i = 0; i < textureExtensions.Length; i++)
        {
            var extension = textureExtensions[i];
            var texturePath = Path.Combine(assetsFolder, $"{typeName}_{sex}_{number}_{i}{extension}");

            if (extension.Equals(".ytd", StringComparison.OrdinalIgnoreCase))
            {
                File.WriteAllBytes(texturePath, FixtureBytes($"ytd:{typeName}:{sex}:{number}:{i}"));
            }
            else
            {
                WriteFixtureImage(texturePath);
            }

            textures.Add(new GTexture(Guid.NewGuid(), texturePath, type, number, i, hasSkin, isProp));
        }

        var drawablePath = Path.Combine(assetsFolder, $"{typeName}_{sex}_{number}.ydd");
        File.WriteAllBytes(drawablePath, FixtureBytes($"ydd:{typeName}:{sex}:{number}"));

        return new GDrawable(Guid.NewGuid(), drawablePath, sex, isProp, type, number, hasSkin, textures);
    }

    /// <summary>
    /// Writes a small, byte-for-byte reproducible image. Unlike the .ydd blobs this has to be
    /// genuinely decodable, because the builders convert non-YTD sources through Magick.NET.
    /// </summary>
    /// <remarks>
    /// The metadata stripping is what makes it reproducible: Magick stamps a creation time into
    /// PNG output by default, so writing the same image twice produces different bytes. That is
    /// invisible for FiveM, which converts the source, but the builders that copy a non-YTD source
    /// through untouched would carry the difference all the way into their output and make the
    /// golden master flap on every run.
    /// </remarks>
    private static void WriteFixtureImage(string path)
    {
        using var image = new MagickImage(MagickColors.CornflowerBlue, 64, 64);
        using var overlay = new MagickImage(MagickColors.Firebrick, 32, 64);
        image.Composite(overlay, Gravity.East, CompositeOperator.Over);

        image.Strip();
        image.Settings.SetDefine(MagickFormat.Png, "exclude-chunk", "date,time");

        image.Write(path);
    }

    /// <summary>
    /// Deterministic filler bytes. Deliberately not an RSC7 resource, so the loader classifies the
    /// fixture as unparseable and the builder copies it through verbatim - which is the behaviour
    /// under test here.
    /// </summary>
    private static byte[] FixtureBytes(string seed)
    {
        var digest = SHA256.HashData(Encoding.UTF8.GetBytes(seed));
        var bytes = new byte[512];
        for (var i = 0; i < bytes.Length; i++)
        {
            bytes[i] = digest[i % digest.Length];
        }
        return bytes;
    }

    private static List<string> ManifestPaths(string manifest)
    {
        return manifest
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split("  sha256=")[0])
            .ToList();
    }

    private static string DescribeTree(string root)
    {
        var builder = new StringBuilder();

        var files = Directory
            .GetFiles(root, "*", SearchOption.AllDirectories)
            .Select(path => Path.GetRelativePath(root, path).Replace('\\', '/'))
            .OrderBy(path => path, StringComparer.Ordinal);

        foreach (var relative in files)
        {
            var bytes = File.ReadAllBytes(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar)));
            builder.Append(relative)
                   .Append("  sha256=")
                   .Append(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()[..16])
                   .Append("  bytes=")
                   .Append(bytes.Length)
                   .Append('\n');
        }

        return builder.ToString();
    }

    private static string Normalize(string manifest) => manifest.Replace("\r\n", "\n").TrimEnd('\n');

    /// <summary>Baseline as copied next to the test assembly - this is what the test reads.</summary>
    private static string BaselineOutputPath(string baselineName) =>
        Path.Combine(AppContext.BaseDirectory, "Build", "Baselines", $"{baselineName}-build.manifest.txt");

    /// <summary>
    /// Baseline in the source tree - this is what re-baselining rewrites, so the updated file is
    /// the one that gets committed rather than a build artifact.
    /// </summary>
    private static string BaselineSourcePath(string baselineName, [CallerFilePath] string testFilePath = "") =>
        Path.Combine(Path.GetDirectoryName(testFilePath)!, "Baselines", $"{baselineName}-build.manifest.txt");
}

/// <summary>
/// The builders read the project from the <c>MainWindow.AddonManager</c> static and swap the
/// shared build-timestamp provider, so build tests must not run concurrently with each other.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public class BuildGoldenMasterCollection
{
    public const string Name = "build-golden-master";
}
