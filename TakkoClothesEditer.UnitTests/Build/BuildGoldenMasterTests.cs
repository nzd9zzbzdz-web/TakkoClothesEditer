using System.Collections.ObjectModel;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text;
using TakkoClothesEditer.Helpers;
using TakkoClothesEditer.Models;
using TakkoClothesEditer.Models.Drawable;
using TakkoClothesEditer.Models.Texture;
using static TakkoClothesEditer.Enums;

namespace TakkoClothesEditer.UnitTests.Build;

/// <summary>
/// Golden-master coverage for the FiveM resource builder.
/// <para>
/// This exists so the build pipeline can be refactored - extracting the shared drawable/texture
/// stage out of the three near-identical builders, making them stateless - with proof that the
/// bytes landing on disk did not move. It deliberately asserts the entire output tree rather
/// than individual helpers, because the tree is the actual product.
/// </para>
/// <para>
/// The .ydd/.ytd fixtures are opaque byte blobs, not real GTA resources. The FiveM path copies
/// .ydd files verbatim and passes .ytd files through untouched, so the emitted tree, the naming
/// conventions and the generated metadata are all exercised faithfully without shipping game
/// assets. Anything that needs to parse a real resource (embedded-texture rewriting in
/// <c>ResaveYdd</c>) is out of scope here and needs its own fixtures.
/// </para>
/// <para>
/// <b>To re-baseline after an intentional output change:</b> set <c>GRZY_GOLDEN_MASTER_UPDATE=1</c>
/// and run this test once, then review the diff to the baseline file before committing it.
/// </para>
/// </summary>
[Collection(BuildGoldenMasterCollection.Name)]
public class BuildGoldenMasterTests
{
    [Fact]
    public async Task FiveMBuild_MatchesGoldenMaster()
    {
        using var temp = new TestTempDirectory();
        var actual = await BuildFixtureProjectAsync(temp, "goldenmaster", "build-1");

        var baselinePath = BaselineOutputPath();

        if (Environment.GetEnvironmentVariable("GRZY_GOLDEN_MASTER_UPDATE") == "1")
        {
            var sourcePath = BaselineSourcePath();
            Directory.CreateDirectory(Path.GetDirectoryName(sourcePath)!);
            await File.WriteAllTextAsync(sourcePath, actual);
            Assert.Fail($"Golden master re-baselined at {sourcePath}. Review the diff, then re-run without GRZY_GOLDEN_MASTER_UPDATE.");
        }

        Assert.True(File.Exists(baselinePath), $"Missing golden-master baseline at {baselinePath}. Run with GRZY_GOLDEN_MASTER_UPDATE=1 to create it.");

        var expected = Normalize(await File.ReadAllTextAsync(baselinePath));

        Assert.Equal(expected, Normalize(actual));
    }

    [Fact]
    public async Task FiveMBuild_IsDeterministic()
    {
        // Guards against a timestamp, GUID or hash-set ordering leaking into the output, which
        // would make the golden master flaky and, more importantly, make builds irreproducible.
        using var temp = new TestTempDirectory();

        var first = await BuildFixtureProjectAsync(temp, "goldenmaster", "build-1");
        var second = await BuildFixtureProjectAsync(temp, "goldenmaster", "build-2");

        Assert.Equal(first, second);
    }

    [Fact]
    public async Task FiveMBuild_UsesExpectedGtaNamingConventions()
    {
        // The manifest comparison above catches any change to these, but a failure there is a
        // wall of hashes. These assertions name the convention that broke.
        using var temp = new TestTempDirectory();
        var manifest = await BuildFixtureProjectAsync(temp, "goldenmaster", "build-1");
        var paths = manifest
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split("  sha256=")[0])
            .ToList();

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

