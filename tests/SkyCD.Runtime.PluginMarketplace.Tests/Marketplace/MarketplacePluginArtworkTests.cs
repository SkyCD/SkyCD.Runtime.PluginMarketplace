using System;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Models;
using SkyCD.Runtime.PluginMarketplace.Marketplace.Services;
using Xunit;

namespace SkyCD.Runtime.PluginMarketplace.Tests.Marketplace;

public sealed class MarketplacePluginArtworkTests
{
    [Theory]
    [InlineData("https://example.com/publisher/plugins.json", "./icon.ico",
        "https://example.com/publisher/icon.ico")]
    [InlineData("https://example.com/publisher/plugins.json", "./example-plugin.ico",
        "https://example.com/publisher/example-plugin.ico")]
    [InlineData("https://example.com/publisher/plugins.json", "./../icon.ico", null)]
    [InlineData("https://example.com/publisher/plugins.json", null, null)]
    [InlineData("https://example.com/publisher/plugins.json", "https://elsewhere.example/icon.ico", null)]
    [InlineData("https://example.com/publisher/plugins.json", "Lucide:Archive", null)]
    public void IconAddressComesFromThePublisher(string manifest, string? icon, string? expected)
    {
        var package = new MarketplacePackage
        {
            SourceUri = new Uri(manifest),
            PackageId = "Example.Plugin",
            Icon = icon
        };

        Assert.Equal(expected, MarketplacePluginArtwork.GetIconUri(package)?.AbsoluteUri);
    }

    [Fact]
    public void FallbackResolver_SuppliesArtworkWhenTheManifestDeclaresNoIcon()
    {
        var options = new PluginCatalogOptions
        {
            FallbackArtworkResolver = package => new Uri($"https://icons.example/{package.PackageId}.ico")
        };
        var package = new MarketplacePackage
        {
            SourceUri = new Uri("https://example.com/publisher/plugins.json"),
            PackageId = "Example.Plugin"
        };

        Assert.Equal("https://icons.example/Example.Plugin.ico",
            MarketplacePluginArtwork.GetIconUri(package, options)?.AbsoluteUri);
    }

    [Fact]
    public void FallbackResolver_IsIgnoredWhenTheManifestDeclaresAnIcon()
    {
        var options = new PluginCatalogOptions
        {
            FallbackArtworkResolver = _ => new Uri("https://icons.example/fallback.ico")
        };
        var package = new MarketplacePackage
        {
            SourceUri = new Uri("https://example.com/publisher/plugins.json"),
            PackageId = "Example.Plugin",
            Icon = "./icon.ico"
        };

        Assert.Equal("https://example.com/publisher/icon.ico",
            MarketplacePluginArtwork.GetIconUri(package, options)?.AbsoluteUri);
    }

    [Theory]
    [InlineData("http://icons.example/plugin.ico")]
    [InlineData("https://user:secret@icons.example/plugin.ico")]
    public void FallbackResolver_RejectsNonHttpsAndCredentialedAddresses(string url)
    {
        var options = new PluginCatalogOptions { FallbackArtworkResolver = _ => new Uri(url) };
        var package = new MarketplacePackage
        {
            SourceUri = new Uri("https://example.com/publisher/plugins.json"),
            PackageId = "Example.Plugin"
        };

        Assert.Null(MarketplacePluginArtwork.GetIconUri(package, options));
    }
}
