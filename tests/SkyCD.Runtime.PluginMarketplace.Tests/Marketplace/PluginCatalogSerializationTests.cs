using NuGet.Versioning;
using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Models;
using Xunit;

namespace SkyCD.Runtime.PluginMarketplace.Tests.Marketplace;

public sealed class PluginCatalogSerializationTests
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        IgnoreReadOnlyProperties = true,
        Converters = { new PackageVersionConverter() }
    };

    [Fact]
    public void Snapshot_RoundTripsThroughJson()
    {
        var release = new MarketplaceRelease
        {
            PackageId = "SkyCD.Plugin.Example",
            Version = PluginPackageVersion.Parse("2.0.0"),
            SourceUri = new Uri("https://publisher.example/plugins.json"),
            FeedUri = new Uri("https://publisher.example/v3/index.json"),
            MinHostVersion = NuGetVersion.Parse("3.0.0-beta.1"),
            MaxHostVersion = NuGetVersion.Parse("4.0.0"),
            Compatibility = PluginCompatibilityReport.HostTooOld(new NuGetVersion(4, 0, 0), new NuGetVersion(3, 5, 0))
        };
        var package = new MarketplacePackage
        {
            PackageId = release.PackageId,
            DisplayName = "Example",
            SourceUri = release.SourceUri,
            FeedUri = release.FeedUri,
            Releases = [release],
            BestRelease = release
        };
        var snapshot = new PluginCatalogSnapshot
        {
            ResolvedAt = DateTimeOffset.UnixEpoch,
            CatalogStatus = PluginCatalogStatus.Loaded,
            CatalogDetail = PluginSourceStatusDetail.ForCatalog(PluginCatalogStatus.Loaded),
            Packages = [package],
            BestReleases = [release]
        };

        var json = JsonSerializer.Serialize(snapshot, JsonOptions);
        var roundTrip = JsonSerializer.Deserialize<PluginCatalogSnapshot>(json, JsonOptions);

        Assert.NotNull(roundTrip);
        Assert.Equal(snapshot.CatalogStatus, roundTrip!.CatalogStatus);
        Assert.Equal(snapshot.CatalogDetail, roundTrip.CatalogDetail);
        var restored = Assert.Single(Assert.Single(roundTrip.Packages).Releases);
        Assert.Equal(release.Compatibility, restored.Compatibility);
        Assert.Equal(release.Version, restored.Version);
        Assert.Equal(release.MinHostVersion, restored.MinHostVersion);
        Assert.Equal(release.MaxHostVersion, restored.MaxHostVersion);
    }

    private sealed class PackageVersionConverter : JsonConverter<PluginPackageVersion>
    {
        public override PluginPackageVersion Read(ref Utf8JsonReader reader, Type typeToConvert,
            JsonSerializerOptions options)
        {
            if (reader.TokenType == JsonTokenType.String &&
                PluginPackageVersion.TryParse(reader.GetString(), out var version))
            {
                return version!;
            }

            throw new JsonException("Invalid package version.");
        }

        public override void Write(Utf8JsonWriter writer, PluginPackageVersion value,
            JsonSerializerOptions options) => writer.WriteStringValue(value.Original);
    }
}
