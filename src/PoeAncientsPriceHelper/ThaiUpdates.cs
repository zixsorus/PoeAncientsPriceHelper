using Velopack;
using Velopack.Locators;
using Velopack.Sources;

namespace PoeAncientsPriceHelper;

internal static class ThaiUpdates
{
    internal const string PackageId = "PoeAncientsPriceHelper.Thai";
    private const string Channel = "win-th-x64";
    private const string Repository = "https://github.com/zixsorus/PoeAncientsPriceHelper";

    internal static string VersionLabel(string? build)
    {
        var parts = (build ?? "").Split('+')[0].Split("-th.");
        return parts.Length == 2 ? $"TH β{parts[1]} · v{parts[0]}" : $"TH · {parts[0]}";
    }

    internal static GithubSource Source() => new(Repository, accessToken: null, prerelease: true);

    internal static UpdateManager Create(IUpdateSource source, IVelopackLocator? locator = null) =>
        new(source, new UpdateOptions { ExplicitChannel = Channel, MaximumDeltasBeforeFallback = -1 }, locator);

    // GitHub also lists stable builds. Only stage full packages produced by our Thai build.
    // Velopack verifies the downloaded package against the release manifest before staging it.
    internal static bool Accepts(VelopackAsset package, SemanticVersion current) =>
        package.PackageId == PackageId && package.Type == VelopackAssetType.Full &&
        package.Version is { } version && version.CompareTo(current) > 0 &&
        Regex.IsMatch(version.Release ?? "", @"^th[.][1-9][0-9]*$") &&
        package.FileName == $"{PackageId}-{version}-{Channel}-full.nupkg" &&
        package.Size > 0 && package.SHA256 is { Length: 64 } hash && hash.All(Uri.IsHexDigit);
}