    /// <summary>
    /// Builds a fixed, representative project and returns a stable text manifest of the output:
    /// one line per file, sorted, with a truncated SHA-256 and the byte count.
    /// </summary>
    private static async Task<string> BuildFixtureProjectAsync(TestTempDirectory temp, string projectName, string runFolder)
    {
        var assets = temp.FilePath(runFolder, "assets");
        Directory.CreateDirectory(assets);

        var manager = new AddonManager { ProjectName = projectName };
        MainWindow.SetAddonManagerForTesting(manager);

        var addon = new Addon("Addon 1");

        // Male torso, no skin, two texture variants.
        addon.Drawables.Add(MakeDrawable(assets, SexType.male, isProp: false, type: 3, number: 0, hasSkin: false, textureCount: 2));

        // Male torso, skin-aware, which switches the naming to _r / _whi.
        addon.Drawables.Add(MakeDrawable(assets, SexType.male, isProp: false, type: 3, number: 1, hasSkin: true, textureCount: 1));

        // Female shoes with high heels, which drives creature metadata generation.
        var heels = MakeDrawable(assets, SexType.female, isProp: false, type: 6, number: 0, hasSkin: false, textureCount: 1);
        heels.EnableHighHeels = true;
        heels.HighHeelsValue = 1.5f;
        addon.Drawables.Add(heels);

        // A prop hat with hair scale, exercising the _p naming branch and prop metadata.
        var hat = MakeDrawable(assets, SexType.male, isProp: true, type: 0, number: 0, hasSkin: false, textureCount: 1);
        hat.EnableHairScale = true;
        hat.HairScaleValue = 0.35f;
        addon.Drawables.Add(hat);

        // A grouped drawable: only the FiveM layout reflects groups in the folder structure.
        var grouped = MakeDrawable(assets, SexType.female, isProp: false, type: 11, number: 0, hasSkin: false, textureCount: 1);
        grouped.Group = "winter/jackets";
        addon.Drawables.Add(grouped);

        manager.Addons.Add(addon);

        // CleanupBuildOutputDirectory only wipes paths ending in "build_output"; honour that.
        var buildPath = temp.FilePath(runFolder, "build_output");
        var helper = new BuildResourceHelper(projectName, buildPath, new Progress<int>(), BuildResourceType.FiveM, splitAddons: false);
        await helper.BuildFiveMResource();

        return DescribeTree(buildPath);
    }

    private static GDrawable MakeDrawable(
        string assetsFolder,
        SexType sex,
        bool isProp,
        int type,
        int number,
        bool hasSkin,
        int textureCount)
    {
        var typeName = EnumHelper.GetName(type, isProp);

        var textures = new ObservableCollection<GTexture>();
        for (var i = 0; i < textureCount; i++)
        {
            var texturePath = Path.Combine(assetsFolder, $"{typeName}_{sex}_{number}_{i}.ytd");
            File.WriteAllBytes(texturePath, FixtureBytes($"ytd:{typeName}:{sex}:{number}:{i}"));
            textures.Add(new GTexture(Guid.NewGuid(), texturePath, type, number, i, hasSkin, isProp));
        }

        var drawablePath = Path.Combine(assetsFolder, $"{typeName}_{sex}_{number}.ydd");
        File.WriteAllBytes(drawablePath, FixtureBytes($"ydd:{typeName}:{sex}:{number}"));

        return new GDrawable(Guid.NewGuid(), drawablePath, sex, isProp, type, number, hasSkin, textures);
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
    private static string BaselineOutputPath() =>
        Path.Combine(AppContext.BaseDirectory, "Build", "Baselines", "fivem-build.manifest.txt");

    /// <summary>
    /// Baseline in the source tree - this is what re-baselining rewrites, so the updated file is
    /// the one that gets committed rather than a build artifact.
    /// </summary>
    private static string BaselineSourcePath([CallerFilePath] string testFilePath = "") =>
        Path.Combine(Path.GetDirectoryName(testFilePath)!, "Baselines", "fivem-build.manifest.txt");
}

/// <summary>
/// The builders read the project from the <c>MainWindow.AddonManager</c> static, so build tests
/// must not run concurrently with each other.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public class BuildGoldenMasterCollection
{
    public const string Name = "build-golden-master";
}
