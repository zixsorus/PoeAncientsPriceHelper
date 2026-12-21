using Velopack;
using Velopack.Locators;
using Velopack.Sources;

namespace PoeAncientsPriceHelper.Tests;

public class ThaiUpdatesTests
{
    private static VelopackAsset Package(string version) => new()
    {
        PackageId = "PoeAncientsPriceHelper.Thai",
        Version = SemanticVersion.Parse(version),
        Type = VelopackAssetType.Full,
        FileName = $"PoeAncientsPriceHelper.Thai-{version}-win-th-x64-full.nupkg",
        SHA256 = new string('F', 64),
        Size = 1000
    };

    [Theory]
    [InlineData("3.17.0-th.2+abcdef", "v3.17.0-th.2")]
    [InlineData("3.17.0-th.2", "v3.17.0-th.2")]
    [InlineData("3.17.1-th.10", "v3.17.1-th.10")]
    [InlineData("", "TH")]
    public void LabelFollowsPackagedBuild(string version, string expected)
    {
        Assert.Equal(expected, ThaiUpdates.VersionLabel(version));
    }

    [Fact]
    public void UsesForkIncludingPrereleases()
    {
        var source = Assert.IsType<GithubSource>(ThaiUpdates.Source());
        Assert.Equal("https://github.com/zixsorus/PoeAncientsPriceHelper", source.RepoUri.ToString().TrimEnd('/'));
        Assert.True(source.Prerelease);
    }

    [Theory]
    [InlineData("3.16.0-th.3", true)]
    [InlineData("3.16.0-th.10", true)]
    [InlineData("3.16.1-th.1", true)]
    [InlineData("3.16.0-th.2", false)]
    [InlineData("3.16.0-th.1", false)]
    [InlineData("4.0.0", false)]
    [InlineData("4.0.0-dev.1", false)]
    public void AcceptsOnlyNewerThaiBetas(string version, bool expected)
    {
        Assert.Equal(expected, ThaiUpdates.Accepts(Package(version), SemanticVersion.Parse("3.16.0-th.2")));
    }

    [Fact]
    public void RejectsWrongPackageOrInvalidMetadata()
    {
        var current = SemanticVersion.Parse("3.16.0-th.2");
        var p = Package("3.16.0-th.3");
        Assert.False(ThaiUpdates.Accepts(p with { PackageId = "PoeAncientsPriceHelper" }, current));
        Assert.False(ThaiUpdates.Accepts(p with { FileName = "../" + p.FileName }, current));
        Assert.False(ThaiUpdates.Accepts(p with { SHA256 = "" }, current));
        Assert.False(ThaiUpdates.Accepts(p with { Type = VelopackAssetType.Delta }, current));
        Assert.False(ThaiUpdates.Accepts(p with { Size = 0 }, current));
    }

    [Fact]
    public async Task ManagerUsesThaiChannelAndSkipsCurrentVersion()
    {
        using var dir = new TempDir();
        var feed = Path.Combine(dir.Path, "releases.win-th-x64.json");
        File.WriteAllText(feed, """
            {"Assets":[{"PackageId":"PoeAncientsPriceHelper.Thai","Version":"3.16.0-th.3","Type":"Full","FileName":"PoeAncientsPriceHelper.Thai-3.16.0-th.3-win-th-x64-full.nupkg","Size":1000,"SHA256":"AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA"}]}
            """);
        var source = new SimpleFileSource(new DirectoryInfo(dir.Path));
        UpdateManager Manager(string version) => ThaiUpdates.Create(source,
            new TestVelopackLocator("PoeAncientsPriceHelper.Thai", version, dir.Path));
        var result = await Manager("3.16.0-th.2").CheckForUpdatesAsync();
        Assert.NotNull(result);
        Assert.True(ThaiUpdates.Accepts(result.TargetFullRelease, SemanticVersion.Parse("3.16.0-th.2")));
        Assert.Null(await Manager("3.16.0-th.3").CheckForUpdatesAsync());
    }
}
